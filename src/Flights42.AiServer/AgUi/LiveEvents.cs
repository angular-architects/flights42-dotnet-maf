using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using AGUI.Abstractions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.AgUi;

// Lets a tool send AG-UI events while it is still running, e.g. the progress
// of a long-running workflow. Without this, the client would only hear from
// the agent again after the tool has returned.
// Registered as a scoped service, so every request gets its own instance.
public class LiveEvents
{
    private readonly Channel<AgentResponseUpdate> channel = Channel.CreateUnbounded<AgentResponseUpdate>();

    // The AG-UI layer passes an event found in RawRepresentation on as it is.
    public void Send(BaseEvent evt) =>
        Send(new AgentResponseUpdate(new ChatResponseUpdate { RawRepresentation = evt }));

    // Shows a tool call that no model asked for, e.g. a data source the
    // dashboard compiler used. The AG-UI layer turns it into TOOL_CALL_* events.
    public void SendToolCall(string name, IDictionary<string, object?> arguments, object result)
    {
        var callId = $"call-{Guid.NewGuid()}";
        Send(new AgentResponseUpdate(ChatRole.Assistant, [new FunctionCallContent(callId, name, arguments)]));
        Send(new AgentResponseUpdate(ChatRole.Tool, [new FunctionResultContent(callId, JsonSerializer.SerializeToElement(result, JsonSerializerOptions.Web))]));
    }

    private void Send(AgentResponseUpdate update) => channel.Writer.TryWrite(update);

    // Merges the agent's own updates with the events sent in the meantime.
    public async IAsyncEnumerable<AgentResponseUpdate> MergeAsync(
        IAsyncEnumerable<AgentResponseUpdate> agentUpdates,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var forwarding = Task.Run(async () =>
        {
            try
            {
                await foreach (var update in agentUpdates.WithCancellation(cancellationToken))
                {
                    await channel.Writer.WriteAsync(update, cancellationToken);
                }

                channel.Writer.Complete();
            }
            catch (Exception e)
            {
                channel.Writer.Complete(e);
            }
        }, cancellationToken);

        await foreach (var update in channel.Reader.ReadAllAsync(cancellationToken))
        {
            yield return update;
        }

        await forwarding;
    }
}

public static class LiveEventsExtensions
{
    public static AIAgentBuilder UseLiveEvents(this AIAgentBuilder builder, LiveEvents events) =>
        builder.Use(
            runFunc: null,
            runStreamingFunc: (messages, session, options, innerAgent, cancellationToken) =>
                events.MergeAsync(innerAgent.RunStreamingAsync(messages, session, options, cancellationToken), cancellationToken));
}
