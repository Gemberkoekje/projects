using GemberFit.Api.Auth;
using GemberFit.Api.Contracts;
using GemberFit.Api.Endpoints;
using GemberFit.Api.Model;
using GemberFit.Api.Weather;
using GemberFit.infrastructure.Adapters;
using GemberFit.infrastructure.MartenDb;
using GemberFit.infrastructure.OpenMeteo;
using Marten;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Postgres");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("Connection string 'Postgres' is not set.");
}

// The phone's bearer token (PLAN.md D9): no start without one.
builder.Services.AddSingleton(DeviceToken.FromConfiguration(builder.Configuration));

// Marten as a document store only (PLAN.md D2); the same set-up as the Postgres specs.
builder.Services.AddMarten(options => MartenSetup.Configure(options, connectionString));

builder.Services.ConfigureHttpJsonOptions(options => ApiJson.Configure(options.SerializerOptions));

// The model's constants under Model: (PLAN.md D31); an unknown time zone stops the start.
var modelSettings = ModelConfiguration.Settings(builder.Configuration);
builder.Services.AddSingleton(modelSettings);
builder.Services.AddSingleton(ModelConfiguration.Schedule(builder.Configuration));

// The planner's constants under Plan: (PLAN.md D34–D41) and the exercise library (D39), read once.
builder.Services.AddSingleton(PlanConfiguration.Settings(builder.Configuration));
builder.Services.AddSingleton(ExerciseLibrary.Default);

// Persistence: scoped over the singleton IDocumentStore, as in Kluskat.
builder.Services.AddScoped<MartenHealthDataStore>();
builder.Services.AddScoped<IHealthDataStore>(sp => sp.GetRequiredService<MartenHealthDataStore>());
builder.Services.AddScoped<MartenDailyMetricsStore>();
builder.Services.AddScoped<IDailyMetricsStore>(sp => sp.GetRequiredService<MartenDailyMetricsStore>());
builder.Services.AddScoped<MartenProfileStore>();
builder.Services.AddScoped<IProfileStore>(sp => sp.GetRequiredService<MartenProfileStore>());
builder.Services.AddScoped<MartenPlanStore>();
builder.Services.AddScoped<IPlanStore>(sp => sp.GetRequiredService<MartenPlanStore>());
builder.Services.AddScoped<MartenEventStore>();
builder.Services.AddScoped<IEventStore>(sp => sp.GetRequiredService<MartenEventStore>());
builder.Services.AddScoped<MartenForecastStore>();
builder.Services.AddScoped<IForecastStore>(sp => sp.GetRequiredService<MartenForecastStore>());

// The model runs on its own after new data and after midnight (PLAN.md D31).
builder.Services.AddSingleton<ModelTrigger>();
builder.Services.AddSingleton<IModelTrigger>(sp => sp.GetRequiredService<ModelTrigger>());
builder.Services.AddHostedService<ModelRunner>();

// Handlers.
builder.Services.AddScoped<IngestBatchHandler>();
builder.Services.AddScoped<GetSyncStatusHandler>();
builder.Services.AddScoped<SaveProfileHandler>();
builder.Services.AddScoped<RecomputeMetricsHandler>();
builder.Services.AddScoped<GetMetricsHandler>();
builder.Services.AddScoped<MakePlanHandler>();
builder.Services.AddScoped<GetPlanHandler>();
builder.Services.AddScoped<SaveEventsHandler>();
builder.Services.AddScoped<GetExercisesHandler>();

// The forecast (PLAN.md D55): fetched every hour, only once the home's coordinates are set.
if (WeatherConfiguration.IsSet(builder.Configuration))
{
    builder.Services.AddSingleton(WeatherConfiguration.Settings(builder.Configuration, modelSettings.TimeZone));
    builder.Services.AddSingleton(WeatherConfiguration.Schedule(builder.Configuration));
    builder.Services.AddHttpClient<OpenMeteoForecastSource>((sp, client) =>
    {
        client.BaseAddress = sp.GetRequiredService<OpenMeteoSettings>().BaseAddress;
        client.Timeout = TimeSpan.FromSeconds(30);
    });
    builder.Services.AddScoped<IForecastSource>(sp => sp.GetRequiredService<OpenMeteoForecastSource>());
    builder.Services.AddScoped<FetchForecastHandler>();
    builder.Services.AddHostedService<ForecastRunner>();
}

var app = builder.Build();

// Anonymous and touches nothing: the cluster's probes call it.
app.MapGet("/healthz", () => "ok");

// Everything else needs the device token.
var api = app.MapGroup("/api").AddEndpointFilter<DeviceTokenFilter>();
api.MapPost(IngestEndpoint.Route, IngestEndpoint.HandleAsync);
api.MapGet(StatusEndpoint.Route, StatusEndpoint.HandleAsync);
api.MapPut(ProfileEndpoint.Route, ProfileEndpoint.HandleAsync);
api.MapGet(MetricsEndpoint.Route, MetricsEndpoint.HandleAsync);
api.MapPost(RecomputeEndpoint.Route, RecomputeEndpoint.HandleAsync);
api.MapGet(PlanEndpoint.Route, PlanEndpoint.HandleAsync);
api.MapPost(EventsEndpoint.Route, EventsEndpoint.HandleAsync);
api.MapGet(ExercisesEndpoint.Route, ExercisesEndpoint.HandleAsync);

await app.RunAsync();
