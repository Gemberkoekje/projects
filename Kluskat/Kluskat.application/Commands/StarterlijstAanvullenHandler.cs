using Kluskat.application.Startvulling;

namespace Kluskat.application.Commands;

/// <summary>
/// Seeds an invited household's starter list, or tops it up: every klus on the list that the
/// household never had (same room and name, geschrapte included) is added, staggered as a fresh seed
/// would be. Once it has gone through in full, the profile remembers it and the list is left alone:
/// a later change to the starter file never reaches an existing household, and a trimmed list stays
/// trimmed.
/// </summary>
/// <remarks>
/// Each klus is its own stream, so a seed that is cut off (a dropped request, a restart) leaves part
/// of the list. The first one did, on 2026-12-01: 16 of 27, and "the list is not empty" kept it that
/// way. Topping up is the repair, at the welcome and at every start until the list is complete.
/// </remarks>
public sealed class StarterlijstAanvullenHandler(
    HuidigHuishouden huishouden,
    IKlusRepository repository,
    IKlusOverzichtStore overzichten,
    IProfielStore profielen,
    ILogger<StarterlijstAanvullenHandler> logger)
{
    /// <summary>
    /// One seed at a time: a second tap on the welcome must not add the same klussen as the first,
    /// still running. The app runs as a single pod, so a lock in the process is enough.
    /// </summary>
    private static readonly SemaphoreSlim EenTegelijk = new SemaphoreSlim(1, 1);

    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IKlusRepository repository = repository ?? throw new ArgumentNullException(nameof(repository));
    private readonly IKlusOverzichtStore overzichten = overzichten ?? throw new ArgumentNullException(nameof(overzichten));
    private readonly IProfielStore profielen = profielen ?? throw new ArgumentNullException(nameof(profielen));
    private readonly ILogger<StarterlijstAanvullenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The starter list.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>OK, or the messages of the klussen that could not be added.</returns>
    public Task<Result> HandleAsync(StarterlijstAanvullen command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return AanvullenAsync(command, cancellationToken);
    }

    private async Task<Result> AanvullenAsync(StarterlijstAanvullen command, CancellationToken cancellationToken)
    {
        await EenTegelijk.WaitAsync(cancellationToken);
        try
        {
            return await OnderSlotAsync(command, cancellationToken);
        }
        finally
        {
            EenTegelijk.Release();
        }
    }

    private async Task<Result> OnderSlotAsync(StarterlijstAanvullen command, CancellationToken cancellationToken)
    {
        // Only ever an account's own list: one who shares a housemate's (and finishes the welcome
        // only then) must not top up the shared list with its own starter list.
        if (!huishouden.IsEigenLijst)
        {
            logger.LogInformation("Starterlijst overgeslagen: {GebruikerId} deelt de lijst van {Lijst}.", huishouden.Gebruiker, huishouden.Lijst);
            return Result.OK;
        }

        if ((await profielen.LadenAsync(cancellationToken)).StarterlijstToegepast)
        {
            return Result.OK;
        }

        var bekend = (await overzichten.AlleAsync(cancellationToken)).Select(k => Sleutel(k.Ruimte, k.Naam)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var laatstGedaan = Spreiding.LaatstGedaan([.. command.Klussen.Select(k => k.IntervalDagen)], Clock.UtcNow());
        var redenen = new List<IValidationMessage>();
        var toegevoegd = 0;

        for (var i = 0; i < command.Klussen.Count; i++)
        {
            var data = command.Klussen[i];
            if (bekend.Contains(Sleutel(data.Ruimte, data.Naam)))
            {
                continue;
            }

            var klus = Klus.Toevoegen(data, laatstGedaan[i]);
            var opgeslagen = klus.IsValid ? await repository.OpslaanAsync(klus.Value, cancellationToken) : klus;

            if (opgeslagen.IsValid)
            {
                toegevoegd++;
            }
            else
            {
                logger.LogWarning("Starterlijst: {Naam} niet toegevoegd: {Reden}", data.Naam, opgeslagen.Redenen());
                redenen.AddRange(opgeslagen.Messages);
            }
        }

        if (redenen.Count > 0)
        {
            return Result.WithMessages(redenen);
        }

        var profiel = await profielen.LadenAsync(cancellationToken);
        await profielen.OpslaanAsync(profiel with { StarterlijstToegepast = true }, cancellationToken);
        logger.LogInformation("Starterlijst toegepast: {Aantal} klussen toegevoegd, {Bekend} waren er al.", toegevoegd, command.Klussen.Count - toegevoegd);
        return Result.OK;
    }

    private static string Sleutel(string ruimte, string naam) => $"{ruimte.Trim()}\n{naam.Trim()}";
}
