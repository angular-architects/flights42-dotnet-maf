using AGUI.Abstractions;
using Flights42.AiServer;
using Flights42.AiServer.Agents;
using Flights42.AiServer.AgUi;
using Flights42.AiServer.Bookings;
using Flights42.AiServer.Dashboard;
using Flights42.AiServer.Flights;
using Flights42.AiServer.Reporting;
using Flights42.AiServer.TravelPlanner;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors();
builder.Services.AddAGUIServer();

// Needed to stream AG-UI interrupts (see AgUi/ToolSuspension.cs).
builder.Services.ConfigureHttpJsonOptions(json =>
    AGUIJsonUtilities.RegisterInterruptContentTypes(json.SerializerOptions));

builder.Services.AddHttpClient<FlightApi>(http => http.BaseAddress = new Uri(builder.Configuration["FlightApiUrl"]!));
builder.Services.AddSingleton<BookingStore>();

// Tools are scoped: they get a new instance per request (see the agents).
builder.Services.AddScoped<ToolSuspension>();
builder.Services.AddScoped<BookingTools>();
builder.Services.AddScoped<JavaScriptTools>();
builder.Services.AddScoped<FlightTools>();
builder.Services.AddScoped<TravelPlanTools>();
builder.Services.AddScoped<PackageTourTools>();
builder.Services.AddScoped<PackageTourWorkflow>();
builder.Services.AddScoped<LiveEvents>();
builder.Services.AddSingleton<ChartStore>();
builder.Services.AddScoped<DashboardCompiler>();
builder.Services.AddScoped<DashboardTools>();

builder.AddOpenAIChatClients();
builder.AddHotelAgent();
builder.AddTicketingAgent();
builder.AddPlanningAgent();
builder.AddCheckinAgent();
builder.AddReportingAgent();
builder.AddPlanFinalizerAgent();
builder.AddTravelPlannerAgent();
builder.AddPackageAgent();
builder.AddTravelRefinementAgent();
builder.AddDashboardAgent();

var app = builder.Build();

app.UseCors(cors => cors.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());

app.MapInfo();
app.MapAgents();
app.MapBookings();
app.MapCharts();
// The hotel and car images of the dashboard (wwwroot/images).
app.MapStaticAssets();

app.Run();
