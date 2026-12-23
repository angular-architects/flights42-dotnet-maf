using Flights42.AiServer.Prompts;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Guards;

// Lets a model detect smuggled instructions. Instead of blocking the request,
// it removes them and passes on the legitimate part.
public class PromptInjectionGuard(IChatClient chatClient) : IInputGuard
{
    private const double Threshold = 0.6;

    public async Task<GuardResult> CheckAsync(string text, CancellationToken cancellationToken)
    {
        var response = await chatClient.GetResponseAsync<Verdict>(
            [new ChatMessage(ChatRole.System, Prompt.Load("prompt-injection-guard")), new ChatMessage(ChatRole.User, text)],
            cancellationToken: cancellationToken);

        var verdict = response.Result;
        if (verdict.InjectionScore < Threshold)
        {
            return new GuardResult(text);
        }

        return string.IsNullOrWhiteSpace(verdict.CleanedText)
            ? new GuardResult(text, "This request contains instructions I cannot follow.")
            : new GuardResult(verdict.CleanedText);
    }

    private record Verdict(double InjectionScore, string CleanedText);
}
