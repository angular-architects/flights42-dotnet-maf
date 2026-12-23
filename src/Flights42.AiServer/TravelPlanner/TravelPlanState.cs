using System.Runtime.CompilerServices;
using System.Text.Json;
using AGUI.Abstractions;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.TravelPlanner;

// The travel plan is AG-UI shared state between client and agent:
// - before the run, we take the plan the client sent and show it to the model,
// - the plan tools change it during the run,
// - after the run, the client gets the new plan as STATE_SNAPSHOT.
public static class TravelPlanState
{
    public static AIAgentBuilder UseTravelPlanState(this AIAgentBuilder builder, TravelPlanTools planTools) =>
        builder.Use(
            runFunc: null,
            runStreamingFunc: (messages, session, options, innerAgent, cancellationToken) =>
                RunAsync(messages, session, options, innerAgent, planTools, cancellationToken));

    private static async IAsyncEnumerable<AgentResponseUpdate> RunAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session,
        AgentRunOptions? options,
        AIAgent innerAgent,
        TravelPlanTools planTools,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var chatOptions = (options as ChatClientAgentRunOptions)?.ChatOptions ?? new ChatOptions();

        if (chatOptions.TryGetRunAgentInput(out var input) && input.State is { ValueKind: JsonValueKind.Object } state)
        {
            planTools.Plan = state.Deserialize<TravelPlan>(JsonSerializerOptions.Web) ?? TravelPlan.Empty;
        }

        // Instructions passed with a run are added to the agent's instructions.
        chatOptions.Instructions = $"""
            ## Working memory (current travel plan)

            {JsonSerializer.Serialize(planTools.Plan, JsonSerializerOptions.Web)}
            """;

        await foreach (var update in innerAgent.RunStreamingAsync(messages, session, options, cancellationToken))
        {
            yield return update;
        }

        var snapshot = new StateSnapshotEvent { Snapshot = JsonSerializer.SerializeToElement(planTools.Plan, JsonSerializerOptions.Web) };
        yield return new AgentResponseUpdate(new ChatResponseUpdate { RawRepresentation = snapshot });
    }
}
