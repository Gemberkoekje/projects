using Kluskat.application.Ports;
using Kluskat.infrastructure.Adapters.Application;
using Kluskat.infrastructure.Adapters.DataProtection;
using Kluskat.infrastructure.MartenDb;
using Kluskat.infrastructure.Services;
using Kluskat.WebApp;
using Marten;
using Microsoft.AspNetCore.Authentication;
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
using System.Threading.RateLimiting;

// The content root is the app's own directory, not whatever working directory it was started from.
// Without that, static assets are found in the manifest next to the assembly but their files are
// not, and every asset comes back as an empty 200.
var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

// Behind the cluster's nginx ingress, which terminates TLS.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var connectionString = builder.Configuration.GetConnectionString("Postgres")
    ?? throw new InvalidOperationException("Connection string 'Postgres' not found.");

// The owner: the one account that exists without an invite, and the one that everything from the
// one-user days belongs to. Its first Google sign-in must bring this address.
var eigenaarAdres = builder.Configuration["Auth:Eigenaar"];
if (string.IsNullOrWhiteSpace(eigenaarAdres))
{
    throw new InvalidOperationException("Auth:Eigenaar is not set; without the owner's address nobody can sign in.");
}

// Marten is both the event store (the klus streams) and the document store (read models, the
// sessie, the completion log, the accounts and the data-protection keys); see MartenOpties.
builder.Services.AddMarten(options => MartenOpties.Instellen(options, connectionString));

// Data protection. The pod has no volume, so without a persisted ring every image bump would hand
// out fresh keys and sign you out of a cookie that is meant to last a year.
builder.Services.AddDataProtection().SetApplicationName("kluskat");
builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
    new ConfigureOptions<KeyManagementOptions>(options =>
        options.XmlRepository = new MartenXmlRepository(sp.GetRequiredService<IDocumentStore>())));

// Signed in with Google or Microsoft, then for a year on each device through Kluskat's own cookie,
// which names the account. Sliding, so a phone that is used every few days never asks again. The
// provider's answer first lands in a short-lived external cookie that the sign-in page reads.
var authentication = builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Aanmelden";
        options.Cookie.Name = "kluskat";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = Aanmelding.Geldigheid;
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = Aanmelding.ControlerenAsync;
    })
    .AddCookie(Aanmelding.ExternSchema, options =>
    {
        options.Cookie.Name = "kluskat-extern";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
    });

// Google is how the owner signs in, so outside Development it must be configured.
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    authentication.AddGoogle(Aanmelding.Google, options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.SignInScheme = Aanmelding.ExternSchema;

        // Whether Google verified the address: the owner's account is only ever claimed by a verified
        // one. The user-info endpoint calls it email_verified (v3) or verified_email (v2).
        options.ClaimActions.MapJsonKey(Aanmelding.GeverifieerdClaim, "email_verified");
        options.ClaimActions.MapJsonKey(Aanmelding.GeverifieerdClaim, "verified_email");
    });
}
else if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("Authentication:Google:ClientId and Authentication:Google:ClientSecret are not set; the owner signs in with Google.");
}

// Microsoft is optional: for invited people without a Google account.
var microsoftClientId = builder.Configuration["Authentication:Microsoft:ClientId"];
var microsoftClientSecret = builder.Configuration["Authentication:Microsoft:ClientSecret"];
if (!string.IsNullOrWhiteSpace(microsoftClientId) && !string.IsNullOrWhiteSpace(microsoftClientSecret))
{
    authentication.AddMicrosoftAccount(Aanmelding.Microsoft, options =>
    {
        options.ClientId = microsoftClientId;
        options.ClientSecret = microsoftClientSecret;
        options.SignInScheme = Aanmelding.ExternSchema;
    });
}

// Every page is closed unless it says [AllowAnonymous]: the site is on the public ingress.
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// The sign-in page is the one thing a stranger can poke at, so it is rate limited per address. A
// sign-in takes three requests (the page, the hand-off to the provider, the way back), and a
// household shares one address, so the limit leaves room for a few attempts by two people.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(Aanmelding.RateLimitPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "onbekend",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(5) }));
});

builder.Services.AddRazorPages()
    .AddMvcOptions(options => options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);

// The household a request works on: chosen from the sign-in cookie, read by every household store.
builder.Services.AddScoped<HuidigHuishouden>();
builder.Services.AddScoped<HuishoudenSessies>();

// Persistence. Everything that reads or writes a household is scoped, because the household is.
builder.Services.AddScoped<MartenEventStore>();
builder.Services.AddScoped<IEventStore<Uuid>>(sp => sp.GetRequiredService<MartenEventStore>());
builder.Services.AddScoped<KlusRepository>();
builder.Services.AddScoped<MartenKlusRepository>();
builder.Services.AddScoped<IKlusRepository>(sp => sp.GetRequiredService<MartenKlusRepository>());
builder.Services.AddScoped<MartenKlusOverzichtStore>();
builder.Services.AddScoped<IKlusOverzichtStore>(sp => sp.GetRequiredService<MartenKlusOverzichtStore>());
builder.Services.AddScoped<MartenSessieStore>();
builder.Services.AddScoped<ISessieStore>(sp => sp.GetRequiredService<MartenSessieStore>());
builder.Services.AddScoped<MartenVoltooiingStore>();
builder.Services.AddScoped<IVoltooiingStore>(sp => sp.GetRequiredService<MartenVoltooiingStore>());
builder.Services.AddScoped<MartenProfielStore>();
builder.Services.AddScoped<IProfielStore>(sp => sp.GetRequiredService<MartenProfielStore>());
builder.Services.AddScoped<MartenGebruikerStore>();
builder.Services.AddScoped<IGebruikerStore>(sp => sp.GetRequiredService<MartenGebruikerStore>());
builder.Services.AddScoped<MartenUitnodigingStore>();
builder.Services.AddScoped<IUitnodigingStore>(sp => sp.GetRequiredService<MartenUitnodigingStore>());
builder.Services.AddScoped<MartenMaatschapStore>();
builder.Services.AddScoped<IMaatschapStore>(sp => sp.GetRequiredService<MartenMaatschapStore>());
builder.Services.AddScoped<Uitnodigingen>();
builder.Services.AddScoped<Huisgenoten>();
builder.Services.AddScoped<MartenVasthoudingStore>();
builder.Services.AddScoped<IVasthoudingStore>(sp => sp.GetRequiredService<MartenVasthoudingStore>());
builder.Services.AddScoped<MartenAanmoedigingStore>();
builder.Services.AddScoped<IAanmoedigingStore>(sp => sp.GetRequiredService<MartenAanmoedigingStore>());
builder.Services.AddScoped<MartenMaatjeInzage>();
builder.Services.AddScoped<IMaatjeInzage>(sp => sp.GetRequiredService<MartenMaatjeInzage>());
builder.Services.AddScoped<Maatjesbeelden>();

// Command handlers.
builder.Services.AddScoped<KlusGedaanMeldenHandler>();
builder.Services.AddScoped<KlusOverslaanHandler>();
builder.Services.AddScoped<GedaanTerugdraaienHandler>();
builder.Services.AddScoped<OvergeslagenVrijgevenHandler>();
builder.Services.AddScoped<KlusToevoegenHandler>();
builder.Services.AddScoped<KlusAanpassenHandler>();
builder.Services.AddScoped<KlusSchrappenHandler>();
builder.Services.AddScoped<KlusGedaanOpHandler>();
builder.Services.AddScoped<KlusAlGedaanHandler>();
builder.Services.AddScoped<KlussenVasthoudenHandler>();
builder.Services.AddScoped<StartvullingToepassenHandler>();
builder.Services.AddScoped<StarterlijstAanvullenHandler>();
builder.Services.AddScoped<AccessoireKiezenHandler>();
builder.Services.AddScoped<ZelfKiezenInstellenHandler>();
builder.Services.AddScoped<AanmeldenHandler>();
builder.Services.AddScoped<EigenaarVastleggenHandler>();
builder.Services.AddScoped<UitnodigingMakenHandler>();
builder.Services.AddScoped<UitnodigingIntrekkenHandler>();
builder.Services.AddScoped<UitnodigingAannemenHandler>();
builder.Services.AddScoped<WelkomAfrondenHandler>();
builder.Services.AddScoped<UiterlijkKiezenHandler>();
builder.Services.AddScoped<AanmoedigenHandler>();
builder.Services.AddScoped<AanmoedigingenGezienHandler>();
builder.Services.AddScoped<MaatjesGezienHandler>();
builder.Services.AddScoped<DelenStoppenHandler>();

// Query handlers.
builder.Services.AddScoped<VolgendeKlusOphalenHandler>();
builder.Services.AddScoped<OverwinningOphalenHandler>();
builder.Services.AddScoped<KlussenOphalenHandler>();
builder.Services.AddScoped<KlusOphalenHandler>();
builder.Services.AddScoped<ProfielOphalenHandler>();
builder.Services.AddScoped<UitnodigingOphalenHandler>();
builder.Services.AddScoped<MaatjesOphalenHandler>();
builder.Services.AddScoped<MaatjesPaginaOphalenHandler>();
builder.Services.AddScoped<MaatjesBalkOphalenHandler>();
builder.Services.AddScoped<AanmoedigingenOphalenHandler>();
builder.Services.AddScoped<HuisgenotenOphalenHandler>();

builder.Services.AddScoped<StartvullingService>();
builder.Services.AddScoped<LeesmodelVernieuwingService>();
builder.Services.AddScoped<VerhuisService>();

var app = builder.Build();

// Start-up, before the first request: bring the schema up to date, make sure the owner's account
// exists, and give it everything from the one-user days (a no-op ever after).
IReadOnlyList<Gebruiker> gebruikers;
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<IDocumentStore>().Storage.ApplyAllConfiguredChangesToDatabaseAsync();

    var eigenaar = await scope.ServiceProvider.GetRequiredService<EigenaarVastleggenHandler>()
        .HandleAsync(new EigenaarVastleggen { Email = eigenaarAdres });
    if (!eigenaar.IsValid)
    {
        throw new InvalidOperationException($"The owner's account could not be set up: {string.Join("; ", eigenaar.Messages.Select(m => m.Message))}");
    }

    await scope.ServiceProvider.GetRequiredService<VerhuisService>().VerhuizenAsync(eigenaar.Value.GebruikerId);
    gebruikers = await scope.ServiceProvider.GetRequiredService<IGebruikerStore>().AlleAsync();
}

// Then per account, on its own list: the owner's chore list on an empty database, an invited
// account's starter list topped up if its seed was cut off, and the stored chore overviews brought in
// line with their streams, so a read-model field added in a release is filled in. Every list is some
// account's own: a shared list is its first member's, a parked one is waiting for its owner.
foreach (var gebruiker in gebruikers)
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<HuidigHuishouden>().Kiezen(gebruiker.GebruikerId);

    if (gebruiker.IsEigenaar)
    {
        await scope.ServiceProvider.GetRequiredService<StartvullingService>().ToepassenAsync();
    }
    else if (!gebruiker.MoetKiezen)
    {
        await scope.ServiceProvider.GetRequiredService<StartvullingService>().StarterlijstAsync();
    }

    await scope.ServiceProvider.GetRequiredService<LeesmodelVernieuwingService>().VernieuwenAsync();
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

// The signed-in account's household is the one this request reads and writes.
app.Use(HuishoudenKeuze.KiezenAsync);

app.UseAuthorization();

// The sign-in page, the manifest and the icons must load before anyone is signed in.
app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages().WithStaticAssets();
app.MapGet("/healthz", () => "ok").AllowAnonymous();

await app.RunAsync();
