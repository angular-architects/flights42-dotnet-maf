# Flights42 AI Server for .NET

A port of the Flights42 AI server (Mastra, Node.js) to ASP.NET Core and the
[Microsoft Agent Framework](https://github.com/microsoft/agent-framework) (MAF).
The Angular client of Flights42 runs against it unchanged: same port, same
routes, same AG-UI events.

This is a teaching project. The code favours readability over edge cases.

## Prerequisites

- .NET 11 SDK (see `global.json`)
- An OpenAI API key, stored once via User Secrets:

```bash
dotnet user-secrets set "OPENAI_API_KEY" "sk-..." --project src/Flights42.AiServer
```

Alternatively, set the environment variable `OPENAI_API_KEY`.

## Starting

```bash
dotnet watch --project src/Flights42.AiServer
```

The server listens on <http://localhost:3001> and can be used with the frontend
as a replacement for the Mastra server.

## MCP Apps

By default, the `ticketingAgent` gets hotels from the `hotelAgent`. With the
feature flag `McpApps:Enabled`, it uses the hotels MCP server of the Mastra
version instead, which brings its own user interface (MCP App):

1. In the Flights42 repository (Angular and Mastra), set `USE_MCP` to `true` in
   `feature-flags/feature-flags.ts`.
2. There, start the MCP server with `npm run mcp-server`.
3. In this repository, set `McpApps:Enabled` to `true` in
   `src/Flights42.AiServer/appsettings.json`.
4. Start this server as described above.
5. In the Flights42 repository, start the Angular client with `npm run frontend`.

## Evals

The evals call the real model and use the same API key:

```bash
dotnet test
```

## Differences to the Mastra version

- For simplicity, the dashboard does not cache specs.
- The model writes A2UI 1.0 as JSON instead of A2UI Express, as there was no
  official A2UI Express support for .NET at the time of writing.
