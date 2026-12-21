using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NSubstitute;
using System.Net.Http;
using Zeef.WebApp.Worker;

namespace Zeef.test.TestHelpers;

/// <summary>
/// Zeef in memory on a real PostgreSQL database, with fakes for Prowlarr, qBittorrent, ClamAV and
/// the share, and without the worker, so a spec moves downloads along itself.
/// </summary>
internal sealed class ZeefWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string connectionString;

    /// <summary>Initializes a new instance of the <see cref="ZeefWebApplicationFactory"/> class, on the given database.</summary>
    /// <param name="connectionString">An empty database of its own.</param>
    public ZeefWebApplicationFactory(string connectionString)
    {
        this.connectionString = connectionString;
        Torrents.AddAsync(default!, default, default!, default).ReturnsForAnyArgs(_ => Result.For(Guid.NewGuid().ToString("N")));
        Torrents.RemoveAsync(default!, default, default).ReturnsForAnyArgs(Result.OK);
        Library.PurgeAsync(default, default).ReturnsForAnyArgs(Result.OK);
    }

    /// <summary>The password of this run; made up per host.</summary>
    public string Password { get; } = Guid.NewGuid().ToString("N");

    /// <summary>Prowlarr.</summary>
    public IIndexerSearch Prowlarr { get; } = Substitute.For<IIndexerSearch>();

    /// <summary>qBittorrent.</summary>
    public ITorrentClient Torrents { get; } = Substitute.For<ITorrentClient>();

    /// <summary>ClamAV.</summary>
    public IMalwareScanner Scanner { get; } = Substitute.For<IMalwareScanner>();

    /// <summary>The share.</summary>
    public ISoftwareLibrary Library { get; } = Substitute.For<ISoftwareLibrary>();

    /// <summary>A client that keeps cookies and does not follow redirects, so specs can assert on them.</summary>
    /// <returns>The client.</returns>
    public HttpClient CreateAnonymousClient() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    /// <summary>A client signed in through the sign-in page.</summary>
    /// <returns>The client.</returns>
    public async Task<HttpClient> CreateSignedInClientAsync()
    {
        var client = CreateAnonymousClient();
        using var response = await client.SubmitAsync("/Aanmelden", "/Aanmelden", ("Wachtwoord", Password));
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Redirect, "the test password signs in");
        return client;
    }

    /// <summary>Runs <paramref name="work"/> with a scoped service, as a request would.</summary>
    /// <typeparam name="T">The service.</typeparam>
    /// <param name="work">What to do with it.</param>
    /// <returns>A task.</returns>
    public async Task WithAsync<T>(Func<T, Task> work)
        where T : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        await work(scope.ServiceProvider.GetRequiredService<T>());
    }

    /// <inheritdoc />
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Postgres", connectionString);
        builder.UseSetting("Auth:Password", Password);
        builder.UseSetting("Library:Root", Path.GetTempPath());
        builder.UseSetting("Prowlarr:BaseUrl", "http://prowlarr.invalid/");
        builder.UseSetting("Prowlarr:ApiKey", "unused");
        builder.UseSetting("QBittorrent:BaseUrl", "http://qbittorrent.invalid/");
        builder.UseSetting("QBittorrent:Username", "unused");
        builder.UseSetting("QBittorrent:Password", "unused");
        builder.UseSetting("ClamAv:Host", string.Empty);

        builder.ConfigureTestServices(services =>
        {
            // The same lifetimes as the real adapters.
            services.RemoveAll<IIndexerSearch>();
            services.AddScoped(_ => Prowlarr);
            services.RemoveAll<ITorrentClient>();
            services.AddScoped(_ => Torrents);
            services.RemoveAll<IMalwareScanner>();
            services.AddSingleton(Scanner);
            services.RemoveAll<ISoftwareLibrary>();
            services.AddSingleton(Library);

            services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService) && d.ImplementationType == typeof(DownloadWorker)));
        });
    }
}
