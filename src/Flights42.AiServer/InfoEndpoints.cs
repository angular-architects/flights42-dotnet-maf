namespace Flights42.AiServer;

// Tells the Angular client which backend it talks to and what it supports.
public static class InfoEndpoints
{
    public static void MapInfo(this IEndpointRouteBuilder app) =>
        app.MapGet("/info", () => new { name = ".NET", dashboardCaching = false });
}
