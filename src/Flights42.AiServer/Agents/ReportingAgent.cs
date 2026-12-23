using Flights42.AiServer.Prompts;
using Flights42.AiServer.Reporting;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class ReportingAgent
{
    public const string Name = "reportingAgent";

    public static void AddReportingAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var javaScript = sp.GetRequiredService<JavaScriptTools>();

            return sp.GetRequiredService<IChatClient>()
                .AsAIAgent(
                    name: name,
                    instructions: Prompt.Load("reporting-agent"),
                    tools: [AIFunctionFactory.Create(javaScript.ExecuteJavaScript, "executeJavaScript")])
                .AsBuilder()
                .UseLogging()
                .Build(sp);
        }, ServiceLifetime.Scoped);
    }
}
