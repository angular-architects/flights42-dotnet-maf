namespace Flights42.AiServer.Flights;

// The demo flight API stores city names inconsistently (e.g. "Rome" but
// "Wien") and only finds exact spellings. The hotel data echoes whatever name
// it gets. To keep flights and hotels of the same city consistent, known
// spellings are treated as one city with one canonical name: the one the
// flight API uses.
public static class CityAliases
{
    private static readonly string[][] Groups =
    [
        ["Wien", "Vienna"],
        ["Rome", "Rom"],
        ["Munich", "München", "Muenchen"],
        ["Prague", "Prag"],
        ["Cologne", "Köln", "Koeln"],
        ["Florence", "Florenz"],
        ["Venice", "Venedig"],
        ["Milan", "Mailand"],
        ["Naples", "Neapel"],
        ["Geneva", "Genf"],
        ["Lisbon", "Lissabon"],
        ["Warsaw", "Warschau"],
        ["Copenhagen", "Kopenhagen"],
        ["Athens", "Athen"],
        ["Brussels", "Brüssel", "Bruessel"],
    ];

    public static string Canonical(string city)
    {
        var name = city.Trim();
        return FindGroup(name)?[0] ?? name;
    }

    // The caller's spelling first, then the canonical one, then the rest.
    public static IEnumerable<string> Candidates(string city)
    {
        var name = city.Trim();
        var group = FindGroup(name) ?? [];
        return new[] { name }.Concat(group).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static string[]? FindGroup(string city) =>
        Groups.FirstOrDefault(group =>
            group.Contains(city, StringComparer.OrdinalIgnoreCase));
}
