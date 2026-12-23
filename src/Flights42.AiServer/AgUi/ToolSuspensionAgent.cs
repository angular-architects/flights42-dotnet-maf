using System.Runtime.CompilerServices;
using AGUI.Abstractions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.AgUi;

// Agent middleware that connects ToolSuspension with AG-UI interrupts.
//
// Outbound: the placeholder result of a suspended tool stays in the chat
// history (so the history remains valid), but the client receives an
// interrupt instead. The run then ends with outcome "interrupt".
//
// Inbound: the client resumes the run with the user's answer. We call the
// tool again with that answer, replace the placeholder in the history,
// send the real result to the client and let the agent continue.
public class ToolSuspensionAgent(AIAgent innerAgent, ToolSuspension suspension) : DelegatingAIAgent(innerAgent)
{
    protected override Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default) =>
        RunCoreStreamingAsync(messages, session, options, cancellationToken).ToAgentResponseAsync(cancellationToken);

    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var newMessages = messages.ToList();

        var answers = newMessages.SelectMany(m => m.Contents).OfType<InterruptResponseContent>().ToList();
        foreach (var answer in answers)
        {
            var result = await ResumeToolCallAsync(answer, session, cancellationToken);
            yield return new AgentResponseUpdate(ChatRole.Tool, [result]);
        }

        newMessages.RemoveAll(m => m.Contents.Any(c => c is InterruptResponseContent));

        await foreach (var update in base.RunCoreStreamingAsync(newMessages, session, options, cancellationToken))
        {
            var interrupts = update.Contents
                .OfType<FunctionResultContent>()
                .Select(result => suspension.TakeInterrupt(result.CallId))
                .OfType<AIContent>()
                .ToList();

            // A new update, as the original one is also stored in the chat history.
            yield return interrupts.Count > 0
                ? new AgentResponseUpdate(ChatRole.Tool, interrupts)
                : update;
        }
    }

    private async Task<FunctionResultContent> ResumeToolCallAsync(
        InterruptResponseContent answer,
        AgentSession? session,
        CancellationToken cancellationToken)
    {
        // The interrupt id is the id of the suspended tool call.
        var callId = answer.RequestId;

        var history = this.GetService<InMemoryChatHistoryProvider>()!.GetMessages(session);
        var contents = history.SelectMany(m => m.Contents).ToList();
        var call = contents.OfType<FunctionCallContent>().Last(c => c.CallId == callId);
        var placeholder = contents.OfType<FunctionResultContent>().Last(r => r.CallId == callId);

        var tool = this.GetService<ChatOptions>()!.Tools!.OfType<AIFunction>().Single(t => t.Name == call.Name);

        suspension.ResumeData = answer.Payload;
        placeholder.Result = await tool.InvokeAsync(new AIFunctionArguments(call.Arguments), cancellationToken);
        suspension.ResumeData = null;

        return placeholder;
    }
}
