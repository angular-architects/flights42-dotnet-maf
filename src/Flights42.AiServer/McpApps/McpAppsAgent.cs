using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AGUI.Abstractions;
using AGUI.Server;
using Flights42.AiServer.AgUi;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Flights42.AiServer.McpApps;

// Agent middleware that connects an MCP server with AG-UI (MCP Apps): tools of
// the server can come with a user interface, which the client shows in an iframe.
//
// Agent run: the agent gets the tools of the MCP server. When it calls one with
// a user interface, the client receives an "mcp-apps" activity and the run ends.
//
// Proxied request: the client cannot reach the MCP server itself. To load the
// HTML page or when the page calls a tool, it starts a run that only carries an
// MCP request. We forward it without involving the agent.
public class McpAppsAgent(AIAgent innerAgent, McpServer server, LiveEvents events, ILogger<McpAppsAgent> logger)
    : DelegatingAIAgent(innerAgent)
{
    // What an iframe may ask the MCP server for.
    private static readonly string[] AllowedMethods = ["tools/call", "resources/read"];

    protected override Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        CancellationToken cancellationToken = default) =>
        RunCoreStreamingAsync(messages, session, options, cancellationToken).ToAgentResponseAsync(cancellationToken);

    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages,
        AgentSession? session = null,
        AgentRunOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (TryGetProxiedRequest(options, out var input, out var request))
        {
            // The client reads the answer from the result of the run.
            var result = await ForwardAsync(request, cancellationToken);
            yield return Update(new RunStartedEvent { ThreadId = input.ThreadId, RunId = input.RunId });
            yield return Update(new RunFinishedEvent { ThreadId = input.ThreadId, RunId = input.RunId, Result = result });
            yield break;
        }

        await using var client = await TryConnectAsync(cancellationToken);
        if (client is not null)
        {
            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
            options = WithTools(options, tools.Select(ShowUserInterface));
        }

        await foreach (var update in base.RunCoreStreamingAsync(messages, session, options, cancellationToken))
        {
            yield return update;
        }
    }

    // The AG-UI layer passes an event found in RawRepresentation on as it is.
    private static AgentResponseUpdate Update(BaseEvent evt) =>
        new(new ChatResponseUpdate { RawRepresentation = evt });

    // Lets the tool send its user interface to the client in addition to the result for the model.
    private AITool ShowUserInterface(McpClientTool tool)
    {
        if (tool.ProtocolTool.Meta?["ui"]?["resourceUri"]?.GetValue<string>() is not { } resourceUri)
        {
            return tool;
        }

        return tool.WithResultMarshaling((result, _) =>
        {
            var context = FunctionInvokingChatClient.CurrentContext!;
            var resultJson = JsonSerializer.SerializeToElement(result, McpJsonUtilities.DefaultOptions);

            events.Send(new ActivitySnapshotEvent
            {
                MessageId = $"mcp-app-{context.CallContent.CallId}",
                ActivityType = "mcp-apps",
                Content = JsonSerializer.SerializeToElement(new
                {
                    result = resultJson,
                    resourceUri,
                    serverHash = server.Hash,
                    serverId = server.Id,
                    toolInput = context.CallContent.Arguments,
                }),
                Replace = true,
            });

            // The user interface is the answer, so the model is not called again.
            // Only the last of several parallel calls may end the run; otherwise
            // the others would never be executed.
            context.Terminate = context.FunctionCallIndex == context.FunctionCount - 1;

            return ValueTask.FromResult<object?>(resultJson);
        });
    }

    private static ChatClientAgentRunOptions WithTools(AgentRunOptions? options, IEnumerable<AITool> tools)
    {
        var chatOptions = (options as ChatClientAgentRunOptions)?.ChatOptions?.Clone() ?? new ChatOptions();
        chatOptions.Tools = [.. chatOptions.Tools ?? [], .. tools];
        return new ChatClientAgentRunOptions(chatOptions);
    }

    private static bool TryGetProxiedRequest(AgentRunOptions? options, out RunAgentInput input, out JsonElement request)
    {
        request = default;
        input = null!;
        return (options as ChatClientAgentRunOptions)?.ChatOptions?.TryGetRunAgentInput(out input!) is true
            && input.ForwardedProperties is { ValueKind: JsonValueKind.Object } props
            && props.TryGetProperty("__proxiedMCPRequest", out request);
    }

    private async Task<JsonElement> ForwardAsync(JsonElement request, CancellationToken cancellationToken)
    {
        var method = request.GetProperty("method").GetString()!;
        if (!AllowedMethods.Contains(method))
        {
            return Error($"MCP method not allowed: {method}");
        }

        try
        {
            await using var client = await ConnectAsync(cancellationToken);
            var response = await client.SendRequestAsync(
                new JsonRpcRequest
                {
                    Method = method,
                    Params = request.TryGetProperty("params", out var parameters) ? JsonNode.Parse(parameters.GetRawText()) : null,
                },
                cancellationToken);

            return JsonSerializer.SerializeToElement(response.Result);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "MCP request {Method} failed", method);
            return Error("MCP request failed");
        }
    }

    private static JsonElement Error(string error) => JsonSerializer.SerializeToElement(new { error });

    // Without the MCP server, the agent still works but cannot search for hotels.
    private async Task<McpClient?> TryConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await ConnectAsync(cancellationToken);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Cannot reach the MCP server {Url}", server.Url);
            return null;
        }
    }

    private Task<McpClient> ConnectAsync(CancellationToken cancellationToken) =>
        McpClient.CreateAsync(
            new HttpClientTransport(new HttpClientTransportOptions { Endpoint = new Uri(server.Url) }),
            cancellationToken: cancellationToken);
}

public record McpServer(string Id, string Url)
{
    // The client expects this hash; it is calculated like in AG-UI's MCP Apps middleware for Node.js.
    public string Hash => Convert.ToHexStringLower(
        MD5.HashData(Encoding.UTF8.GetBytes($$"""{"type":"http","url":"{{Url}}"}""")));
}

public static class McpAppsExtensions
{
    public static AIAgentBuilder UseMcpApps(this AIAgentBuilder builder, McpServer server) =>
        builder.Use((agent, sp) => new McpAppsAgent(
            agent,
            server,
            sp.GetRequiredService<LiveEvents>(),
            sp.GetRequiredService<ILogger<McpAppsAgent>>()));
}
