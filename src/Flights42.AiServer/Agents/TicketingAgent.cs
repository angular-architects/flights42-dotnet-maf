using Flights42.AiServer.A2ui;
using Flights42.AiServer.AgUi;
using Flights42.AiServer.Bookings;
using Flights42.AiServer.Guards;
using Flights42.AiServer.Prompts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class TicketingAgent
{
    public const string Name = "ticketingAgent";

    public static void AddTicketingAgent(this IHostApplicationBuilder builder)
    {
        // Scoped: a new agent per request, so its tools can use per-request
        // services such as ToolSuspension and the typed HttpClient FlightApi.
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var bookings = sp.GetRequiredService<BookingTools>();
            var hotelAgent = sp.GetRequiredKeyedService<AIAgent>(HotelAgent.Name);

            var chatClient = sp.GetRequiredService<IChatClient>();

            return chatClient
                .AsAIAgent(
                    name: name,
                    instructions: Prompt.Load("ticketing-agent", "a2ui-instructions"),
                    tools:
                    [
                        AIFunctionFactory.Create(bookings.FindBookedFlights, "findBookedFlightsTool"),
                        AIFunctionFactory.Create(bookings.BookFlight, "bookFlightTool"),
                        AIFunctionFactory.Create(bookings.CancelFlight, "cancelFlightTool"),
                        AIFunctionFactory.Create(A2uiTools.RenderA2ui, A2uiTools.RenderToolName),
                        hotelAgent.AsAIFunction(),
                    ])
                .AsBuilder()
                .UseLogging()
                // Before UseA2uiUserActions: the guards only check what the user wrote.
                .UseInputGuards(
                    new BlockedWordsGuard(),
                    new OffTopicGuard(chatClient),
                    new PromptInjectionGuard(chatClient))
                .UseA2uiUserActions()
                .Use(agent => new ToolSuspensionAgent(agent, sp.GetRequiredService<ToolSuspension>()))
                .Build(sp);
        }, ServiceLifetime.Scoped)
        // The client only sends new messages; the server keeps the conversation.
        // There is no login in this demo, so sessions are only told apart by their thread id.
        .WithInMemorySessionStore(isolation => isolation.AllowMissingIsolationKey = true);
    }
}
