using System.Globalization;
using Flights42.AiServer.Flights;

namespace Flights42.AiServer.Bookings;

// Result of booking or cancelling a flight. The Angular action cards and the
// /bookings endpoints both expect this shape: { ok, result, flight?, code? }.
public record BookingResult(
    bool Ok,
    string Result,
    Flight? Flight = null,
    string? Code = null,
    string? PaymentMethod = null)
{
    public static BookingResult Failure(string code, string result) => new(false, result, Code: code);

    // e.g. "31 Dec 2026, 15:40" (UTC)
    public static string FormatDate(string isoDate) =>
        DateTimeOffset.TryParse(isoDate, CultureInfo.InvariantCulture, out var date)
            ? date.UtcDateTime.ToString("d MMM yyyy, HH:mm", CultureInfo.GetCultureInfo("en-GB"))
            : isoDate;
}
