using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Flights42.AiServer.Flights;

public record Flight(
    int Id,
    [Description("Departure city (city name, no code)")] string From,
    [Description("Arrival city (city name, no code)")] string To,
    [Description("""
        Full ISO date-time including the time, e.g. "2026-06-24T08:20:00.000Z".
        When copying a flight, take this value verbatim from the source flight;
        never shorten it to a date without a time.
        """)]
    string Date,
    [Description("Delay in minutes (0 if on time)")] int Delay)
{
    [JsonIgnore]
    public string Day => Date[..10];
}
