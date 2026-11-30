namespace Kluskat.application.Commands;

/// <summary>Stores the current account's animal and name.</summary>
public sealed class WelkomAfrondenHandler(
    HuidigHuishouden huishouden,
    IGebruikerStore gebruikers,
    ILogger<WelkomAfrondenHandler> logger)
{
    /// <summary>The longest name Kluskat keeps.</summary>
    public const int MaxNaamLengte = 40;

    private readonly HuidigHuishouden huishouden = huishouden ?? throw new ArgumentNullException(nameof(huishouden));
    private readonly IGebruikerStore gebruikers = gebruikers ?? throw new ArgumentNullException(nameof(gebruikers));
    private readonly ILogger<WelkomAfrondenHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The animal and the name.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The updated account, or a message when a choice is missing.</returns>
    public Task<Result<Gebruiker>> HandleAsync(WelkomAfronden command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return AfrondenAsync(command, cancellationToken);
    }

    private async Task<Result<Gebruiker>> AfrondenAsync(WelkomAfronden command, CancellationToken cancellationToken)
    {
        var naam = (command.Naam ?? string.Empty).Trim();
        var fouten = new List<IValidationMessage>();

        if (command.Dier == Dier.None)
        {
            fouten.Add(ValidationMessage.Error("Kies een kat of een konijn."));
        }

        if (naam.Length == 0)
        {
            fouten.Add(ValidationMessage.Error("Vul in hoe Kluskat je mag noemen."));
        }
        else if (naam.Length > MaxNaamLengte)
        {
            fouten.Add(ValidationMessage.Error($"Een naam van hoogstens {MaxNaamLengte} tekens, graag."));
        }

        if (fouten.Count > 0)
        {
            return Result.WithMessages<Gebruiker>(fouten);
        }

        var gebruiker = await gebruikers.LadenAsync(huishouden.Gebruiker, cancellationToken);
        if (!gebruiker.IsValid)
        {
            return gebruiker;
        }

        var bijgewerkt = gebruiker.Value with { Naam = naam, Dier = command.Dier };
        await gebruikers.OpslaanAsync(bijgewerkt, cancellationToken);
        logger.LogInformation("Account {GebruikerId} koos een {Dier}.", bijgewerkt.Id, bijgewerkt.Dier);
        return bijgewerkt;
    }
}
