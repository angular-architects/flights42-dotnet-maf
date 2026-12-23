using System.Net;

namespace Flights42.AiServer.Flights;

// Typed HttpClient for the public demo flight API.
public class FlightApi(HttpClient http)
{
    public async Task<List<Flight>> FindAsync(string from, string to, CancellationToken cancellationToken = default)
    {
        var url = $"?from={Uri.EscapeDataString(from)}&to={Uri.EscapeDataString(to)}";
        var flights = await http.GetFromJsonAsync<List<Flight>>(url, cancellationToken) ?? [];

        return flights
            .Select(f => f with { From = CityAliases.Canonical(f.From), To = CityAliases.Canonical(f.To) })
            .ToList();
    }

    public async Task<Flight?> FindByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var response = await http.GetAsync($"{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<Flight>(cancellationToken);
    }

    public async Task<List<Flight>> FindByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
    {
        var flights = await Task.WhenAll(ids.Select(id => FindByIdAsync(id, cancellationToken)));
        return flights.OfType<Flight>().ToList();
    }

    // Tries the known spellings of both cities and optionally filters by day.
    public async Task<List<Flight>> SearchAsync(string from, string to, string? date = null, CancellationToken cancellationToken = default)
    {
        List<Flight> flights = [];

        foreach (var fromCity in CityAliases.Candidates(from))
        {
            foreach (var toCity in CityAliases.Candidates(to))
            {
                flights = await FindAsync(fromCity, toCity, cancellationToken);
                if (flights.Count > 0)
                {
                    return Filter(flights, date);
                }
            }
        }

        return flights;
    }

    private static List<Flight> Filter(List<Flight> flights, string? date) =>
        string.IsNullOrEmpty(date)
            ? flights
            : flights.Where(f => f.Day == date[..10]).ToList();
}
