using System.Collections.Concurrent;
using System.Security;
using System.Text;
using static System.FormattableString;

namespace Flights42.AiServer.Dashboard;

public record ChartSeries(string Label, List<int> Data);

// Type is "bar" or "pie". A pie chart only uses the first series.
public record Chart(string Type, string Title, List<string> Labels, List<ChartSeries> Series);

// Keeps the rendered charts in memory, so that the dashboard only needs to
// put a short URL into the A2UI data model.
public class ChartStore(IConfiguration config)
{
    private readonly ConcurrentDictionary<string, string> svgs = new();

    // Returns the URL the client loads the chart from.
    public string Add(Chart chart)
    {
        var id = Guid.NewGuid().ToString("N");
        svgs[id] = ChartSvg.Render(chart);
        return $"{config["PublicUrl"]}/charts/{id}.svg";
    }

    public string? Find(string id) => svgs.GetValueOrDefault(id);
}

public static class ChartEndpoints
{
    public static void MapCharts(this IEndpointRouteBuilder app) =>
        app.MapGet("/charts/{id}.svg", (string id, ChartStore charts) =>
            charts.Find(id) is { } svg
                ? Results.Content(svg, "image/svg+xml")
                : Results.NotFound());
}

// Renders small bar and pie charts as SVG.
public static class ChartSvg
{
    private static readonly string[] Palette = ["#3b82f6", "#f97316", "#10b981", "#a855f7", "#f59e0b", "#ef4444", "#0ea5e9", "#22c55e"];

    public static string Render(Chart chart) => chart.Type == "bar" ? Bar(chart) : Pie(chart);

    private static string Bar(Chart chart)
    {
        const int width = 640, height = 360, top = 48, left = 48, right = 16;
        var bottom = chart.Series.Count > 1 ? 64 : 44;
        double innerWidth = width - left - right, innerHeight = height - top - bottom;
        double max = Math.Max(1, chart.Series.SelectMany(s => s.Data).DefaultIfEmpty(0).Max());
        var groupWidth = innerWidth / Math.Max(1, chart.Labels.Count);
        var barWidth = groupWidth * 0.7 / Math.Max(1, chart.Series.Count);
        var groupPadding = (groupWidth - barWidth * chart.Series.Count) / 2;
        var baseline = top + innerHeight;

        var svg = new StringBuilder(Title(width, chart.Title));

        foreach (var tick in Ticks(max, 4))
        {
            var y = baseline - tick / max * innerHeight;
            svg.Append(Invariant($"""<line x1="{left}" y1="{y}" x2="{left + innerWidth}" y2="{y}" stroke="#e2e8f0" stroke-width="1" />"""));
            svg.Append(Label(left - 6, y + 4, Invariant($"{tick}"), "#64748b", anchor: "end"));
        }

        for (var group = 0; group < chart.Labels.Count; group++)
        {
            for (var s = 0; s < chart.Series.Count; s++)
            {
                var barHeight = chart.Series[s].Data[group] / max * innerHeight;
                var x = left + group * groupWidth + groupPadding + s * barWidth;
                svg.Append(Invariant($"""<rect x="{x}" y="{baseline - barHeight}" width="{Math.Max(0, barWidth - 2)}" height="{barHeight}" fill="{Palette[s % Palette.Length]}" rx="2" />"""));
            }
        }

        svg.Append(Invariant($"""<line x1="{left}" y1="{baseline}" x2="{left + innerWidth}" y2="{baseline}" stroke="#cbd5e1" stroke-width="1" />"""));

        for (var group = 0; group < chart.Labels.Count; group++)
        {
            svg.Append(Label(left + group * groupWidth + groupWidth / 2, baseline + 18, chart.Labels[group], anchor: "middle"));
        }

        // A legend is only needed for more than one series.
        for (var s = 0; chart.Series.Count > 1 && s < chart.Series.Count; s++)
        {
            svg.Append(LegendEntry(left + s * 120, height - 16, Palette[s % Palette.Length], chart.Series[s].Label));
        }

        return Svg(width, height, svg);
    }

    private static string Pie(Chart chart)
    {
        const int width = 480, height = 270, cx = 320, cy = 152, r = 105;
        var data = chart.Series[0].Data;
        double total = Math.Max(1, data.Sum());

        var svg = new StringBuilder(Title(width, chart.Title));

        var angle = -Math.PI / 2;
        for (var i = 0; i < data.Count; i++)
        {
            var sweep = data[i] / total * Math.PI * 2;
            var start = angle;
            angle += sweep;
            var color = Palette[i % Palette.Length];

            if (sweep == 0)
            {
                continue;
            }

            if (sweep >= Math.PI * 2 - 1e-6)
            {
                svg.Append(Invariant($"""<circle cx="{cx}" cy="{cy}" r="{r}" fill="{color}" />"""));
                continue;
            }

            var largeArc = sweep > Math.PI ? 1 : 0;
            svg.Append(Invariant(
                $"""<path d="M {cx} {cy} L {cx + r * Math.Cos(start):F2} {cy + r * Math.Sin(start):F2} A {r} {r} 0 {largeArc} 1 {cx + r * Math.Cos(angle):F2} {cy + r * Math.Sin(angle):F2} Z" fill="{color}" />"""));
        }

        for (var i = 0; i < chart.Labels.Count; i++)
        {
            var percent = Math.Round(data[i] / total * 100, MidpointRounding.AwayFromZero);
            svg.Append(LegendEntry(24, 56 + i * 20, Palette[i % Palette.Length], Invariant($"{chart.Labels[i]} — {data[i]} ({percent}%)")));
        }

        return Svg(width, height, svg);
    }

    private static string Svg(int width, int height, StringBuilder content) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {width} {height}" preserveAspectRatio="xMidYMid meet">
          <rect width="{width}" height="{height}" fill="#ffffff" />
          {content}
        </svg>
        """;

    private static string Title(int width, string title) =>
        Invariant($"""<text x="{width / 2.0}" y="24" text-anchor="middle" font-family="system-ui, sans-serif" font-size="16" font-weight="600" fill="#0f172a">{Escape(title)}</text>""");

    private static string Label(double x, double y, string text, string color = "#475569", string anchor = "start") =>
        Invariant($"""<text x="{x}" y="{y}" text-anchor="{anchor}" font-family="system-ui, sans-serif" font-size="11" fill="{color}">{Escape(text)}</text>""");

    private static string LegendEntry(double x, double y, string color, string text) =>
        Invariant($"""<rect x="{x}" y="{y - 9}" width="10" height="10" fill="{color}" rx="2" />""") + Label(x + 14, y, text);

    // 0, step, 2 * step, ... up to max, with a "nice" step like 1, 2, 5 or 10.
    private static IEnumerable<double> Ticks(double max, int count)
    {
        var rough = max / count;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        var factor = (rough / magnitude) switch
        {
            < 1.5 => 1,
            < 3 => 2,
            < 7 => 5,
            _ => 10,
        };
        var step = factor * magnitude;

        for (var value = 0.0; value <= max + step / 2; value += step)
        {
            yield return Math.Round(value, 2);
        }
    }

    private static string Escape(string text) => SecurityElement.Escape(text);
}
