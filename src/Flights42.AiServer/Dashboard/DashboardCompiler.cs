using Flights42.AiServer.A2ui;
using Flights42.AiServer.Bookings;
using Flights42.AiServer.Flights;

namespace Flights42.AiServer.Dashboard;

// A data source the compiler used, e.g. a flight search. The client shows
// these steps like tool calls (see DashboardTools).
public record DataStep(string Name, Dictionary<string, object?> Args, object Result);

public record CompiledDashboard(string SurfaceId, A2uiOperation Surface, List<DataStep> DataSteps);

// Turns the tiles chosen by the model into one A2UI surface. This is plain
// code: the same tiles always give the same layout, only the data differs.
//
// Every tile is a card. Its components get ids like "t2_card" and bind
// to its part of the data model, e.g. "/t2/flights/0/date".
public class DashboardCompiler(FlightApi flightApi, BookingStore bookings, ChartStore charts, IConfiguration config)
{
    private const int DefaultMaxFlightRows = 30;

    public async Task<CompiledDashboard> CompileAsync(DashboardTile[] tiles, CancellationToken cancellationToken)
    {
        List<DataStep> steps = [];
        var data = await LoadDataAsync(tiles, steps, cancellationToken);

        List<string> rootChildren = [];
        List<object> components = [];
        Dictionary<string, object?> dataModel = [];

        for (var i = 0; i < tiles.Length; i++)
        {
            var t = new TileIds(i);
            var tile = tiles[i] switch
            {
                FlightsTableTile table => FlightsTable(t, table, table.MaxRows, onlyDelayed: false, data),
                DelayedFlightsTableTile table => FlightsTable(t, table, table.MaxRows, onlyDelayed: true, data),
                DelayShareChartTile chart => DelayShareChart(t, chart, data, steps),
                DelaysPerDayChartTile chart => DelaysPerDayChart(t, chart, data, steps),
                BoardingPassesTile passes => BoardingPasses(t, passes, data),
                BookedFlightsListTile list => BookedFlightsList(t, list, data, steps),
                FlightSearchTile search => FlightSearch(t, search),
                RentalCarsTile cars => RentalCars(t, cars, data, steps),
                HotelsTile hotels => Hotels(t, hotels, data, steps),
                WeatherListTile weather => WeatherList(t, weather, data, steps),
                _ => throw new NotSupportedException($"Unknown tile {tiles[i]}"),
            };

            if (tile.RootId is not null)
            {
                rootChildren.Add(tile.RootId);
            }

            components.AddRange(tile.Components);
            dataModel[t.Key] = tile.Data;
        }

        components.Insert(0, Ui.Column("root", rootChildren));
        var surfaceId = $"dash-{Guid.NewGuid()}";
        var surface = new CreateSurface(surfaceId, A2uiTools.CatalogId, components, dataModel);

        return new CompiledDashboard(surfaceId, new A2uiOperation(CreateSurface: surface), steps);
    }

    // Loads the flights all tiles need, each route only once.
    private async Task<DashboardData> LoadDataAsync(DashboardTile[] tiles, List<DataStep> steps, CancellationToken cancellationToken)
    {
        Dictionary<(string From, string To), List<Flight>> flightsByRoute = [];

        foreach (var route in tiles.OfType<RouteTile>().Select(tile => (tile.From, tile.To)).Distinct())
        {
            var flights = await flightApi.SearchAsync(route.From, route.To, cancellationToken: cancellationToken);
            flightsByRoute[route] = flights;
            steps.Add(new("searchFlights", new() { ["from"] = route.From, ["to"] = route.To }, new { count = flights.Count }));
        }

        List<Flight> bookedFlights = [];
        var needsBookedFlights = tiles.Any(tile => tile
            is BoardingPassesTile or BookedFlightsListTile or WeatherListTile
            or RentalCarsTile { City: null } or HotelsTile { City: null });

        if (needsBookedFlights)
        {
            var flights = await flightApi.FindByIdsAsync(bookings.BookedIds, cancellationToken);
            bookedFlights = flights.OrderBy(flight => flight.Date).ToList();
            steps.Add(new("findBookedFlights", [], new { count = bookedFlights.Count }));
        }

        return new DashboardData(bookedFlights, flightsByRoute);
    }

    private static Tile FlightsTable(TileIds t, RouteTile route, int? maxRows, bool onlyDelayed, DashboardData data)
    {
        var title = onlyDelayed ? $"## Delayed flights {route.From} → {route.To}" : $"## Flights {route.From} → {route.To}";
        var flights = data.FlightsFor(route)
            .Where(flight => !onlyDelayed || flight.Delay > 0)
            .Take(maxRows ?? DefaultMaxFlightRows)
            .ToList();

        if (flights.Count == 0)
        {
            return EmptyCard(t, title, onlyDelayed ? "No delayed flights for this route." : "No flights found for this route.");
        }

        string[] headers = ["Flight", "Date", "Time", onlyDelayed ? "Delay (min)" : "Status"];
        string[] columns = ["number", "date", "time", "status"];
        var headerIds = headers.Select((_, c) => t.Id($"hdr_c{c}")).ToList();
        var rowIds = flights.Select((_, row) => t.Id($"r{row}")).ToList();

        var components = CardWithTitle(t, title, [t.Id("hdr"), .. rowIds]);
        components.Add(Ui.Row(t.Id("hdr"), "stretch", headerIds));
        components.AddRange(headers.Select((header, c) => Ui.Text(headerIds[c], $"**{header}**", weight: 1)));

        for (var row = 0; row < flights.Count; row++)
        {
            var cellIds = columns.Select((_, c) => $"{rowIds[row]}_c{c}").ToList();
            components.Add(Ui.Row(rowIds[row], "stretch", cellIds));

            for (var c = 0; c < columns.Length; c++)
            {
                components.Add(Ui.Text(cellIds[c], Ui.Bind(t.Path($"flights/{row}/{columns[c]}")), weight: 1));
            }
        }

        var rows = flights.Select(flight => new
        {
            number = flight.Id.ToString(),
            date = flight.Day,
            time = flight.Date[11..16],
            status = onlyDelayed ? flight.Delay.ToString()
                : flight.Delay > 0 ? $"Delayed by {flight.Delay} min"
                : "On time",
        });

        return new Tile(t.Id("card"), components, new { flights = rows.ToList() });
    }

    private Tile DelayShareChart(TileIds t, DelayShareChartTile tile, DashboardData data, List<DataStep> steps)
    {
        var flights = data.FlightsFor(tile);
        var delayed = flights.Count(flight => flight.Delay > 0);
        var onTime = flights.Count - delayed;
        var chartType = tile.ChartType ?? "pie";

        var url = charts.Add(new Chart(
            chartType,
            $"On-time vs. delayed ({tile.From} → {tile.To})",
            ["On time", "Delayed"],
            [new("Flights", [onTime, delayed])]));

        steps.Add(new(
            "renderFlightChart",
            new() { ["from"] = tile.From, ["to"] = tile.To, ["type"] = "delayShare", ["chartType"] = chartType },
            new { onTime, delayed, total = flights.Count, url }));

        return ChartCard(t, $"Delay share {tile.From} → {tile.To}", url);
    }

    private Tile DelaysPerDayChart(TileIds t, DelaysPerDayChartTile tile, DashboardData data, List<DataStep> steps)
    {
        var days = data.FlightsFor(tile)
            .GroupBy(flight => flight.Day)
            .OrderBy(day => day.Key)
            .ToList();

        var url = charts.Add(new Chart(
            "bar",
            $"Delays per day ({tile.From} → {tile.To})",
            days.Select(day => day.Key).ToList(),
            [
                new("On time", days.Select(day => day.Count(flight => flight.Delay == 0)).ToList()),
                new("Delayed", days.Select(day => day.Count(flight => flight.Delay > 0)).ToList()),
            ]));

        steps.Add(new(
            "renderFlightChart",
            new() { ["from"] = tile.From, ["to"] = tile.To, ["type"] = "delaysPerDay", ["chartType"] = "bar" },
            new { days = days.Count, url }));

        return ChartCard(t, $"Delays per day {tile.From} → {tile.To}", url);
    }

    private static Tile ChartCard(TileIds t, string title, string url)
    {
        var components = CardWithTitle(t, $"## {title}", [t.Id("img")]);
        components.Add(Ui.Image(t.Id("img"), Ui.Bind(t.Path("chart"))));

        return new Tile(t.Id("card"), components, new { chart = url });
    }

    // Boarding passes are shown without a card around them.
    private static Tile BoardingPasses(TileIds t, BoardingPassesTile tile, DashboardData data)
    {
        var flights = data.BookedFlights.Take(tile.Count ?? 2).ToList();
        if (flights.Count == 0)
        {
            return new Tile(null, []);
        }

        var ticketIds = flights.Select((_, i) => t.Id($"t{i}")).ToList();
        List<object> components = [Ui.Column(t.Id("stack"), ticketIds)];
        components.AddRange(ticketIds.Select((id, i) => Ui.TicketWidget(id, Ui.Bind(t.Path($"tickets/{i}")))));

        var tickets = flights.Select(flight => new { flight.Id, flight.From, flight.To, date = flight.Day, flight.Delay });

        return new Tile(t.Id("stack"), components, new { tickets = tickets.ToList() });
    }

    private static Tile BookedFlightsList(TileIds t, BookedFlightsListTile tile, DashboardData data, List<DataStep> steps)
    {
        const string title = "## My booked flights";
        var showCheckIn = tile.ShowCheckInButton ?? true;
        var showWeather = tile.ShowWeather ?? true;
        var flights = data.BookedFlights.Take(tile.MaxRows ?? int.MaxValue).ToList();

        if (flights.Count == 0)
        {
            return EmptyCard(t, title, "You have no booked flights.");
        }

        var rowIds = flights.Select((_, i) => t.Id($"r{i}")).ToList();
        var components = CardWithTitle(t, title, rowIds);
        List<object> rows = [];

        for (var i = 0; i < flights.Count; i++)
        {
            var flight = flights[i];
            var id = rowIds[i];
            string[] lines = showCheckIn ? [$"{id}_title", $"{id}_meta", $"{id}_btn"] : [$"{id}_title", $"{id}_meta"];

            components.Add(Ui.Row(id, "start", [$"{id}_col"]));
            components.Add(Ui.Column($"{id}_col", lines, weight: 3));
            components.Add(Ui.Text($"{id}_title", Ui.Bind(t.Path($"flights/{i}/route"))));
            components.Add(Ui.Text($"{id}_meta", Ui.Bind(t.Path($"flights/{i}/meta")), variant: "body"));

            if (showCheckIn)
            {
                var checkIn = Ui.CallFunction("checkIn", new { flightId = Ui.Bind(t.Path($"flights/{i}/id")) });
                components.Add(Ui.Button($"{id}_btn", $"{id}_btn_label", checkIn));
                components.Add(Ui.Text($"{id}_btn_label", "Check in"));
            }

            var status = flight.Delay > 0 ? $"Delayed by {flight.Delay} min" : "On time";
            var meta = showWeather
                ? $"{flight.Day} · {WeatherText(flight, steps)} · {status}"
                : $"{flight.Day} · {status}";

            rows.Add(new { id = flight.Id, route = $"### {flight.From} → {flight.To}", meta });
        }

        return new Tile(t.Id("card"), components, new { flights = rows });
    }

    private static Tile FlightSearch(TileIds t, FlightSearchTile tile)
    {
        var from = Ui.Bind(t.Path("search/from"));
        var to = Ui.Bind(t.Path("search/to"));

        var components = CardWithTitle(t, "## Find a flight", [t.Id("from"), t.Id("to"), t.Id("btn")]);
        components.Add(Ui.TextField(t.Id("from"), "From", from));
        components.Add(Ui.TextField(t.Id("to"), "To", to));
        components.Add(Ui.Button(t.Id("btn"), t.Id("btn_label"), Ui.SendEvent("dashboardFlightSearch", "Search flights", new { from, to })));
        components.Add(Ui.Text(t.Id("btn_label"), "Search"));

        var search = new { from = tile.DefaultFrom ?? "Graz", to = tile.DefaultTo ?? "Hamburg" };

        return new Tile(t.Id("card"), components, new { search });
    }

    private Tile RentalCars(TileIds t, RentalCarsTile tile, DashboardData data, List<DataStep> steps)
    {
        var city = tile.City ?? data.NextDestination;
        var cars = TravelExtras.SearchRentalCars(city).Take(tile.MaxItems ?? int.MaxValue).ToList();
        steps.Add(new("searchRentalCars", new() { ["city"] = city }, new { count = cars.Count }));

        return ImageList(t, $"Rent a car in {city}", cars.Select(car =>
            new ImageListItem(car.ImagePath, $"{car.Category} — {car.Model}", $"From {car.PricePerDay} EUR / day")));
    }

    private Tile Hotels(TileIds t, HotelsTile tile, DashboardData data, List<DataStep> steps)
    {
        var city = tile.City ?? data.NextDestination;
        var hotels = TravelExtras.SearchHotels(city).Take(tile.MaxItems ?? int.MaxValue).ToList();
        steps.Add(new("searchHotels", new() { ["city"] = city }, new { count = hotels.Count }));

        return ImageList(t, $"Hotels in {city}", hotels.Select(hotel =>
            new ImageListItem(hotel.ImagePath, hotel.Name, $"{hotel.Stars}★ — from {hotel.PricePerNight} EUR / night")));
    }

    private Tile ImageList(TileIds t, string title, IEnumerable<ImageListItem> items)
    {
        var list = items.ToList();
        var rowIds = list.Select((_, i) => t.Id($"r{i}")).ToList();
        var components = CardWithTitle(t, $"## {title}", rowIds);

        for (var i = 0; i < list.Count; i++)
        {
            var id = rowIds[i];
            components.Add(Ui.Row(id, "start", [$"{id}_img", $"{id}_col"]));
            components.Add(Ui.Image($"{id}_img", Ui.Bind(t.Path($"items/{i}/image")), weight: 1));
            components.Add(Ui.Column($"{id}_col", [$"{id}_title", $"{id}_sub"], weight: 3));
            components.Add(Ui.Text($"{id}_title", Ui.Bind(t.Path($"items/{i}/title"))));
            components.Add(Ui.Text($"{id}_sub", Ui.Bind(t.Path($"items/{i}/subtitle")), variant: "body"));
        }

        // The images are served by this server, so the client needs absolute URLs.
        var rows = list.Select(item => new
        {
            image = $"{config["PublicUrl"]}{item.ImagePath}",
            title = $"### {item.Title}",
            subtitle = item.Subtitle,
        });

        return new Tile(t.Id("card"), components, new { items = rows.ToList() });
    }

    private static Tile WeatherList(TileIds t, WeatherListTile tile, DashboardData data, List<DataStep> steps)
    {
        const string title = "## Weather at your destinations";
        var flights = data.BookedFlights.Take(tile.MaxRows ?? int.MaxValue).ToList();

        if (flights.Count == 0)
        {
            return EmptyCard(t, title, "No upcoming destinations.");
        }

        var lineIds = flights.Select((_, i) => t.Id($"w{i}")).ToList();
        var components = CardWithTitle(t, title, lineIds);
        components.AddRange(lineIds.Select((id, i) => Ui.Text(id, Ui.Bind(t.Path($"items/{i}/text")), variant: "body")));

        var items = flights.Select(flight => new { text = $"{flight.To} · {flight.Day} · {WeatherText(flight, steps)}" });

        return new Tile(t.Id("card"), components, new { items = items.ToList() });
    }

    // E.g. "☀️ Sunny — 21 °C"
    private static string WeatherText(Flight flight, List<DataStep> steps)
    {
        var weather = TravelExtras.Forecast(flight.To, flight.Date);
        steps.Add(new(
            "weatherForecast",
            new() { ["city"] = flight.To, ["date"] = flight.Day },
            new { weather.Condition, weather.TemperatureC }));

        return $"{weather.Icon} {weather.Condition} — {weather.TemperatureC} °C";
    }

    private static List<object> CardWithTitle(TileIds t, string title, IEnumerable<string> contentIds) =>
    [
        Ui.Card(t.Id("card"), t.Id("body")),
        Ui.Column(t.Id("body"), [t.Id("title"), .. contentIds]),
        Ui.Text(t.Id("title"), title),
    ];

    private static Tile EmptyCard(TileIds t, string title, string message)
    {
        var components = CardWithTitle(t, title, [t.Id("body_empty")]);
        components.Add(Ui.Text(t.Id("body_empty"), message, variant: "body"));

        return new Tile(t.Id("card"), components);
    }

    // The UI of one tile: its components and its part of the data model.
    // RootId is the component that goes into the dashboard's root column.
    private record Tile(string? RootId, List<object> Components, object? Data = null);

    private record ImageListItem(string ImagePath, string Title, string Subtitle);

    // Component ids and data paths of the tile at the given position.
    private record TileIds(int Index)
    {
        public string Key => $"t{Index}";

        public string Id(string name) => $"t{Index}_{name}";

        public string Path(string path) => $"/t{Index}/{path}";
    }

    private record DashboardData(List<Flight> BookedFlights, Dictionary<(string From, string To), List<Flight>> FlightsByRoute)
    {
        public string NextDestination => BookedFlights.FirstOrDefault()?.To ?? "Hamburg";

        public List<Flight> FlightsFor(RouteTile tile) => FlightsByRoute[(tile.From, tile.To)];
    }
}
