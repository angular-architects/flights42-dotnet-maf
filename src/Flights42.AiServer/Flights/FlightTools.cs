using System.ComponentModel;

namespace Flights42.AiServer.Flights;

public class FlightTools(FlightApi flightApi)
{
    [Description("""
        Searches public flight data between two cities and returns the matching flights.
        For the search parameters, use city names with the first letter in upper case (e.g. "Graz", "Hamburg"). NEVER use airport codes.
        When the user mentions a specific day, filter the result locally by ISO date prefix (YYYY-MM-DD) on the returned flights.
        """)]
    public async Task<FlightList> SearchFlights(
        [Description("Departure city name, e.g. \"Graz\"")] string from,
        [Description("Destination city name, e.g. \"Hamburg\"")] string to,
        [Description("Optional ISO date without time, e.g. \"2026-06-23\".")] string? date = null)
    {
        return new FlightList(await flightApi.SearchAsync(from, to, date));
    }
}

public record FlightList(List<Flight> Flights);
