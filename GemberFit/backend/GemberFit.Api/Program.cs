using GemberFit.Api.Auth;
using GemberFit.Api.Contracts;
using GemberFit.Api.Endpoints;
using GemberFit.infrastructure.Adapters;
using GemberFit.infrastructure.MartenDb;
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

// Persistence: scoped over the singleton IDocumentStore, as in Kluskat.
builder.Services.AddScoped<MartenHealthDataStore>();
builder.Services.AddScoped<IHealthDataStore>(sp => sp.GetRequiredService<MartenHealthDataStore>());

// Handlers.
builder.Services.AddScoped<IngestBatchHandler>();
builder.Services.AddScoped<GetSyncStatusHandler>();

var app = builder.Build();

// Anonymous and touches nothing: the cluster's probes call it.
app.MapGet("/healthz", () => "ok");

// Everything else needs the device token.
var api = app.MapGroup("/api").AddEndpointFilter<DeviceTokenFilter>();
api.MapPost(IngestEndpoint.Route, IngestEndpoint.HandleAsync);
api.MapGet(StatusEndpoint.Route, StatusEndpoint.HandleAsync);

await app.RunAsync();
