using System.Runtime.CompilerServices;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Guards;

// Agent middleware that runs the guards one after the other on the user's
// message. Requests without user text (e.g. results of client tools or an
// answer to an interrupt) pass unchecked.
public class InputGuardAgent(AIAgent innerAgent, IInputGuard[] guards) : DelegatingAIAgent(innerAgent)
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
        var checkedMessages = messages.ToList();

        for (var i = 0; i < checkedMessages.Count; i++)
        {
            var message = checkedMessages[i];
            if (message.Role != ChatRole.User || string.IsNullOrWhiteSpace(message.Text))
            {
                continue;
            }

            var result = await CheckAsync(message.Text, cancellationToken);
            if (result.BlockReason is not null)
            {
                // The agent never runs, so the blocked message does not get into the chat history.
                yield return new AgentResponseUpdate(ChatRole.Assistant, result.BlockReason)
                {
                    MessageId = Guid.NewGuid().ToString(),
                };
                yield break;
            }

            if (result.Text != message.Text)
            {
                checkedMessages[i] = WithText(message, result.Text);
            }
        }

        await foreach (var update in base.RunCoreStreamingAsync(checkedMessages, session, options, cancellationToken))
        {
            yield return update;
        }
    }

    private async Task<GuardResult> CheckAsync(string text, CancellationToken cancellationToken)
    {
        var result = new GuardResult(text);
        foreach (var guard in guards)
        {
            result = await guard.CheckAsync(result.Text, cancellationToken);
            if (result.BlockReason is not null)
            {
                break;
            }
        }
        return result;
    }

    // Replaces the text but keeps other contents such as images.
    private static ChatMessage WithText(ChatMessage message, string text)
    {
        var copy = message.Clone();
        copy.Contents = [new TextContent(text), .. message.Contents.Where(content => content is not TextContent)];
        return copy;
    }
}

public static class InputGuardExtensions
{
    public static AIAgentBuilder UseInputGuards(this AIAgentBuilder builder, params IInputGuard[] guards) =>
        builder.Use(agent => new InputGuardAgent(agent, guards));
}
