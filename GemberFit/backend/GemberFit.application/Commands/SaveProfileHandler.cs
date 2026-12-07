namespace GemberFit.application.Commands;

/// <summary>
/// Stores the profile the app sends. A changed profile asks for a recompute, because the age sets
/// the maximum heart rate and the equipment the plan (D46); sending the same profile again changes
/// nothing.
/// </summary>
public sealed class SaveProfileHandler(IProfileStore profiles, IModelTrigger trigger, ILogger<SaveProfileHandler> logger)
{
    private readonly IProfileStore profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
    private readonly IModelTrigger trigger = trigger ?? throw new ArgumentNullException(nameof(trigger));
    private readonly ILogger<SaveProfileHandler> logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Handles the command.</summary>
    /// <param name="command">The profile.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The stored profile, or what is out of range.</returns>
    public Task<Result<Profile>> HandleAsync(SaveProfile command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return SaveAsync(command, cancellationToken);
    }

    private async Task<Result<Profile>> SaveAsync(SaveProfile command, CancellationToken cancellationToken)
    {
        var profile = new Profile
        {
            Age = command.Age,
            MaxHeartRateOverride = command.MaxHeartRateOverride,
            StrengthPerWeek = command.StrengthPerWeek,
            HasBand = command.HasBand,
            HasDoorAnchor = command.HasDoorAnchor,
            HasRing = command.HasRing,
            HasMat = command.HasMat,
        };

        var valid = profile.Validate();
        if (!valid.IsValid)
        {
            logger.LogWarning("Profile refused: {FirstError}", valid.Errors.First().Message);
            return Result.WithMessages<Profile>(valid.Messages);
        }

        if (await profiles.GetAsync(cancellationToken) == profile)
        {
            return profile;
        }

        var saved = await profiles.SaveAsync(profile, cancellationToken);
        if (!saved.IsValid)
        {
            return Result.WithMessages<Profile>(saved.Messages);
        }

        logger.LogInformation(
            "Profile changed: age {Age}, maximum heart rate {MaxHeartRateOverride}, {StrengthPerWeek} strength sessions a week, band {HasBand}, door anchor {HasDoorAnchor}, ring {HasRing}, mat {HasMat}",
            profile.Age,
            profile.MaxHeartRateOverride,
            profile.StrengthPerWeek,
            profile.HasBand,
            profile.HasDoorAnchor,
            profile.HasRing,
            profile.HasMat);
        trigger.Request();
        return profile;
    }
}
