using Kluskat.application.Commands;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kluskat.infrastructure.Services;

/// <summary>
/// Seeds the current household's empty list. The owner's from <c>startvulling.json</c>: the chore
/// list agreed in DESIGN.md section 7, which started life as the "Huishoudelijke taken" sheet,
/// applied at every start (a no-op once the list holds anything). An invited household's from
/// <c>starterlijst.json</c>: a short generic list (DESIGN.md section 8.3), applied when it picks its
/// animal and topped up at start-up until it went through in full.
/// </summary>
public sealed class StartvullingService(
    StartvullingToepassenHandler handler,
    StarterlijstAanvullenHandler aanvullen,
    ILogger<StartvullingService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly StartvullingToepassenHandler handler = handler ?? throw new ArgumentNullException(nameof(handler));
    private readonly StarterlijstAanvullenHandler aanvullen = aanvullen ?? throw new ArgumentNullException(nameof(aanvullen));
    private readonly ILogger<StartvullingService> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>The owner's seed file.</summary>
    internal const string Eigenaar = "startvulling.json";

    /// <summary>An invited household's seed file.</summary>
    internal const string Starter = "starterlijst.json";

    /// <summary>The owner's list, when the owner's list is empty.</summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once seeded (or skipped).</returns>
    public Task ToepassenAsync(CancellationToken cancellationToken = default) => ToepassenAsync(Eigenaar, cancellationToken);

    /// <summary>
    /// The starter list of an invited household: seeded, or topped up with what a cut-off seed left
    /// out, until it has gone through in full once.
    /// </summary>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>A task that completes once seeded (or skipped).</returns>
    public async Task StarterlijstAsync(CancellationToken cancellationToken = default)
        => Melden(await aanvullen.HandleAsync(new StarterlijstAanvullen { Klussen = Lezen(Starter) }, cancellationToken));

    private async Task ToepassenAsync(string bestand, CancellationToken cancellationToken)
        => Melden(await handler.HandleAsync(new StartvullingToepassen { Klussen = Lezen(bestand) }, cancellationToken));

    private void Melden(Result result)
    {
        if (!result.IsValid)
        {
            logger.LogWarning("Startvulling deels mislukt: {Reden}", string.Join("; ", result.Messages.Select(m => m.Message)));
        }
    }

    /// <summary>Reads an embedded seed list.</summary>
    /// <param name="bestand">The file: <see cref="Eigenaar"/> or <see cref="Starter"/>.</param>
    /// <returns>The klussen, in file order.</returns>
    internal static IReadOnlyList<Klus.Data> Lezen(string bestand = Eigenaar)
    {
        using var stream = typeof(StartvullingService).Assembly.GetManifestResourceStream($"Kluskat.infrastructure.Services.{bestand}")
            ?? throw new InvalidOperationException($"Embedded resource {bestand} is missing.");

        var regels = JsonSerializer.Deserialize<List<Regel>>(stream, JsonOptions)
            ?? throw new InvalidDataException($"{bestand} is empty.");

        return [.. regels.Select(r => new Klus.Data { Ruimte = r.Ruimte, Naam = r.Naam, IntervalDagen = r.Dagen, Grootte = r.Grootte })];
    }

    private sealed record Regel(string Ruimte, string Naam, int Dagen, Grootte Grootte);
}
