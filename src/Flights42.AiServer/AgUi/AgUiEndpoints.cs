using AGUI.Server;
using Flights42.AiServer.A2ui;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;

namespace Flights42.AiServer.AgUi;

public static class AgUiEndpoints
{
    // POST /ag-ui/{agentId}: runs the agent registered under that name and
    // streams the result as AG-UI events (server-sent events).
    public static void MapAgents(this IEndpointRouteBuilder app)
    {
        // Turns some tool results into additional AG-UI events.
        var streamOptions = new AGUIStreamOptions()
            .MapResult(A2uiTools.RenderToolName, A2uiTools.ToActivity);

        app.MapAGUIServer("/ag-ui/{agentId}", http =>
                http.RequestServices.GetKeyedService<AIAgent>((string)http.GetRouteValue("agentId")!))
            .WithMetadata(streamOptions);
    }
}
