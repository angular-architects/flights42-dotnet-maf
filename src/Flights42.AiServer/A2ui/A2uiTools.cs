using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using AGUI.Abstractions;
using Microsoft.Extensions.AI;

namespace Flights42.AiServer.A2ui;

// Generative UI with A2UI 1.0: the model describes a user interface as JSON
// and the client renders it with the components of its catalog.
public static class A2uiTools
{
    public const string RenderToolName = "render_a2ui";
    public const string CatalogId = "https://example.com/catalogs/flights42";

    [Description("Render a custom A2UI surface. Follow the A2UI Protocol Instructions in the system prompt.")]
    public static A2uiResult RenderA2ui(
        [Description("All components of the surface as a flat list. Exactly one component has the id \"root\".")]
        JsonElement[] components,
        [Description("Optional initial data model for bound inputs, e.g. {\"form\": {\"from\": \"\", \"to\": \"\"}}.")]
        JsonElement? dataModel = null)
    {
        var surfaceId = $"main_{Guid.NewGuid()}";
        var createSurface = new CreateSurface(surfaceId, CatalogId, components, dataModel);

        return new A2uiResult(surfaceId, [new A2uiOperation(CreateSurface: createSurface)]);
    }

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    // Shows the A2UI operations of a tool result in the client.
    public static IEnumerable<BaseEvent> ToActivity(FunctionResultContent result)
    {
        if (result.Result is JsonElement json && json.TryGetProperty("a2ui_operations", out var operations))
        {
            yield return ToActivity($"a2ui-surface-{result.CallId}", operations);
        }
    }

    // AG-UI transports A2UI operations as an "a2ui-surface" activity.
    public static ActivitySnapshotEvent ToActivity(string messageId, object operations) => new()
    {
        MessageId = messageId,
        ActivityType = "a2ui-surface",
        Content = JsonSerializer.SerializeToElement(new { a2ui_operations = operations }, Json),
        Replace = true,
    };
}

public record A2uiResult(
    string SurfaceId,
    [property: JsonPropertyName("a2ui_operations")] List<A2uiOperation> Operations);

// One A2UI message. Exactly one of the operations is set.
public record A2uiOperation(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] CreateSurface? CreateSurface = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] UpdateComponents? UpdateComponents = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] UpdateDataModel? UpdateDataModel = null)
{
    public string Version => "1.0";
}

public record CreateSurface(
    string SurfaceId,
    string CatalogId,
    object Components,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? DataModel = null);

public record UpdateComponents(string SurfaceId, object Components);

public record UpdateDataModel(string SurfaceId, string Path, object? Value);
