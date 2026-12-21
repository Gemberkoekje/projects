using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zeef.infrastructure.Adapters.Prowlarr;

/// <summary>
/// Prowlarr's v1 API behind <see cref="IIndexerSearch"/>: <c>/api/v1/indexer</c> for the list and
/// <c>/api/v1/search</c> for a search, with the API key in a header.
/// </summary>
public sealed class ProwlarrIndexerSearch(HttpClient http, ProwlarrSettings settings, ILogger<ProwlarrIndexerSearch> logger) : IIndexerSearch
{
    /// <summary>Torznab's PC category (4000) and its children, minus games; the console category is 1000.</summary>
    internal static readonly IReadOnlyDictionary<Category, int[]> Categories = new Dictionary<Category, int[]>
    {
        [Category.Software] = [4000],
        [Category.Games] = [4050, 1000],
    };

    private readonly HttpClient http = http ?? throw new ArgumentNullException(nameof(http));
    private readonly ProwlarrSettings settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly ILogger<ProwlarrIndexerSearch> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<Indexer>>> IndexersAsync(CancellationToken cancellationToken = default)
    {
        var found = await GetAsync<List<IndexerResource>>("api/v1/indexer", cancellationToken);
        if (!found.IsValid)
        {
            return Result.WithMessages<IReadOnlyList<Indexer>>(found.Messages);
        }

        return found.Value
            .Where(i => string.Equals(i.Protocol, "torrent", StringComparison.OrdinalIgnoreCase))
            .Select(i => new Indexer { Id = i.Id, Name = i.Name, Privacy = i.Privacy, Enabled = i.Enable })
            .ToArray();
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<Release>>> SearchAsync(string query, Category category, IReadOnlyCollection<int> indexerIds, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        ArgumentNullException.ThrowIfNull(indexerIds);

        return RunSearchAsync(query, category, indexerIds, cancellationToken);
    }

    /// <summary>Maps one Prowlarr result onto a <see cref="Release"/>.</summary>
    internal static Release Map(ReleaseResource resource) => new()
    {
        Title = resource.Title ?? string.Empty,
        IndexerId = resource.IndexerId,
        Indexer = resource.Indexer ?? string.Empty,
        InfoHash = (resource.InfoHash ?? string.Empty).Trim().ToLowerInvariant(),
        Size = resource.Size,
        Seeders = resource.Seeders ?? 0,
        PublishedOn = DateTime.SpecifyKind(resource.PublishDate, DateTimeKind.Utc),
        DownloadUrl = resource.DownloadUrl ?? string.Empty,
        MagnetUrl = resource.MagnetUrl ?? string.Empty,
        InfoUrl = resource.InfoUrl ?? string.Empty,
        Trusted = (resource.IndexerFlags ?? []).Any(f => f is "internal" or "scene"),
    };

    private async Task<Result<IReadOnlyList<Release>>> RunSearchAsync(string query, Category category, IReadOnlyCollection<int> indexerIds, CancellationToken cancellationToken)
    {
        if (!Categories.TryGetValue(category, out var categories))
        {
            return Result.WithMessages<IReadOnlyList<Release>>(ValidationMessage.Error("Kies software of games."));
        }

        var parameters = new List<string> { "type=search", "limit=100", $"query={Uri.EscapeDataString(query)}" };
        parameters.AddRange(categories.Select(c => string.Create(CultureInfo.InvariantCulture, $"categories={c}")));
        parameters.AddRange(indexerIds.Select(i => string.Create(CultureInfo.InvariantCulture, $"indexerIds={i}")));

        var found = await GetAsync<List<ReleaseResource>>($"api/v1/search?{string.Join('&', parameters)}", cancellationToken);
        if (!found.IsValid)
        {
            return Result.WithMessages<IReadOnlyList<Release>>(found.Messages);
        }

        return found.Value
            .Where(r => string.Equals(r.Protocol, "torrent", StringComparison.OrdinalIgnoreCase))
            .Select(Map)
            .ToArray();
    }

    private async Task<Result<T>> GetAsync<T>(string path, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Add("X-Api-Key", settings.ApiKey);
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Prowlarr answered {StatusCode} to {Path}", (int)response.StatusCode, path.Split('?')[0]);
                return Result.WithMessages<T>(ValidationMessage.Error($"Prowlarr antwoordde {(int)response.StatusCode}."));
            }

            var body = await response.Content.ReadFromJsonAsync<T>(cancellationToken);
            return body is null ? Result.WithMessages<T>(ValidationMessage.Error("Prowlarr gaf een leeg antwoord.")) : body;
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Prowlarr unreachable for {Path}", path.Split('?')[0]);
            return Result.WithMessages<T>(ValidationMessage.Error("Prowlarr is niet bereikbaar."));
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // HttpClient's own time-out, not the caller giving up: a slow indexer.
            logger.LogWarning(exception, "Prowlarr timed out on {Path}", path.Split('?')[0]);
            return Result.WithMessages<T>(ValidationMessage.Error("Prowlarr gaf geen antwoord op tijd."));
        }
        catch (JsonException exception)
        {
            logger.LogError(exception, "Prowlarr sent JSON Zeef can't read for {Path}", path.Split('?')[0]);
            return Result.WithMessages<T>(ValidationMessage.Error("Prowlarr gaf een antwoord dat Zeef niet kan lezen."));
        }
    }

    /// <summary>Prowlarr's indexer, as far as Zeef reads it.</summary>
    internal sealed record IndexerResource
    {
        [JsonPropertyName("id")]
        public int Id { get; init; }

        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        [JsonPropertyName("privacy")]
        public string Privacy { get; init; } = string.Empty;

        [JsonPropertyName("enable")]
        public bool Enable { get; init; }

        [JsonPropertyName("protocol")]
        public string Protocol { get; init; } = string.Empty;
    }

    /// <summary>Prowlarr's search result (<c>ReleaseResource</c>), as far as Zeef reads it.</summary>
    internal sealed record ReleaseResource
    {
        [JsonPropertyName("title")]
        public string Title { get; init; } = string.Empty;

        [JsonPropertyName("indexerId")]
        public int IndexerId { get; init; }

        [JsonPropertyName("indexer")]
        public string Indexer { get; init; } = string.Empty;

        [JsonPropertyName("infoHash")]
        public string InfoHash { get; init; } = string.Empty;

        [JsonPropertyName("size")]
        public long Size { get; init; }

        // Nullable on purpose: Prowlarr sends null when an indexer doesn't report seeders, and
        // System.Text.Json can't put null in an int. Map() turns it into 0, a hard reject.
        [JsonPropertyName("seeders")]
        public int? Seeders { get; init; }

        [JsonPropertyName("publishDate")]
        public DateTime PublishDate { get; init; }

        [JsonPropertyName("downloadUrl")]
        public string DownloadUrl { get; init; } = string.Empty;

        [JsonPropertyName("magnetUrl")]
        public string MagnetUrl { get; init; } = string.Empty;

        [JsonPropertyName("infoUrl")]
        public string InfoUrl { get; init; } = string.Empty;

        [JsonPropertyName("protocol")]
        public string Protocol { get; init; } = string.Empty;

        [JsonPropertyName("indexerFlags")]
        public IReadOnlyList<string> IndexerFlags { get; init; } = [];
    }
}
