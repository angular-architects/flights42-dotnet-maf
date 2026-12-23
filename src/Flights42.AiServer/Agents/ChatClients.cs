using Microsoft.Extensions.AI;
using Microsoft.Agents.AI;
using OpenAI;
using OpenAI.Responses;

namespace Flights42.AiServer.Agents;

public static class ChatClients
{
    // Service key of the stronger (and slower) model for planning tasks.
    public const string Advanced = "advanced";

    public static void AddOpenAIChatClients(this IHostApplicationBuilder builder)
    {
        var apiKey = builder.Configuration["OPENAI_API_KEY"]
            ?? throw new InvalidOperationException("Please set OPENAI_API_KEY via User Secrets or as an environment variable (see README.md).");

        var responses = new OpenAIClient(apiKey).GetResponsesClient();
        var models = builder.Configuration.GetSection("OpenAI");

        builder.Services.AddChatClient(CreateChatClient(responses, models["Model"]!))
            .UseFunctionInvocation(configure: ConfigureTools);
        builder.Services.AddKeyedChatClient(Advanced, CreateChatClient(responses, models["AdvancedModel"]!))
            .UseFunctionInvocation(configure: ConfigureTools);
    }

    // Uses OpenAI's Responses API. The conversation is kept by the agent
    // session on our side, so OpenAI does not need to store the responses.
    private static IChatClient CreateChatClient(ResponsesClient responses, string model) =>
        responses.AsIChatClientWithStoredOutputDisabled(model);

    // Passes tool errors (e.g. a broken JavaScript snippet) to the model,
    // so it can correct its call.
    private static void ConfigureTools(FunctionInvokingChatClient tools) =>
        tools.IncludeDetailedErrors = true;
}
