using System.ComponentModel;
using System.Text.Json;
using Flights42.AiServer.A2ui;
using Flights42.AiServer.AgUi;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.Dashboard;

public class DashboardTools(DashboardCompiler compiler, LiveEvents liveEvents)
{
    // The model may write the "type" of a tile after its other properties.
    public static readonly JsonSerializerOptions JsonOptions = new(AIJsonUtilities.DefaultOptions)
    {
        AllowOutOfOrderMetadataProperties = true,
    };

    [Description("""
        Render the Flight42 dashboard from a compact spec.
        The server compiles the tiles into the final user interface; you never produce A2UI directly.
        Tiles render in the order you list them. Use proper city names (e.g. "Graz", "Hamburg"), never airport codes.
        """)]
    public async Task<object> RenderDashboard(
        [Description("The tiles of the dashboard.")] DashboardTile[] tiles,
        CancellationToken cancellationToken)
    {
        var dashboard = await compiler.CompileAsync(tiles, cancellationToken);

        // Lets the user see which data the dashboard is based on.
        foreach (var step in dashboard.DataSteps)
        {
            liveEvents.SendToolCall(step.Name, step.Args, step.Result);
        }

        liveEvents.Send(A2uiTools.ToActivity(dashboard.SurfaceId, new[] { dashboard.Surface }));

        // The dashboard is the answer: there is nothing left for the model to say.
        FunctionInvokingChatClient.CurrentContext!.Terminate = true;

        return new { ok = true };
    }
}
