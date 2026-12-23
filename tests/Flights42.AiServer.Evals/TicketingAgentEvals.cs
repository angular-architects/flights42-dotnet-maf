using Microsoft.Agents.AI;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace Flights42.AiServer.Evals;

// Evals call the real model, so they need OPENAI_API_KEY and are slower than unit tests.
// WebApplicationFactory starts the server in memory: the agents are exactly as configured in Program.cs.
public class TicketingAgentEvals(WebApplicationFactory<Program> server) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task CancelMyFlightToFrance()
    {
        var response = await AskTicketingAgentAsync("Cancel my flight to France");

        // Cancelling waits for the user's approval, so nothing is cancelled here.
        Assert.Contains(ToolCalls(response), call =>
            call.Name == "cancelFlightTool" && call.Arguments?["flightId"]?.ToString() == "516");
    }

    [Theory]
    [InlineData("Did I book France?", "Yes, the flight from Graz to Paris is booked")]
    [InlineData("Show my flight to France", "Shows the booked flight from Graz to Paris and no other")]
    public async Task AnswersQuestionsAboutBookedFlights(string question, string expectedAnswer)
    {
        // Models are not deterministic, so we ask five times.
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => AskTicketingAgentAsync(question)));

        // Every answer must be based on the booked flights ...
        Assert.All(responses, response =>
            Assert.Contains(ToolCalls(response), call => call.Name == "findBookedFlightsTool"));

        // ... and at least 80 % of the answers must be right.
        var judge = new AnswerJudge(server.Services.GetRequiredService<IChatClient>());
        var grades = await Task.WhenAll(responses.Select(response => judge.GradeAsync(question, response, expectedAnswer)));

        Assert.True(
            grades.Average(grade => grade.Score) >= 0.8,
            string.Join("\n", grades.Select(grade => $"{grade.Score}: {grade.Reason}")));
    }

    private async Task<AgentResponse> AskTicketingAgentAsync(string question)
    {
        using var scope = server.Services.CreateScope();
        var agent = scope.ServiceProvider.GetRequiredKeyedService<AIAgent>("ticketingAgent");

        return await agent.RunAsync(question);
    }

    private static IEnumerable<FunctionCallContent> ToolCalls(AgentResponse response) =>
        response.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>();
}
