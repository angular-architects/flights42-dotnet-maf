using System.Text.Json;
using AGUI.Server;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.A2ui;

public static class A2uiUserActions
{
    // The A2UI renderer reports a button click as forwardedProps.a2uiAction.userAction.
    // Like AG-UI's A2UI middleware, we hand it to the model as an additional user message.
    public static AIAgentBuilder UseA2uiUserActions(this AIAgentBuilder builder) =>
        builder.Use((messages, session, options, next, cancellationToken) =>
            next([.. messages, .. UserActionMessage(options)], session, options, cancellationToken));

    private static IEnumerable<ChatMessage> UserActionMessage(AgentRunOptions? options)
    {
        if ((options as ChatClientAgentRunOptions)?.ChatOptions?.TryGetRunAgentInput(out var input) is true
            && input.ForwardedProperties is { ValueKind: JsonValueKind.Object } props
            && props.TryGetProperty("a2uiAction", out var action)
            && action.TryGetProperty("userAction", out var userAction))
        {
            yield return new ChatMessage(ChatRole.User, $"A2UI user action:\n{userAction.GetRawText()}");
        }
    }
}
