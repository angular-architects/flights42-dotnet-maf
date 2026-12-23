namespace Flights42.AiServer.A2ui;

// Helpers for building A2UI 1.0 components in code (see DashboardCompiler).
// Components are flat and reference their children by id. Properties that
// are null are left out when serialized (see A2uiTools.ToActivity).
public static class Ui
{
    public static object Card(string id, string child) =>
        new { id, component = "Card", child };

    public static object Column(string id, IEnumerable<string> children, int? weight = null) =>
        new { id, component = "Column", children, weight };

    public static object Row(string id, string align, IEnumerable<string> children) =>
        new { id, component = "Row", align, children };

    public static object Text(string id, object text, string? variant = null, int? weight = null) =>
        new { id, component = "Text", text, variant, weight };

    public static object Image(string id, object url, int? weight = null) =>
        new { id, component = "Image", url, weight };

    public static object TextField(string id, string label, object value) =>
        new { id, component = "TextField", label, value };

    public static object Button(string id, string child, object action) =>
        new { id, component = "Button", child, action };

    public static object TicketWidget(string id, object ticket) =>
        new { id, component = "TicketWidget", ticket };

    // A value the client reads from the data model, e.g. Bind("/t0/flights/0/date").
    public static object Bind(string path) =>
        new Dictionary<string, object> { ["@path"] = path };

    // A button action that calls a function of the client's catalog.
    public static object CallFunction(string name, object args) =>
        new { functionCall = new Dictionary<string, object> { ["@call"] = name, ["args"] = args } };

    // A button action that sends an event (and a user message) to the agent.
    public static object SendEvent(string name, string userMessage, object context) =>
        new { @event = new { name, userMessage, context } };
}
