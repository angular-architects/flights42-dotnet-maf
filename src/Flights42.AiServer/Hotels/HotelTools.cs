using System.ComponentModel;
using Flights42.AiServer.Flights;

namespace Flights42.AiServer.Hotels;

public record Hotel(
    [Description("Stable hotel id (e.g. \"grand-palace\")")] string Id,
    [Description("Full hotel name including the city")] string Name,
    [Description("Star rating from 1 to 5")] int Stars,
    [Description("Hotel image URL copied verbatim from the findHotels result (e.g. \"/assets/hotels/grand-palace.svg\"). Never invent or rewrite it.")] string ImageUrl,
    [Description("City the hotel is located in")] string City);

public record HotelList(string City, List<Hotel> Hotels);

public static class HotelTools
{
    [Description("Returns three hotel options for the given city. Each hotel has a different star rating (3, 4 and 5 stars).")]
    public static HotelList FindHotels([Description("The city to search hotels for.")] string city) =>
        new(city, FindHotelsForCity(city));

    // Mock data: the same three hotels in every city. The canonical city name
    // keeps them consistent with the flight data (e.g. "Vienna" -> "Wien").
    public static List<Hotel> FindHotelsForCity(string city)
    {
        var canonical = CityAliases.Canonical(city);

        return
        [
            new("budget-hotel", $"Budget Hotel {canonical}", 3, "/assets/hotels/biz-hotel.svg", canonical),
            new("biz-hotel", $"Biz Hotel {canonical}", 4, "/assets/hotels/skyline-suites.svg", canonical),
            new("grand-palace", $"Grand Palace {canonical}", 5, "/assets/hotels/grand-palace.svg", canonical),
        ];
    }
}
