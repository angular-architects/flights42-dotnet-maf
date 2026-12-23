using Flights42.AiServer.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class PlanFinalizerAgent
{
    public const string Name = "planFinalizerAgent";

    // Last step of the package tour workflow: picks the concrete flights and hotels.
    public static void AddPlanFinalizerAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
            sp.GetRequiredKeyedService<IChatClient>(ChatClients.Advanced)
                .AsAIAgent(new ChatClientAgentOptions
                {
                    Name = name,
                    ChatOptions = new()
                    {
                        Instructions = Prompt.Load("plan-finalizer-agent"),
                        Reasoning = new() { Effort = ReasoningEffort.High },
                    },
                })
                .AsBuilder()
                .UseLogging()
                .Build(sp));
    }
}
