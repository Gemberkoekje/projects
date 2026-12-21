using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Zeef.infrastructure.Adapters.QBittorrent;

/// <summary>
/// qBittorrent's WebAPI v2 (5.x) behind <see cref="ITorrentClient"/>. It logs in with a cookie, and
/// logs in again when the cookie is refused. Software and games get categories of their own, so
/// they save to <c>@Downloads/complete/software</c> and <c>…/games</c>.
/// </summary>
/// <remarks>
/// Prowlarr's download link can redirect to a magnet, which qBittorrent doesn't follow (DESIGN.md
/// 11), so Zeef fetches it itself with <paramref name="downloads"/>, a client that doesn't follow
/// redirects, and hands qBittorrent either the magnet or the .torrent's bytes.
/// </remarks>
public sealed class QBittorrentTorrentClient(
    HttpClient http,
    HttpClient downloads,
    QBittorrentSettings settings,
    ILogger<QBittorrentTorrentClient> logger) : ITorrentClient
{
    /// <summary>The name of the HTTP client that fetches Prowlarr's download links without following redirects.</summary>
    public const string DownloadClientName = "prowlarr-downloads";

    private readonly HttpClient http = http ?? throw new ArgumentNullException(nameof(http));
    private readonly HttpClient downloads = downloads ?? throw new ArgumentNullException(nameof(downloads));
    private readonly QBittorrentSettings settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly ILogger<QBittorrentTorrentClient> logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private bool categoriesReady;

    /// <summary>qBittorrent's category for a kind of download.</summary>
    /// <param name="category">Software or games.</param>
    /// <returns><c>software</c> or <c>games</c>.</returns>
    public static string CategoryName(Category category) => category switch
    {
        Category.Software => "software",
        Category.Games => "games",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, "A download is software or a game."),
    };

    /// <inheritdoc />
    public Task<Result<string>> AddAsync(Release release, Category category, string tag, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);

        return AddReleaseAsync(release, category, tag, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<TorrentStatus>> StatusAsync(string infoHash, CancellationToken cancellationToken = default)
    {
        var found = await GetJsonAsync<List<TorrentInfo>>($"api/v2/torrents/info?hashes={infoHash}", cancellationToken);
        if (!found.IsValid)
        {
            return Result.WithMessages<TorrentStatus>(found.Messages);
        }

        var torrent = found.Value.FirstOrDefault();
        return torrent is null ? TorrentStatus.Missing : ToStatus(torrent);
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<FileEntry>>> FilesAsync(string infoHash, CancellationToken cancellationToken = default)
    {
        var found = await GetJsonAsync<List<TorrentFile>>($"api/v2/torrents/files?hash={infoHash}", cancellationToken);
        if (!found.IsValid)
        {
            return Result.WithMessages<IReadOnlyList<FileEntry>>(found.Messages);
        }

        return found.Value
            .Select(f => new FileEntry { Index = f.Index, Path = f.Name.Replace('\\', '/'), Size = f.Size })
            .ToArray();
    }

    /// <inheritdoc />
    public Task<Result> SkipFilesAsync(string infoHash, IReadOnlyCollection<int> indexes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(indexes);

        return PostAsync(
            "api/v2/torrents/filePrio",
            new Dictionary<string, string>
            {
                ["hash"] = infoHash,
                ["id"] = string.Join('|', indexes.Select(i => i.ToString(CultureInfo.InvariantCulture))),
                ["priority"] = "0",
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result> StartAsync(string infoHash, CancellationToken cancellationToken = default)
        => PostAsync("api/v2/torrents/start", new Dictionary<string, string> { ["hashes"] = infoHash }, cancellationToken);

    /// <inheritdoc />
    public Task<Result> RemoveAsync(string infoHash, bool deleteFiles, CancellationToken cancellationToken = default)
        => PostAsync(
            "api/v2/torrents/delete",
            new Dictionary<string, string>
            {
                ["hashes"] = infoHash,
                ["deleteFiles"] = deleteFiles ? "true" : "false",
            },
            cancellationToken);

    /// <summary>Maps qBittorrent's torrent onto Zeef's status.</summary>
    internal static TorrentStatus ToStatus(TorrentInfo torrent) => new()
    {
        State = torrent.State,
        HasMetadata = torrent.HasMetadata && torrent.State is not ("metaDL" or "forcedMetaDL"),
        Complete = torrent.Progress >= 1.0 && torrent.State is not ("checkingDL" or "checkingUP" or "checkingResumeData" or "moving" or "error" or "missingFiles"),
        SeedingStopped = torrent.Progress >= 1.0 && torrent.State == "stoppedUP",
        Progress = torrent.Progress,
        SavePath = torrent.SavePath,
    };

    /// <summary>The info-hash in a magnet link (<c>xt=urn:btih:…</c>), in lower-case hex; empty when it has none.</summary>
    internal static string MagnetHash(string magnet)
    {
        const string marker = "xt=urn:btih:";
        var start = magnet.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return string.Empty;
        }

        var hash = magnet[(start + marker.Length)..].Split('&')[0];
        return hash.Length == 40 ? hash.ToLowerInvariant() : string.Empty;
    }

    private async Task<Result<string>> AddReleaseAsync(Release release, Category category, string tag, CancellationToken cancellationToken)
    {
        var ready = await EnsureCategoriesAsync(cancellationToken);
        if (!ready.IsValid)
        {
            return Result.WithMessages<string>(ready.Messages);
        }

        var source = await SourceAsync(release, cancellationToken);
        if (!source.IsValid)
        {
            return Result.WithMessages<string>(source.Messages);
        }

        // A fresh form per attempt: the first attempt's request disposes its content.
        HttpRequestMessage Add() => new(HttpMethod.Post, "api/v2/torrents/add") { Content = AddForm(source.Value, category, tag) };

        var added = await SendAsync(Add, cancellationToken);
        if (!added.IsValid)
        {
            return Result.WithMessages<string>(added.Messages);
        }

        return await HashByTagAsync(tag, source.Value.Magnet, cancellationToken);
    }

    private MultipartFormDataContent AddForm(TorrentSource source, Category category, string tag)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(CategoryName(category)), "category" },
            { new StringContent(tag), "tags" },
            { new StringContent("MetadataReceived"), "stopCondition" },
            { new StringContent("false"), "autoTMM" },
            { new StringContent(SavePath(category)), "savepath" },
        };

        if (source.Magnet.Length > 0)
        {
            form.Add(new StringContent(source.Magnet), "urls");
        }
        else
        {
            var file = new ByteArrayContent(source.Torrent);
            file.Headers.ContentType = new("application/x-bittorrent");
            form.Add(file, "torrents", "release.torrent");
        }

        return form;
    }

    private string SavePath(Category category) => $"{settings.CompletePath.TrimEnd('/')}/{CategoryName(category)}";

    /// <summary>The torrent's hash: looked up by its tag, which works for magnets and files alike.</summary>
    private async Task<Result<string>> HashByTagAsync(string tag, string magnet, CancellationToken cancellationToken)
    {
        var found = await GetJsonAsync<List<TorrentInfo>>($"api/v2/torrents/info?tag={Uri.EscapeDataString(tag)}", cancellationToken);
        if (found.IsValid && found.Value.Count > 0)
        {
            return found.Value[0].Hash;
        }

        var fromMagnet = MagnetHash(magnet);
        return fromMagnet.Length > 0
            ? fromMagnet
            : Result.WithMessages<string>(ValidationMessage.Error("qBittorrent nam de torrent niet aan."));
    }

    /// <summary>The magnet, or the .torrent's bytes, behind a release.</summary>
    private async Task<Result<TorrentSource>> SourceAsync(Release release, CancellationToken cancellationToken)
    {
        if (release.MagnetUrl.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
        {
            return new TorrentSource { Magnet = release.MagnetUrl };
        }

        if (string.IsNullOrWhiteSpace(release.DownloadUrl))
        {
            return Result.WithMessages<TorrentSource>(ValidationMessage.Error("De release heeft geen downloadlink."));
        }

        if (release.DownloadUrl.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
        {
            return new TorrentSource { Magnet = release.DownloadUrl };
        }

        try
        {
            using var response = await downloads.GetAsync(new Uri(release.DownloadUrl), cancellationToken);
            var location = response.Headers.Location?.OriginalString ?? string.Empty;
            if ((int)response.StatusCode is >= 300 and < 400 && location.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase))
            {
                return new TorrentSource { Magnet = location };
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Download link of {Indexer} answered {StatusCode}", release.Indexer, (int)response.StatusCode);
                return Result.WithMessages<TorrentSource>(ValidationMessage.Error($"De downloadlink antwoordde {(int)response.StatusCode}."));
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return bytes.Length > 0 && bytes[0] == (byte)'d'
                ? new TorrentSource { Torrent = bytes }
                : Result.WithMessages<TorrentSource>(ValidationMessage.Error("De downloadlink gaf geen torrentbestand."));
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Download link of {Indexer} unreachable", release.Indexer);
            return Result.WithMessages<TorrentSource>(ValidationMessage.Error("De downloadlink is niet bereikbaar."));
        }
    }

    /// <summary>Creates the software and games categories once per process; one that exists already answers 409.</summary>
    private async Task<Result> EnsureCategoriesAsync(CancellationToken cancellationToken)
    {
        if (categoriesReady)
        {
            return Result.OK;
        }

        foreach (var category in new[] { Category.Software, Category.Games })
        {
            var name = CategoryName(category);
            var created = await SendAsync(
                () => new HttpRequestMessage(HttpMethod.Post, "api/v2/torrents/createCategory")
                {
                    Content = new FormUrlEncodedContent(new Dictionary<string, string>
                    {
                        ["category"] = name,
                        ["savePath"] = SavePath(category),
                    }),
                },
                cancellationToken,
                HttpStatusCode.Conflict);

            if (!created.IsValid)
            {
                return created;
            }
        }

        categoriesReady = true;
        return Result.OK;
    }

    private Task<Result> PostAsync(string path, Dictionary<string, string> fields, CancellationToken cancellationToken)
        => SendAsync(() => new HttpRequestMessage(HttpMethod.Post, path) { Content = new FormUrlEncodedContent(fields) }, cancellationToken);

    private Task<Result<T>> GetJsonAsync<T>(string path, CancellationToken cancellationToken)
        where T : class, new()
        => SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, path),
            HttpStatusCode.OK,
            async (response, token) => await response.Content.ReadFromJsonAsync<T>(token) ?? new T(),
            cancellationToken);

    private async Task<Result> SendAsync(Func<HttpRequestMessage> request, CancellationToken cancellationToken, HttpStatusCode alsoFine = HttpStatusCode.OK)
    {
        var sent = await SendAsync(request, alsoFine, (_, _) => Task.FromResult(true), cancellationToken);
        return sent.IsValid ? Result.OK : Result.WithMessages(sent.Messages);
    }

    /// <summary>Sends a request, logging in first when the cookie is missing or refused, and reads the answer.</summary>
    private async Task<Result<T>> SendAsync<T>(
        Func<HttpRequestMessage> request,
        HttpStatusCode alsoFine,
        Func<HttpResponseMessage, CancellationToken, Task<T>> read,
        CancellationToken cancellationToken)
    {
        try
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                using var message = request();
                using var response = await http.SendAsync(message, cancellationToken);
                if (response.StatusCode == HttpStatusCode.Forbidden && attempt == 0)
                {
                    var login = await LoginAsync(cancellationToken);
                    if (!login.IsValid)
                    {
                        return Result.WithMessages<T>(login.Messages);
                    }

                    continue;
                }

                if (response.IsSuccessStatusCode || response.StatusCode == alsoFine)
                {
                    return await read(response, cancellationToken);
                }

                logger.LogError("qBittorrent answered {StatusCode} to {Path}", (int)response.StatusCode, message.RequestUri?.OriginalString.Split('?')[0]);
                return Result.WithMessages<T>(ValidationMessage.Error($"qBittorrent antwoordde {(int)response.StatusCode}."));
            }

            return Result.WithMessages<T>(ValidationMessage.Error("qBittorrent weigert Zeef, ook na opnieuw inloggen."));
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "qBittorrent unreachable");
            return Result.WithMessages<T>(ValidationMessage.Error("qBittorrent is niet bereikbaar."));
        }
    }

    private async Task<Result> LoginAsync(CancellationToken cancellationToken)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["username"] = settings.Username,
            ["password"] = settings.Password,
        });
        using var response = await http.PostAsync(new Uri("api/v2/auth/login", UriKind.Relative), content, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (response.IsSuccessStatusCode && body.StartsWith("Ok", StringComparison.Ordinal))
        {
            return Result.OK;
        }

        logger.LogError("qBittorrent refused Zeef's login ({StatusCode})", (int)response.StatusCode);
        return Result.WithMessages(ValidationMessage.Error("qBittorrent weigert de inlog van Zeef."));
    }

    /// <summary>A magnet, or the bytes of a .torrent.</summary>
    private sealed record TorrentSource
    {
        public string Magnet { get; init; } = string.Empty;

        public byte[] Torrent { get; init; } = [];
    }

    /// <summary>qBittorrent's torrent (<c>/torrents/info</c>), as far as Zeef reads it.</summary>
    internal sealed record TorrentInfo
    {
        [JsonPropertyName("hash")]
        public string Hash { get; init; } = string.Empty;

        [JsonPropertyName("state")]
        public string State { get; init; } = string.Empty;

        [JsonPropertyName("progress")]
        public double Progress { get; init; }

        [JsonPropertyName("has_metadata")]
        public bool HasMetadata { get; init; }

        [JsonPropertyName("save_path")]
        public string SavePath { get; init; } = string.Empty;
    }

    /// <summary>qBittorrent's file (<c>/torrents/files</c>), as far as Zeef reads it.</summary>
    internal sealed record TorrentFile
    {
        [JsonPropertyName("index")]
        public int Index { get; init; }

        [JsonPropertyName("name")]
        public string Name { get; init; } = string.Empty;

        [JsonPropertyName("size")]
        public long Size { get; init; }
    }
}
