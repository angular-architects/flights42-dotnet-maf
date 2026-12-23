namespace Flights42.AiServer.Guards;

// Checks a user message before the agent sees it.
public interface IInputGuard
{
    Task<GuardResult> CheckAsync(string text, CancellationToken cancellationToken);
}

// Text is what the agent gets to see; a guard can rewrite it.
// If BlockReason is set, the agent does not run and the user sees the reason instead.
public record GuardResult(string Text, string? BlockReason = null);
