using System.ComponentModel;
using System.Text.Json;
using AGUI.Abstractions;
using Flights42.AiServer.AgUi;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.TravelPlanner;

// Offers the package tour workflow as a tool and streams its progress to the client.
public class PackageTourTools(PackageTourWorkflow workflow, LiveEvents liveEvents)
{
    [Description("""
        Takes a rough plan, loads flights and hotels for it deterministically, then lets an
        agent build the final travel plan. Returns the final plan: summary, flights, hotels.
        """)]
    public async Task<TravelPlan> PackageTourWorkflow(
        [Description("The original user request, verbatim.")] string userPrompt,
        [Description("Cities the traveller wants to stay in.")] List<HotelCity> hotels,
        [Description("Flight legs in travel order.")] List<RoughLeg> flights,
        CancellationToken cancellationToken)
    {
        var progress = new WorkflowProgress(FunctionInvokingChatClient.CurrentContext?.CallContent.CallId);
        liveEvents.Send(progress.ToEvent("started"));

        var roughPlan = new RoughPlan(userPrompt, hotels, flights);
        await using var run = await InProcessExecution.RunStreamingAsync(workflow.Build(), roughPlan, cancellationToken: cancellationToken);

        await foreach (var evt in run.WatchStreamAsync(cancellationToken))
        {
            switch (evt)
            {
                case ExecutorInvokedEvent step:
                    progress.Add(new { type = "workflow-step-start", payload = new { id = step.ExecutorId } });
                    break;
                case ExecutorCompletedEvent step:
                    progress.Add(new { type = "workflow-step-result", payload = new { id = step.ExecutorId } });
                    break;
                case ServiceCallEvent serviceCall:
                    progress.Add(new { type = "data-service-call", data = serviceCall.Call });
                    break;
                case WorkflowOutputEvent output when output.Is<TravelPlan>(out var plan):
                    liveEvents.Send(progress.ToEvent("completed", plan));
                    return plan;
                case WorkflowErrorEvent error:
                    liveEvents.Send(progress.ToEvent("failed"));
                    throw new InvalidOperationException("The package tour workflow failed.", error.Exception);
                default:
                    continue;
            }

            liveEvents.Send(progress.ToEvent("running"));
        }

        throw new InvalidOperationException("The package tour workflow did not return a plan.");
    }
}

// The client was written for Mastra's background tasks: it shows the workflow
// progress from an activity of type "mastra-background-task" whose outputs
// are Mastra-style stream chunks.
public class WorkflowProgress(string? toolCallId)
{
    private readonly string taskId = Guid.NewGuid().ToString();
    private readonly List<object> outputs = [];

    public void Add(object chunk) => outputs.Add(chunk);

    public ActivitySnapshotEvent ToEvent(string status, TravelPlan? result = null) => new()
    {
        MessageId = $"background-task-{taskId}",
        ActivityType = "mastra-background-task",
        Content = JsonSerializer.SerializeToElement(
            new { taskId, toolName = "packageTourWorkflow", toolCallId, status, outputs, result },
            JsonSerializerOptions.Web),
        Replace = true,
    };
}
