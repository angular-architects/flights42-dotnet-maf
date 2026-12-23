using Flights42.AiServer.Flights;
using Flights42.AiServer.Hotels;
using Flights42.AiServer.Prompts;
using Flights42.AiServer.TravelPlanner;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Agents;

public static class TravelRefinementAgent
{
    public const string Name = "travelRefinementAgent";

    // Refines the travel plan in a chat. The plan is AG-UI shared state (see TravelPlanState).
    public static void AddTravelRefinementAgent(this IHostApplicationBuilder builder)
    {
        builder.AddAIAgent(Name, (sp, name) =>
        {
            var flights = sp.GetRequiredService<FlightTools>();
            var plan = sp.GetRequiredService<TravelPlanTools>();

            return sp.GetRequiredKeyedService<IChatClient>(ChatClients.Advanced)
                .AsAIAgent(new ChatClientAgentOptions
                {
                    Name = name,
                    ChatOptions = new()
                    {
                        Instructions = Prompt.Load("travel-refinement-agent"),
                        Reasoning = new() { Effort = ReasoningEffort.High },
                        Tools =
                        [
                            AIFunctionFactory.Create(flights.SearchFlights, "searchFlights"),
                            AIFunctionFactory.Create(HotelTools.FindHotels, "findHotels"),
                            AIFunctionFactory.Create(plan.GetTravelPlan, "getTravelPlan"),
                            AIFunctionFactory.Create(plan.SetTravelPlan, "setTravelPlan"),
                            AIFunctionFactory.Create(plan.AddFlightToPlan, "addFlightToPlan"),
                            AIFunctionFactory.Create(plan.RemoveFlightFromPlan, "removeFlightFromPlan"),
                            AIFunctionFactory.Create(plan.ReplaceFlightInPlan, "replaceFlightInPlan"),
                            AIFunctionFactory.Create(plan.AddHotelToPlan, "addHotelToPlan"),
                            AIFunctionFactory.Create(plan.RemoveHotelFromPlan, "removeHotelFromPlan"),
                        ],
                    },
                })
                .AsBuilder()
                .UseLogging()
                .UseTravelPlanState(plan)
                .Build(sp);
        }, ServiceLifetime.Scoped)
        .WithInMemorySessionStore(isolation => isolation.AllowMissingIsolationKey = true);
    }
}
