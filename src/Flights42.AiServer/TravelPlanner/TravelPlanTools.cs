using System.ComponentModel;
using Flights42.AiServer.Flights;
using Flights42.AiServer.Hotels;

namespace Flights42.AiServer.TravelPlanner;

// Tools to change the travel plan. The plan itself is AG-UI shared state:
// TravelPlanState loads it from the client before the run and sends it back afterwards.
// Registered as a scoped service, so every request works on its own plan.
public class TravelPlanTools
{
    public TravelPlan Plan { get; set; } = TravelPlan.Empty;

    [Description("""
        Returns the current travel plan: { summary, flights, hotels }. The plan shown above the
        conversation is a snapshot from the start of your turn — call this tool to see the
        current state after you changed the plan, and to verify it.
        """)]
    public TravelPlan GetTravelPlan() => Plan;

    [Description("""
        Replaces the ENTIRE travel plan with a new, fully consistent one (flights in travel
        order + one hotel per overnight city). Use this whenever a change affects more than one
        item or the city sequence — e.g. changing a flight leg that also changes the destination
        city (a hotel must be swapped) or the connecting/return flight. Build the complete new
        plan first (search any new flights/hotels), then commit it here in one go.
        Only call on explicit user request.
        """)]
    public object SetTravelPlan(
        [Description("The complete list of flights, in travel order.")] List<Flight> flights,
        [Description("The complete list of hotels, one per overnight city.")] List<Hotel> hotels,
        [Description("Optional new summary. If omitted, the current summary is kept.")] string? summary = null)
    {
        Commit(new TravelPlan(summary ?? Plan.Summary, flights, hotels));
        return new { flights = flights.Count, hotels = hotels.Count };
    }

    [Description("Adds a flight to the current travel plan. Only call this when the user explicitly asks to add a flight to the plan.")]
    public object AddFlightToPlan([Description("The flight to add to the plan")] Flight flight)
    {
        var flights = Plan.Flights.Any(f => f.Id == flight.Id)
            ? Plan.Flights.Select(f => f.Id == flight.Id ? flight : f).ToList()
            : [.. Plan.Flights, flight];

        Commit(Plan with { Flights = flights });
        return new { added = flight.Id };
    }

    [Description("Removes a flight from the current travel plan by its id. Only call this when the user explicitly asks to remove a flight.")]
    public object RemoveFlightFromPlan([Description("Id of the flight to remove from the plan")] int flightId)
    {
        Commit(Plan with { Flights = [.. Plan.Flights.Where(f => f.Id != flightId)] });
        return new { removed = flightId };
    }

    [Description("Replaces a flight in the current travel plan with another one. Use this when the user wants a different flight instead of the current one on a route. Only call on explicit request.")]
    public object ReplaceFlightInPlan(
        [Description("Id of the flight currently in the plan that should be replaced")] int oldFlightId,
        [Description("The new flight to use instead")] Flight flight)
    {
        Commit(Plan with { Flights = [.. Plan.Flights.Select(f => f.Id == oldFlightId ? flight : f)] });
        return new { replaced = oldFlightId, with = flight.Id };
    }

    [Description("Adds a hotel to the current travel plan, or replaces the existing hotel for the same city (the plan holds at most one hotel per city). Use this both for adding a hotel and for swapping a city's hotel for a different one. Only call when the user explicitly asks for it.")]
    public object AddHotelToPlan([Description("The hotel to add to the plan")] Hotel hotel)
    {
        Commit(Plan with { Hotels = [.. Plan.Hotels.Where(h => h.City != hotel.City), hotel] });
        return new { added = hotel.Id };
    }

    [Description("Removes a hotel from the current travel plan by its id. Only call this when the user explicitly asks to remove a hotel.")]
    public object RemoveHotelFromPlan([Description("Id of the hotel to remove from the plan")] string hotelId)
    {
        Commit(Plan with { Hotels = [.. Plan.Hotels.Where(h => h.Id != hotelId)] });
        return new { removed = hotelId };
    }

    private void Commit(TravelPlan plan) => Plan = plan.WithHotelsSortedByRoute();
}
