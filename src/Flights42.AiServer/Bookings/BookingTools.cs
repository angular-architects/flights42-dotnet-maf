using System.ComponentModel;
using Flights42.AiServer.AgUi;
using Flights42.AiServer.Flights;
using static Flights42.AiServer.Bookings.BookingResult;

namespace Flights42.AiServer.Bookings;

public class BookingTools(BookingStore store, FlightApi flightApi, ToolSuspension suspension)
{
    private static readonly BookingResult AwaitingApproval = Failure("AWAITING_APPROVAL", "Awaiting user approval.");

    [Description("Returns the flights that are already booked by the current passenger.")]
    public async Task<FlightList> FindBookedFlights() =>
        new(await flightApi.FindByIdsAsync(store.BookedIds));

    [Description("""
        Books a flight for the current passenger. Requires the user to choose a payment method
        (credit card or bonus miles) once pre-checks pass; the user may also cancel.
        Fails if the flight does not exist or is already booked.
        """)]
    public async Task<BookingResult> BookFlight([Description("The id of the flight to book.")] int flightId)
    {
        var selection = suspension.GetResumeData<PaymentSelection>()?.Selection;

        if (selection == "cancel")
        {
            return Failure("USER_CANCELLED", $"Booking of flight {flightId} was cancelled by the user.");
        }

        if (store.IsBooked(flightId))
        {
            return Failure("ALREADY_BOOKED", $"Flight {flightId} is already booked.");
        }

        var flight = await flightApi.FindByIdAsync(flightId);
        if (flight is null)
        {
            return Failure("NOT_FOUND", $"Flight {flightId} does not exist.");
        }

        if (selection is null)
        {
            suspension.Suspend(
                $"How would you like to pay for flight {flightId} from {flight.From} to {flight.To} on {FormatDate(flight.Date)}?",
                new SuspendOption("Pay with credit card", new PaymentSelection("creditCard")),
                new SuspendOption("Pay with bonus miles", new PaymentSelection("miles")),
                new SuspendOption("Cancel", new PaymentSelection("cancel")));

            return AwaitingApproval;
        }

        store.Add(flightId);

        var paidWith = selection == "miles" ? "bonus miles" : "credit card";
        return new BookingResult(
            true,
            $"Booked flight {flightId} from {flight.From} to {flight.To} on {FormatDate(flight.Date)} (paid with {paidWith}).",
            flight,
            PaymentMethod: selection);
    }

    [Description("""
        Cancels a previously booked flight for the current passenger.
        Requires explicit user approval once pre-checks pass. Fails if the flight is not booked.
        """)]
    public async Task<BookingResult> CancelFlight([Description("The id of the flight to cancel.")] int flightId)
    {
        var approval = suspension.GetResumeData<Approval>();

        if (approval is { Approved: false })
        {
            return Failure("USER_CANCELLED", $"Cancellation of flight {flightId} was cancelled by the user.");
        }

        if (!store.IsBooked(flightId))
        {
            return Failure("NOT_BOOKED", $"Flight {flightId} is not booked.");
        }

        var flight = await flightApi.FindByIdAsync(flightId);

        if (approval is null)
        {
            var details = flight is null ? "" : $" from {flight.From} to {flight.To} on {FormatDate(flight.Date)}";
            suspension.Suspend(
                $"Cancel flight {flightId}{details}?",
                new SuspendOption("Accept", new Approval(true)),
                new SuspendOption("Decline", new Approval(false)));

            return AwaitingApproval;
        }

        store.Remove(flightId);

        return flight is null
            ? Failure("NOT_FOUND", $"Flight {flightId} could not be loaded after cancellation.")
            : new BookingResult(true, $"Cancelled flight {flightId} from {flight.From} to {flight.To} on {FormatDate(flight.Date)}.", flight);
    }
}

// Payloads of the buttons the client shows for a suspended tool call.
public record PaymentSelection(string Selection);

public record Approval(bool Approved);
