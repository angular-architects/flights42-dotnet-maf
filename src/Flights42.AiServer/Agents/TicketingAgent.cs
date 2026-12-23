using Flights42.AiServer.A2ui;
using Flights42.AiServer.AgUi;
using Flights42.AiServer.Bookings;
using Flights42.AiServer.Guards;
using Flights42.AiServer.McpApps;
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
        // With MCP Apps, hotels come from an MCP server instead of the hotelAgent.
        var mcpApps = builder.Configuration.GetSection("McpApps");
        var useMcpApps = mcpApps.GetValue<bool>("Enabled");

        // Scoped: a new agent per request, so its tools can use per-request
        // services such as ToolSuspension and the typed HttpClient FlightApi.
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var bookings = sp.GetRequiredService<BookingTools>();
            var chatClient = sp.GetRequiredService<IChatClient>();

            List<AITool> tools =
            [
                AIFunctionFactory.Create(bookings.FindBookedFlights, "findBookedFlightsTool"),
                AIFunctionFactory.Create(bookings.BookFlight, "bookFlightTool"),
                AIFunctionFactory.Create(bookings.CancelFlight, "cancelFlightTool"),
                AIFunctionFactory.Create(A2uiTools.RenderA2ui, A2uiTools.RenderToolName),
            ];
            if (!useMcpApps)
            {
                tools.Add(sp.GetRequiredKeyedService<AIAgent>(HotelAgent.Name).AsAIFunction());
            }

            var pipeline = chatClient
                .AsAIAgent(
                    name: name,
                    instructions: Prompt.Load("ticketing-agent", useMcpApps ? "hotels-mcp" : "hotels", "a2ui-instructions"),
                    tools: tools)
                .AsBuilder()
                .UseLogging();

            if (useMcpApps)
            {
                pipeline
                    .UseLiveEvents(sp.GetRequiredService<LiveEvents>())
                    .UseMcpApps(new McpServer("hotels", mcpApps["HotelsUrl"]!));
            }

            return pipeline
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
