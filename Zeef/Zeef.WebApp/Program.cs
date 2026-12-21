using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading.RateLimiting;
using Marten;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Zeef.application.Pipeline;
using Zeef.application.Ports;
using Zeef.application.Queries;
using Zeef.infrastructure.Adapters.ClamAv;
using Zeef.infrastructure.Adapters.DataProtection;
using Zeef.infrastructure.Adapters.Library;
using Zeef.infrastructure.Adapters.Prowlarr;
using Zeef.infrastructure.Adapters.QBittorrent;
using Zeef.infrastructure.MartenDb;
using Zeef.WebApp;
using Zeef.WebApp.Worker;

// The content root is the app's own directory, not whatever working directory it was started from,
// so static assets are found next to the assembly.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

// Behind the LAN switchboard (Caddy in lan-proxy), which terminates TLS.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

string Required(string key) => builder.Configuration[key] is { Length: > 0 } value
    ? value
    : throw new InvalidOperationException($"{key} is not set.");

var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Connection string 'Postgres' not found.");

// The one password; checked when the sign-in page posts.
_ = Required("Auth:Password");

var libraryRoot = Required("Library:Root");

// Marten is the event store (the software downloads) and the document store (overviews, searches,
// the rule set and the data-protection keys); see MartenSetup.
builder.Services.AddMarten(options => MartenSetup.Configure(options, connectionString));

// Data protection: the pod has no volume, so the key ring lives in PostgreSQL. Without it every image
// bump would sign you out of a cookie that is meant to last a year.
builder.Services.AddDataProtection().SetApplicationName("zeef");
builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
    new ConfigureOptions<KeyManagementOptions>(options =>
        options.XmlRepository = new MartenXmlRepository(sp.GetRequiredService<IDocumentStore>())));

// One password, then a year on each device, sliding.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Aanmelden";
        options.Cookie.Name = "zeef";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = Aanmelding.Geldigheid;
        options.SlidingExpiration = true;
    });

// Every page is closed unless it says [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// The sign-in page is the one thing to guess at, so it is rate limited per address.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(Aanmelding.RateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "onbekend",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(5) }));
});

builder.Services.AddRazorPages()
    .AddMvcOptions(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

// Prowlarr: the search.
builder.Services.AddSingleton(new ProwlarrSettings { ApiKey = Required("Prowlarr:ApiKey") });
builder.Services.AddHttpClient<ProwlarrIndexerSearch>(client =>
{
    client.BaseAddress = new Uri(Required("Prowlarr:BaseUrl"));

    // A search waits for the slowest indexer.
    client.Timeout = TimeSpan.FromSeconds(90);
});
builder.Services.AddScoped<IIndexerSearch>(sp => sp.GetRequiredService<ProwlarrIndexerSearch>());

// qBittorrent: a cookie login, kept in one container across the factory's handler rotations, and a
// second client that fetches Prowlarr's download links without following a redirect to a magnet.
var qBittorrentCookies = new CookieContainer();
builder.Services.AddSingleton(new QBittorrentSettings
{
    Username = Required("QBittorrent:Username"),
    Password = Required("QBittorrent:Password"),
    CompletePath = $"{libraryRoot.TrimEnd('/')}/@Downloads/complete",
});
builder.Services.AddHttpClient(nameof(QBittorrentTorrentClient), client => client.BaseAddress = new Uri(Required("QBittorrent:BaseUrl")))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseCookies = true, CookieContainer = qBittorrentCookies });
builder.Services.AddHttpClient(QBittorrentTorrentClient.DownloadClientName)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false });
builder.Services.AddScoped(sp =>
{
    var factory = sp.GetRequiredService<IHttpClientFactory>();
    return new QBittorrentTorrentClient(
        factory.CreateClient(nameof(QBittorrentTorrentClient)),
        factory.CreateClient(QBittorrentTorrentClient.DownloadClientName),
        sp.GetRequiredService<QBittorrentSettings>(),
        sp.GetRequiredService<ILogger<QBittorrentTorrentClient>>());
});
builder.Services.AddScoped<ITorrentClient>(sp => sp.GetRequiredService<QBittorrentTorrentClient>());

// ClamAV is a feature gate (DESIGN.md 6.5): without a host, nothing is ever promoted.
var clamAvHost = builder.Configuration["ClamAv:Host"];
if (!string.IsNullOrWhiteSpace(clamAvHost))
{
    builder.Services.AddSingleton(new ClamAvSettings
    {
        Host = clamAvHost,
        Port = builder.Configuration.GetValue("ClamAv:Port", 3310),
        MaxStreamBytes = builder.Configuration.GetValue("ClamAv:MaxStreamBytes", 1000L * 1024 * 1024),
    });
    builder.Services.AddSingleton<ClamAvMalwareScanner>();
    builder.Services.AddSingleton<IMalwareScanner>(sp => sp.GetRequiredService<ClamAvMalwareScanner>());
}
else
{
    builder.Services.AddSingleton<UnconfiguredMalwareScanner>();
    builder.Services.AddSingleton<IMalwareScanner>(sp => sp.GetRequiredService<UnconfiguredMalwareScanner>());
}

// The share.
builder.Services.AddSingleton(sp => new NfsHardlinkSoftwareLibrary(libraryRoot, sp.GetRequiredService<ILogger<NfsHardlinkSoftwareLibrary>>()));
builder.Services.AddSingleton<ISoftwareLibrary>(sp => sp.GetRequiredService<NfsHardlinkSoftwareLibrary>());

// Persistence.
builder.Services.AddSingleton<MartenEventStore>();
builder.Services.AddSingleton<IEventStore>(sp => sp.GetRequiredService<MartenEventStore>());
builder.Services.AddSingleton<SoftwareDownloadStreams>();
builder.Services.AddScoped<MartenSoftwareDownloadRepository>();
builder.Services.AddScoped<ISoftwareDownloadRepository>(sp => sp.GetRequiredService<MartenSoftwareDownloadRepository>());
builder.Services.AddSingleton<MartenRuleSetStore>();
builder.Services.AddSingleton<IRuleSetStore>(sp => sp.GetRequiredService<MartenRuleSetStore>());
builder.Services.AddSingleton<MartenSearchStore>();
builder.Services.AddSingleton<ISearchStore>(sp => sp.GetRequiredService<MartenSearchStore>());
builder.Services.AddSingleton<MartenDownloadOverviews>();
builder.Services.AddSingleton<IDownloadOverviews>(sp => sp.GetRequiredService<MartenDownloadOverviews>());

// The pipeline and the handlers. Scan progress is shared between the worker and the pages.
builder.Services.AddSingleton<ScanProgress>();
builder.Services.AddScoped<DownloadScanner>();
builder.Services.AddScoped<DownloadPipeline>();
builder.Services.AddScoped<SearchSoftwareHandler>();
builder.Services.AddScoped<ChooseReleaseHandler>();
builder.Services.AddScoped<AdvanceDownloadsHandler>();
builder.Services.AddScoped<ReleaseFromQuarantineHandler>();
builder.Services.AddScoped<CancelDownloadHandler>();
builder.Services.AddScoped<PurgeQuarantineHandler>();
builder.Services.AddScoped<SaveRulesHandler>();
builder.Services.AddScoped<NextCandidateFinder>();

builder.Services.AddHostedService<DownloadWorker>();

var app = builder.Build();

// Bring the schema up to date before the first request and the first tick.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<IDocumentStore>().Storage.ApplyAllConfiguredChangesToDatabaseAsync();
}

if (string.IsNullOrWhiteSpace(clamAvHost))
{
    app.Logger.LogWarning("ClamAv:Host is not set: finished software downloads wait in Scanning");
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Fout");
    app.UseHsts();
}

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages().WithStaticAssets();
app.MapGet("/healthz", () => "ok").AllowAnonymous();

app.Logger.LogInformation("Zeef started, library at {LibraryRoot}, worker every {Interval} s", libraryRoot, DownloadWorker.Interval.TotalSeconds.ToString(CultureInfo.InvariantCulture));

await app.RunAsync();
