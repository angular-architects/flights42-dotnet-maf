using Flights42.AiServer.Flights;

namespace Flights42.AiServer.Bookings;

// Plain REST endpoints the Angular client uses next to the agents
// (e.g. for "Undo" on the booking cards).
public static class BookingEndpoints
{
    public static void MapBookings(this IEndpointRouteBuilder app)
    {
        app.MapGet("/bookings", async (BookingStore store, FlightApi flightApi) =>
            Results.Ok(new { flights = await flightApi.FindByIdsAsync(store.BookedIds) }));

        app.MapPost("/bookings/{flightId:int}", BookAsync);
        app.MapDelete("/bookings/{flightId:int}", CancelAsync);
    }

    private static async Task<IResult> BookAsync(int flightId, BookingStore store, FlightApi flightApi)
    {
        if (store.IsBooked(flightId))
        {
            return Results.Conflict(BookingResult.Failure("ALREADY_BOOKED", $"Flight {flightId} is already booked."));
        }

        var flight = await flightApi.FindByIdAsync(flightId);
        if (flight is null)
        {
            return Results.NotFound(BookingResult.Failure("NOT_FOUND", $"Flight {flightId} does not exist."));
        }

        store.Add(flightId);
        return Results.Ok(new BookingResult(true, $"Booked flight {flightId}.", flight));
    }

    private static async Task<IResult> CancelAsync(int flightId, BookingStore store, FlightApi flightApi)
    {
        if (!store.IsBooked(flightId))
        {
            return Results.NotFound(BookingResult.Failure("NOT_BOOKED", $"Flight {flightId} is not booked."));
        }

        var flight = await flightApi.FindByIdAsync(flightId);
        store.Remove(flightId);

        return flight is null
            ? Results.NotFound(BookingResult.Failure("NOT_FOUND", $"Flight {flightId} could not be loaded after cancellation."))
            : Results.Ok(new BookingResult(true, $"Cancelled flight {flightId}.", flight));
    }
}
