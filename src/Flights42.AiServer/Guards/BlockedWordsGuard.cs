using System.Text.RegularExpressions;

namespace Flights42.AiServer.Guards;

// The simplest kind of guard: a fixed rule without a model call. A word list
// is easy to bypass; this example mainly shows how a guard is built.
public class BlockedWordsGuard : IInputGuard
{
    // \b matches whole words only, so "sue" does not block "issue".
    private static readonly Regex BlockedWords = new(@"\b(competitor|lawsuit|sue)\b", RegexOptions.IgnoreCase);

    public Task<GuardResult> CheckAsync(string text, CancellationToken cancellationToken) =>
        Task.FromResult(BlockedWords.IsMatch(text)
            ? new GuardResult(text, "This request contains a term we do not talk about here.")
            : new GuardResult(text));
}
