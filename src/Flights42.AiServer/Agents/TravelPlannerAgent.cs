using Flights42.AiServer.AgUi;
using Flights42.AiServer.Prompts;
using Flights42.AiServer.TravelPlanner;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class TravelPlannerAgent
{
    public const string Name = "travelPlannerAgent";

    // Derives a rough plan from the user's request, runs the package tour
    // workflow with it and renders the result with the client's widgets.
    public static void AddTravelPlannerAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var packageTour = sp.GetRequiredService<PackageTourTools>();

            return sp.GetRequiredService<IChatClient>()
                .AsAIAgent(new ChatClientAgentOptions
                {
                    Name = name,
                    ChatOptions = new()
                    {
                        Instructions = Prompt.Load("travel-planner-agent"),
                        Tools = [AIFunctionFactory.Create(packageTour.PackageTourWorkflow, "packageTourWorkflow")],
                        Reasoning = new() { Effort = ReasoningEffort.Medium },
                    },
                })
                .AsBuilder()
                .UseLogging()
                .UseLiveEvents(sp.GetRequiredService<LiveEvents>())
                .Build(sp);
        }, ServiceLifetime.Scoped);
    }
}
