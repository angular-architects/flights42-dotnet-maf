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
        var serviceTier = models["ServiceTier"];

        builder.Services.AddChatClient(CreateChatClient(responses, models["Model"]!, serviceTier))
            .UseFunctionInvocation(configure: ConfigureTools);
        builder.Services.AddKeyedChatClient(Advanced, CreateChatClient(responses, models["AdvancedModel"]!, serviceTier))
            .UseFunctionInvocation(configure: ConfigureTools);
    }

    // Uses OpenAI's Responses API. The conversation is kept by the agent
    // session on our side, so OpenAI does not need to store the responses.
    // Instead, we get the model's reasoning in encrypted form and send it back.
    private static IChatClient CreateChatClient(ResponsesClient responses, string model, string? serviceTier) =>
        responses.AsIChatClient(model)
            .AsBuilder()
            .ConfigureOptions(options => options.RawRepresentationFactory = _ => new CreateResponseOptions
            {
                StoredOutputEnabled = false,
                IncludedProperties = { IncludedResponseProperty.ReasoningEncryptedContent },
                // E.g. "priority": faster but more expensive. Empty: the default of the OpenAI project.
                ServiceTier = string.IsNullOrEmpty(serviceTier) ? default(ResponseServiceTier?) : new ResponseServiceTier(serviceTier),
            })
            .Build();

    // Passes tool errors (e.g. a broken JavaScript snippet) to the model,
    // so it can correct its call.
    private static void ConfigureTools(FunctionInvokingChatClient tools) =>
        tools.IncludeDetailedErrors = true;
}
