using Flights42.AiServer.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class CheckinAgent
{
    public const string Name = "checkinAgent";

    // No server tools: the agent reads the ticket image (the model needs vision)
    // and fills the check-in form via the client tool fillCheckinForm.
    public static void AddCheckinAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
            sp.GetRequiredService<IChatClient>()
                .AsAIAgent(name: name, instructions: Prompt.Load("checkin-agent"))
                .AsBuilder()
                .UseLogging()
                .Build(sp));
    }
}
