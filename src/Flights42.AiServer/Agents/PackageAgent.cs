using Flights42.AiServer.AgUi;
using Flights42.AiServer.Prompts;
using Flights42.AiServer.TravelPlanner;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class PackageAgent
{
    public const string Name = "packageAgent";

    // A plain-text variant of the travel planner (not used by the Angular client).
    public static void AddPackageAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var packageTour = sp.GetRequiredService<PackageTourTools>();

            return sp.GetRequiredService<IChatClient>()
                .AsAIAgent(
                    name: name,
                    instructions: Prompt.Load("package-agent"),
                    tools: [AIFunctionFactory.Create(packageTour.PackageTourWorkflow, "packageTourWorkflow")])
                .AsBuilder()
                .UseLogging()
                .UseLiveEvents(sp.GetRequiredService<LiveEvents>())
                .Build(sp);
        }, ServiceLifetime.Scoped);
    }
}
