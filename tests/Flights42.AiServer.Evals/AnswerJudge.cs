using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Evals;

// LLM as a judge: another model call decides whether an answer matches the expected one.
public class AnswerJudge(IChatClient chatClient)
{
    public async Task<Grade> GradeAsync(string question, AgentResponse response, string expectedAnswer)
    {
        var prompt = $"""
            The assistant answers by calling tools, so its answer consists
            of its text, its tool calls and their results.

            Question: {question}
            Expected answer: {expectedAnswer}
            Answer:
            {Render(response)}

            Score 1 if the answer matches the expected answer, otherwise 0.
            """;

        var grade = await chatClient.GetResponseAsync<Grade>(
        [
            new ChatMessage(ChatRole.System, "You grade the answers of a flight booking assistant."),
            new ChatMessage(ChatRole.User, prompt),
        ]);

        return grade.Result;
    }

    private static string Render(AgentResponse response)
    {
        var lines = response.Messages
            .SelectMany(message => message.Contents)
            .Select(content => content switch
            {
                TextContent text => text.Text,
                FunctionCallContent call => $"Tool call {call.Name}: {JsonSerializer.Serialize(call.Arguments)}",
                FunctionResultContent result => $"Tool result: {JsonSerializer.Serialize(result.Result)}",
                _ => null,
            })
            .OfType<string>();

        return string.Join("\n", lines);
    }
}

public record Grade(string Reason, int Score);
