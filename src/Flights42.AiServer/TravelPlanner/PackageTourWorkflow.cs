using System.Text.Json;
using Flights42.AiServer.Agents;
using Flights42.AiServer.Flights;
using Flights42.AiServer.Hotels;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Workflows;

namespace Flights42.AiServer.TravelPlanner;

// Takes a rough plan, loads flights and hotels for it deterministically,
// then lets an agent pick the concrete flights and hotels:
//
//   findFlights  ->  findHotels  ->  finalize
public class PackageTourWorkflow(FlightApi flightApi, [FromKeyedServices(PlanFinalizerAgent.Name)] AIAgent finalizer)
{
    public Workflow Build()
    {
        var findFlights = new FindFlightsStep(flightApi);
        var findHotels = new FindHotelsStep();
        var finalize = new FinalizeStep(finalizer);

        return new WorkflowBuilder(findFlights)
            .AddEdge(findFlights, findHotels)
            .AddEdge(findHotels, finalize)
            .WithOutputFrom(finalize)
            .Build();
    }
}

// Messages passed from step to step.
public record LoadedFlights(RoughPlan Request, List<Leg> Legs);

public record LoadedData(RoughPlan Request, List<Leg> Legs, List<Destination> Destinations);

// Reports a call to a data service, so the client can show it.
public record ServiceCall(string Step, string Tool, object Args, object Result);

public class ServiceCallEvent(ServiceCall call) : WorkflowEvent(call)
{
    public ServiceCall Call => call;
}

// Loads flight candidates for every leg of the rough plan, restricted to the planned day.
public class FindFlightsStep(FlightApi flightApi) : Executor<RoughPlan, LoadedFlights>("findFlights")
{
    public override async ValueTask<LoadedFlights> HandleAsync(RoughPlan plan, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        List<Leg> legs = [];

        foreach (var leg in plan.Flights)
        {
            var candidates = await flightApi.SearchAsync(leg.From, leg.To, leg.Date, cancellationToken);
            await context.AddEventAsync(new ServiceCallEvent(new("findFlights", "searchFlights", leg, candidates)), cancellationToken);

            legs.Add(new Leg(leg.From, leg.To, leg.Date, candidates));
        }

        return new LoadedFlights(plan, legs);
    }
}

// Loads hotel options for every city the traveller stays in overnight (no agent needed).
public class FindHotelsStep() : Executor<LoadedFlights, LoadedData>("findHotels")
{
    public override async ValueTask<LoadedData> HandleAsync(LoadedFlights input, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        List<Destination> destinations = [];

        foreach (var city in OvernightCities(input.Legs))
        {
            var hotels = HotelTools.FindHotelsForCity(city);
            await context.AddEventAsync(new ServiceCallEvent(new("findHotels", "findHotels", new { city }, new { city, hotels })), cancellationToken);

            destinations.Add(new Destination(city, hotels));
        }

        return new LoadedData(input.Request, input.Legs, destinations);
    }

    // A city is an overnight city when the next leg leaves on a later day than we arrived.
    private static IEnumerable<string> OvernightCities(List<Leg> legs) =>
        legs.Zip(legs.Skip(1))
            .Where(pair => string.CompareOrdinal(pair.Second.Date[..10], pair.First.Date[..10]) > 0)
            .Select(pair => CityAliases.Canonical(pair.First.To))
            .Distinct();
}

// Lets an agent pick one flight per leg and one hotel per city.
public class FinalizeStep(AIAgent finalizer) : Executor<LoadedData, TravelPlan>("finalize")
{
    public override async ValueTask<TravelPlan> HandleAsync(LoadedData input, IWorkflowContext context, CancellationToken cancellationToken = default)
    {
        var prompt = $"""
            Original user request: {input.Request.UserPrompt}

            Available flights per leg (in travel order):
            {Json(input.Legs)}

            Available hotels per city:
            {Json(input.Destinations)}
            """;

        var response = await finalizer.RunAsync<TravelPlan>(prompt, cancellationToken: cancellationToken);

        return OnlyLoadedOptions(response.Result, input);
    }

    // Never trust the model blindly: keep only flights and hotels we actually
    // loaded and fall back to the first option where it picked nothing valid.
    private static TravelPlan OnlyLoadedOptions(TravelPlan chosen, LoadedData input)
    {
        var flights = input.Legs
            .Where(leg => leg.Candidates.Count > 0)
            .Select(leg => leg.Candidates.FirstOrDefault(c => chosen.Flights.Any(f => f.Id == c.Id)) ?? leg.Candidates[0])
            .ToList();

        var hotels = input.Destinations
            .Select(d => d.Hotels.FirstOrDefault(h => chosen.Hotels.Any(c => c.City == h.City && c.Id == h.Id)) ?? d.Hotels[0])
            .ToList();

        return new TravelPlan(chosen.Summary, flights, hotels);
    }

    private static string Json(object value) =>
        JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerOptions.Web) { WriteIndented = true });
}
