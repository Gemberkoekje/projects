using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Zeef.WebApp.Worker;

/// <summary>
/// The software path's heartbeat (DESIGN.md 7.3): every few seconds it takes each download that
/// needs it one step further. A tick that throws is logged and the next one runs as usual.
/// </summary>
public sealed class DownloadWorker(IServiceScopeFactory scopes, ILogger<DownloadWorker> logger) : BackgroundService
{
    /// <summary>The pause between two ticks.</summary>
    internal static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly ILogger<DownloadWorker> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<AdvanceDownloadsHandler>().HandleAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Download worker tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
