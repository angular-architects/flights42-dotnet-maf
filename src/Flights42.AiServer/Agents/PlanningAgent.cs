using Flights42.AiServer.Bookings;
using Flights42.AiServer.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class PlanningAgent
{
    public const string Name = "planningAgent";

    // Drafts plans together with the user; the ticketing agent executes them.
    public static void AddPlanningAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var bookings = sp.GetRequiredService<BookingTools>();

            return sp.GetRequiredKeyedService<IChatClient>(ChatClients.Advanced)
                .AsAIAgent(
                    name: name,
                    instructions: Prompt.Load("planning-agent"),
                    tools: [AIFunctionFactory.Create(bookings.FindBookedFlights, "findBookedFlightsTool")])
                .AsBuilder()
                .UseLogging()
                .Build(sp);
        }, ServiceLifetime.Scoped)
        .WithInMemorySessionStore(isolation => isolation.AllowMissingIsolationKey = true);
    }
}
