namespace Flights42.AiServer.Prompts;

// The system prompts live in Markdown files next to this class.
public static class Prompt
{
    public static string Load(params string[] names) => string.Join(
        Environment.NewLine + Environment.NewLine,
        names.Select(name => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Prompts", $"{name}.md"))));
}
