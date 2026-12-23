using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Flights42.AiServer.Dashboard;

// The compact dashboard spec the model produces: a list of tiles.
// The server turns it into an A2UI surface (see DashboardCompiler),
// so the model never writes A2UI itself.
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(FlightsTableTile), "flightsTable")]
[JsonDerivedType(typeof(DelayedFlightsTableTile), "delayedFlightsTable")]
[JsonDerivedType(typeof(DelayShareChartTile), "delayShareChart")]
[JsonDerivedType(typeof(DelaysPerDayChartTile), "delaysPerDayChart")]
[JsonDerivedType(typeof(BoardingPassesTile), "boardingPasses")]
[JsonDerivedType(typeof(BookedFlightsListTile), "bookedFlightsList")]
[JsonDerivedType(typeof(FlightSearchTile), "flightSearch")]
[JsonDerivedType(typeof(RentalCarsTile), "rentalCars")]
[JsonDerivedType(typeof(HotelsTile), "hotels")]
[JsonDerivedType(typeof(WeatherListTile), "weatherList")]
public abstract record DashboardTile;

// A tile that shows the flights of one route.
public abstract record RouteTile(
    [property: Description("Departure city, e.g. \"Graz\".")] string From,
    [property: Description("Destination city, e.g. \"Hamburg\".")] string To) : DashboardTile;

public record FlightsTableTile(
    string From,
    string To,
    [property: Description("Maximum number of flight rows to display. Defaults to 30.")] int? MaxRows = null)
    : RouteTile(From, To);

public record DelayedFlightsTableTile(
    string From,
    string To,
    [property: Description("Maximum number of flight rows to display. Defaults to 30.")] int? MaxRows = null)
    : RouteTile(From, To);

public record DelayShareChartTile(
    string From,
    string To,
    [property: Description("\"pie\" or \"bar\". Defaults to \"pie\".")] string? ChartType = null)
    : RouteTile(From, To);

public record DelaysPerDayChartTile(string From, string To) : RouteTile(From, To);

public record BoardingPassesTile(
    [property: Description("Number of upcoming booked flights to show (at most 8). Defaults to 2.")] int? Count = null)
    : DashboardTile;

public record BookedFlightsListTile(
    [property: Description("Whether to render a \"Check in\" button per booked flight. Defaults to true.")] bool? ShowCheckInButton = null,
    [property: Description("Whether to enrich each flight entry with a weather forecast for the destination. Defaults to true.")] bool? ShowWeather = null,
    [property: Description("Maximum number of booked flights to list. Defaults to no limit.")] int? MaxRows = null)
    : DashboardTile;

public record FlightSearchTile(
    [property: Description("Defaults to \"Graz\".")] string? DefaultFrom = null,
    [property: Description("Defaults to \"Hamburg\".")] string? DefaultTo = null)
    : DashboardTile;

public record RentalCarsTile(
    [property: Description("Defaults to the destination of the next booked flight, otherwise \"Hamburg\".")] string? City = null,
    [property: Description("Maximum number of cars to list. Defaults to no limit.")] int? MaxItems = null)
    : DashboardTile;

public record HotelsTile(
    [property: Description("Defaults to the destination of the next booked flight, otherwise \"Hamburg\".")] string? City = null,
    [property: Description("Maximum number of hotels to list. Defaults to no limit.")] int? MaxItems = null)
    : DashboardTile;

public record WeatherListTile(
    [property: Description("Maximum number of destination forecasts to list. Defaults to no limit.")] int? MaxRows = null)
    : DashboardTile;
