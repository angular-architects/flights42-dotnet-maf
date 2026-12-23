using System.ComponentModel;
using System.Text.Json;
using Flights42.AiServer.Flights;
using Jint;
using Jint.Native;
using JsJson = Jint.Native.Json;

namespace Flights42.AiServer.Reporting;

public record ChartItem(string Name, double Value);

public record ChartData(List<ChartItem> Data, string Code, string Title);

// Lets the model aggregate flight data with a JavaScript snippet. The snippet
// runs in Jint, a JavaScript interpreter written in .NET. It can only use the
// two host functions we expose and is limited in time and memory.
public class JavaScriptTools(FlightApi flightApi)
{
    [Description("""
        Runs a snippet of JavaScript inside a Jint sandbox to aggregate flight data into
        chart-ready { name, value } pairs.

        The snippet is executed AS AN ES MODULE, so top-level await is supported. There is NO
        wrapping function: write straight-line statements; do NOT use return.

        TWO host functions are exposed:

          await loadFlights(from: string, to: string): Promise<Flight[]>
          submitResult(items: { name: string, value: number }[]): void

        where from/to are city names with the first letter uppercase (e.g. "Graz", "Hamburg")
        and each Flight has the shape { id: number, from: string, to: string, date: string,
        delay: number } (date is ISO, delay is minutes).

        Workflow inside the snippet:
          1. Call await loadFlights(from, to) once for every connection the request needs.
          2. Aggregate the loaded arrays into the chart-ready { name, value }[] shape.
          3. Call submitResult(items) EXACTLY ONCE with that array.

        The sandbox has NO other host APIs: no fetch, no import, no require, no console.
        It is stopped after 30 s and limited to 64 MB memory.

        The tool returns { data, code, title }; forward data and title to the client renderChart tool.
        """)]
    public ChartData ExecuteJavaScript(
        [Description("Module body. Use await loadFlights(from, to), aggregate into { name, value }[], then call submitResult(items) exactly once.")]
        string code,
        [Description("Human-readable chart title.")] string title)
    {
        List<ChartItem> result = [];

        using var engine = new Engine(options =>
        {
            options.LimitMemory(64 * 1024 * 1024);
            options.TimeoutInterval(TimeSpan.FromSeconds(30));
            options.LimitRecursion(1000);
            options.ExperimentalFeatures = ExperimentalFeature.TaskInterop; // async host functions
        });

        engine.SetValue("loadFlights", async (string from, string to) =>
        {
            var flights = await flightApi.SearchAsync(from, to);
            return ToJs(engine, flights);
        });

        engine.SetValue("submitResult", (JsValue items) =>
        {
            result = FromJs<List<ChartItem>>(engine, items);
        });

        engine.Modules.Add("snippet", code);
        engine.Modules.Import("snippet");

        return new ChartData(result, code, title);
    }

    // Exchange data with the sandbox as plain JSON, so the snippet sees
    // ordinary JavaScript objects (camelCase, no .NET types).
    private static JsValue ToJs<T>(Engine engine, T value) =>
        new JsJson.JsonParser(engine).Parse(JsonSerializer.Serialize(value, JsonSerializerOptions.Web));

    private static T FromJs<T>(Engine engine, JsValue value) =>
        JsonSerializer.Deserialize<T>(new JsJson.JsonSerializer(engine).Serialize(value).ToString(), JsonSerializerOptions.Web)!;
}
