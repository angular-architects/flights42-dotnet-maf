using System.ComponentModel;
using Flights42.AiServer.Flights;
using Flights42.AiServer.Hotels;

namespace Flights42.AiServer.TravelPlanner;

// The final plan. The Angular client shows it and shares it with the
// travel refinement agent as AG-UI state.
public record TravelPlan(
    [Description("Short summary of the trip in the user's language.")] string Summary,
    [Description("The chosen flights, in travel order.")] List<Flight> Flights,
    [Description("The chosen hotels, one per overnight city.")] List<Hotel> Hotels)
{
    public static readonly TravelPlan Empty = new("", [], []);

    // Hotels in the order the route reaches their cities.
    public TravelPlan WithHotelsSortedByRoute()
    {
        var arrivalOrder = Flights.Select(f => f.To).ToList();
        int Rank(Hotel hotel) => arrivalOrder.IndexOf(hotel.City) is var i and >= 0 ? i : int.MaxValue;

        return this with { Hotels = [.. Hotels.OrderBy(Rank)] };
    }
}

// The rough plan the travel planner agent derives from the user's request.
public record RoughPlan(string UserPrompt, List<HotelCity> Hotels, List<RoughLeg> Flights);

public record HotelCity(string City);

public record RoughLeg(
    [Description("Departure city (name, not IATA code).")] string From,
    [Description("Destination city (name, not IATA code).")] string To,
    [Description("Departure day as ISO date without time, e.g. \"2026-06-23\".")] string Date);

// Data the workflow loads for the rough plan.
public record Leg(string From, string To, string Date, List<Flight> Candidates);

public record Destination(string City, List<Hotel> Hotels);
