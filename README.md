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
dotnet run --project src/Flights42.AiServer
```

The server listens on <http://localhost:3001> and can be used with the frontend
as a replacement for the Mastra server.

## Evals

The evals call the real model and use the same API key:

```bash
dotnet test
```

## Differences to the Mastra version

- For simplicity, the dashboard does not cache specs.
