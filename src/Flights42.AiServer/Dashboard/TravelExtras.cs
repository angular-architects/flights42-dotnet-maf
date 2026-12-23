namespace Flights42.AiServer.Dashboard;

public record HotelOffer(string Name, int Stars, int PricePerNight, string ImagePath);

public record RentalCar(string Category, string Model, int PricePerDay, string ImagePath);

public record WeatherForecast(string City, string Date, string Condition, int TemperatureC)
{
    public string Icon => Condition switch
    {
        "Sunny" => "☀️",
        "Partly cloudy" => "⛅",
        "Cloudy" => "☁️",
        "Rain" => "🌧️",
        "Thunder" => "⛈️",
        _ => "🌤️",
    };
}

// Mocked hotels, rental cars and weather for the dashboard. The results only
// depend on the city (and date), so re-rendering a dashboard shows the same data.
// Prices are in EUR; the images are served from wwwroot/images.
public static class TravelExtras
{
    private const string Lobby = "/images/hotels/hotel-lobby.webp";
    private const string Luxury = "/images/hotels/hotel-luxury.webp";
    private const string Exterior = "/images/hotels/hotel-exterior.webp";
    private const string Interior = "/images/hotels/hotel-interior.webp";

    private static readonly Dictionary<string, HotelOffer[]> HotelsByCity = new()
    {
        ["hamburg"] =
        [
            new("Hafenpark Hamburg", 4, 159, Lobby),
            new("Hotel Atlantic Kempinski", 5, 289, Luxury),
            new("Motel One Alster", 3, 89, Exterior),
        ],
        ["london"] =
        [
            new("The Savoy", 5, 449, Interior),
            new("The Hoxton Shoreditch", 4, 219, Lobby),
            new("Premier Inn County Hall", 3, 119, Exterior),
        ],
        ["graz"] =
        [
            new("Schloss Eggenberg Boutique", 4, 149, Exterior),
            new("Hotel Wiesler", 4, 179, Lobby),
            new("B&B Hotel Graz", 3, 79, Interior),
        ],
    };

    private static readonly HotelOffer[] OtherHotels =
    [
        new("Grand Plaza Hotel", 5, 259, Lobby),
        new("Riverside Boutique", 4, 169, Interior),
        new("City Inn Express", 3, 89, Exterior),
    ];

    // Three categories with three models each; the city decides which model you get.
    private static readonly (string Category, int BasePrice, (string Name, string Image)[] Models)[] CarCategories =
    [
        ("Compact", 39, [("VW Polo", "vw-polo.webp"), ("Opel Corsa", "opel-corsa.webp"), ("Renault Clio", "renault-clio.webp")]),
        ("Estate", 69, [("Skoda Octavia", "skoda-octavia.webp"), ("VW Passat Variant", "vw-passat-variant.webp"), ("Ford Mondeo Turnier", "ford-mondeo.webp")]),
        ("Premium", 119, [("BMW 5", "bmw-5.webp"), ("Mercedes E-Class", "mercedes-e-class.webp"), ("Audi A6", "audi-a6.webp")]),
    ];

    private static readonly string[] Conditions = ["Sunny", "Partly cloudy", "Cloudy", "Rain", "Thunder"];

    public static List<HotelOffer> SearchHotels(string city)
    {
        var key = city.ToLowerInvariant().Trim();
        var seed = Seed(key);

        // Unknown cities get the generic hotels, in a different order per city.
        var hotels = HotelsByCity.GetValueOrDefault(key) ?? Rotate(OtherHotels, (int)(seed % OtherHotels.Length));

        return hotels
            .Select((hotel, i) => hotel with { PricePerNight = hotel.PricePerNight + (int)((seed + i * 11) % 25) })
            .ToList();
    }

    public static List<RentalCar> SearchRentalCars(string city)
    {
        var seed = Seed(city.ToLowerInvariant());

        return CarCategories
            .Select((category, i) =>
            {
                var model = category.Models[(seed + i) % category.Models.Length];
                var price = category.BasePrice + (int)((seed + i * 7) % 20);
                return new RentalCar(category.Category, model.Name, price, $"/images/cars/{model.Image}");
            })
            .ToList();
    }

    public static WeatherForecast Forecast(string city, string date)
    {
        var day = date[..10];
        var seed = Seed($"{city.ToLowerInvariant()}|{day}");

        return new WeatherForecast(city, day, Conditions[seed % Conditions.Length], (int)(seed % 25));
    }

    private static T[] Rotate<T>(T[] items, int start) => [.. items[start..], .. items[..start]];

    // A simple string hash, the same as in the original TypeScript version.
    private static long Seed(string value)
    {
        var hash = 0;
        foreach (var c in value)
        {
            hash = unchecked(hash * 31 + c);
        }

        return Math.Abs((long)hash);
    }
}
