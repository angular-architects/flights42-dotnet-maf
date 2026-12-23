# 001 — Port the Flights42 AI server from Mastra (Node.js) to .NET

Created 2026-12-21. Source: `../../flights42` (branch `AGU-hitl-solution`,
which is `AGU-solution` minus the unused MCP flag).

## Goal

Re-implement the server side of Flights42 (`ai-server/`, Mastra + AG-UI) as an
ASP.NET Core application on the current .NET version, using the Microsoft
Agent Framework (MAF). The existing Angular client of Flights42 must run
against the new server **without changes**: same port (3001), same routes, same
AG-UI event shapes.

This is a teaching project: readability beats edge cases. Prefer idiomatic
.NET / MAF building blocks over hand-written infrastructure and keep every
file small enough to explain on a slide.

## Stack

- .NET 11 SDK (11.0.101), ASP.NET Core minimal APIs, `net11.0`
- Microsoft Agent Framework 1.29 (`Microsoft.Agents.AI`, `.OpenAI`,
  `.Workflows`, `.Hosting.AGUI.AspNetCore`)
- Official AG-UI C# SDK (`AGUI.Server` / `AGUI.Abstractions` 1.0.1) — used
  through MAF's `MapAGUIServer`
- OpenAI Responses API via `Microsoft.Extensions.AI.OpenAI`, `store=false`
  (key from `OPENAI_API_KEY`). The models reject function tools with
  reasoning on Chat Completions; Mastra (AI SDK) used Responses as well
- Jint as JavaScript sandbox (replaces QuickJS)
- xUnit + `WebApplicationFactory` for the evals; a small LLM judge mirrors
  Mastra's `answerScorer` (it grades tool calls too, not only text)
- Entity Framework: **not needed** — Mastra's LibSQL store only held chat
  memory; MAF's in-memory session store covers that for a teaching setup

## Scope (what the client uses)

| Mastra                      | .NET                                                   |
| --------------------------- | ------------------------------------------------------ |
| `POST /ag-ui/:agentId`      | `MapAGUIServer("/ag-ui/{agentId}", selector)`          |
| `POST /ag-ui/dashboardAgent`| same endpoint; `renderDashboard` result → A2UI events  |
| `GET/POST/DELETE /bookings` | minimal API endpoints                                   |
| `GET /charts/:id`           | minimal API endpoint + in-memory chart store           |
| `GET /images/:cat/:file`    | static files (`wwwroot/images`)                        |

Agents: `ticketingAgent` (+ `hotelAgent` as sub-agent), `planningAgent`,
`packageAgent`, `hotelAgent`, `travelPlannerAgent`, `travelRefinementAgent`,
`reportingAgent`, `checkinAgent`, `dashboardAgent`; workflow
`packageTourWorkflow` with the `planFinalizerAgent`.

## Protocol details the client depends on

- **Server memory** for `ticketingAgent`, `planningAgent`,
  `travelRefinementAgent`: the client only sends new messages → in-memory
  `AgentSessionStore` keyed by AG-UI thread id.
- **HITL** (`bookFlightTool`, `cancelFlightTool`): the tool suspends; the run
  ends with `RUN_FINISHED { outcome: interrupt }`. The client reads
  `interrupt.message` and the button options from
  `interrupt.metadata.mastra.suspendPayload.options` and resumes with
  `RunAgentInput.resume[].payload` (`{ selection }` resp. `{ approved }`).
- **A2UI**: tool results carrying `a2ui_operations` become
  `ACTIVITY_SNAPSHOT { activityType: "a2ui-surface" }`. A2UI user actions
  (`forwardedProps.a2uiAction`) become an extra user message.
- **Travel plan** (`travelRefinementAgent`): shared AG-UI state; the client
  sends the plan as `state`, plan tools answer with `STATE_SNAPSHOT`.
- **Workflow progress** (`travelPlannerAgent`): `ACTIVITY_SNAPSHOT` with
  `activityType: "mastra-background-task"` and Mastra-shaped chunks
  (`workflow-step-start`, `workflow-step-result`, `data-service-call`).
- **Dashboard**: `renderDashboard` spec is compiled deterministically into one
  A2UI surface plus synthetic tool-call events per data step. The tool sends
  both via `LiveEvents` and then ends the run (`Terminate`, like `maxSteps: 1`).

## Deliberate differences

- Dashboard spec caching is dropped (as requested).
- `render_a2ui` takes A2UI JSON (`components`, `dataModel`) instead of the
  A2UI Express DSL — porting the Express parser would be a project of its own.
- The package-tour workflow runs inline (awaited) instead of as a Mastra
  background task; progress is still streamed live.
- HITL suspension is an agent middleware (`ToolSuspensionAgent`): AG-UI
  interrupt contents cannot be stored in a MAF session, so the tool's
  placeholder result stays in the history and is replaced on resume.
- Tools stream AG-UI events through a scoped `LiveEvents` channel instead of
  Mastra's tool writer.
- The dashboard is served by the generic AG-UI endpoint (no special route that
  intercepts tool-call args). Its `createSurface` carries components and data
  model in one A2UI 1.0 operation; booked flights are sorted by date, so
  "next destination" really is the next one.
- Not ported because nothing in this branch uses them: guardrail processors,
  the stand-alone chart/aggregation/hotel/car/weather *tools* (their helper
  logic is ported for the dashboard compiler), the MCP server, the flight
  lookup cache.

## Steps

- [x] Install .NET 11 SDK, create solution, `git init`, `.gitignore`
- [x] Project skeleton: config, OpenAI chat clients, CORS, port 3001
- [x] Data: flight API client, booking store, bookings endpoints
- [x] Tools: flights, booked flights, hotels, book/cancel (with suspension)
- [x] AG-UI hosting: endpoint, session stores, stream mappings
- [x] HITL suspension/resume (interrupts)
- [x] A2UI: catalog prompt, `render_a2ui`, activity mapping, user actions
- [x] Agents: ticketing, hotel, planning, checkin, reporting (Jint)
- [x] Travel planner: MAF workflow, progress activity, refinement + state
- [x] Dashboard: spec, compiler, charts, images
- [x] Evals as xUnit tests
- [x] Smoke-test every agent at the protocol level (AG-UI requests shaped
      like the client's, incl. resume, server memory, images, A2UI actions)
- [ ] Click through every feature in the Angular client
- [x] README
