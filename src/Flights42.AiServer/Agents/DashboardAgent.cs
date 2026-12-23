using Flights42.AiServer.A2ui;
using Flights42.AiServer.AgUi;
using Flights42.AiServer.Dashboard;
using Flights42.AiServer.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class DashboardAgent
{
    public const string Name = "dashboardAgent";

    // The model only chooses the tiles; the server builds the user interface
    // from them (see DashboardCompiler). That is faster and more reliable
    // than letting the model write the whole A2UI surface.
    public static void AddDashboardAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var dashboard = sp.GetRequiredService<DashboardTools>();

            return sp.GetRequiredService<IChatClient>()
                .AsAIAgent(
                    name: name,
                    instructions: Prompt.Load("dashboard-agent"),
                    tools: [AIFunctionFactory.Create(dashboard.RenderDashboard, "renderDashboard", serializerOptions: DashboardTools.JsonOptions)])
                .AsBuilder()
                .UseLogging()
                .UseA2uiUserActions()
                .UseLiveEvents(sp.GetRequiredService<LiveEvents>())
                .Build(sp);
        }, ServiceLifetime.Scoped);
    }
}
