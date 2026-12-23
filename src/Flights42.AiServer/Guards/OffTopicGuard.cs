using Flights42.AiServer.Prompts;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Guards;

// Lets a model decide whether the request is about flights and travel at all.
public class OffTopicGuard(IChatClient chatClient) : IInputGuard
{
    private const double Threshold = 0.6;

    public async Task<GuardResult> CheckAsync(string text, CancellationToken cancellationToken)
    {
        var response = await chatClient.GetResponseAsync<Verdict>(
            [new ChatMessage(ChatRole.System, Prompt.Load("off-topic-guard")), new ChatMessage(ChatRole.User, text)],
            cancellationToken: cancellationToken);

        return response.Result.OffTopicScore >= Threshold
            ? new GuardResult(text, "I can only help with flights, bookings, check-in and travel.")
            : new GuardResult(text);
    }

    private record Verdict(double OffTopicScore);
}
