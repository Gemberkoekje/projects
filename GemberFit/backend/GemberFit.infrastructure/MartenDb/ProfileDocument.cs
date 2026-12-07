namespace GemberFit.infrastructure.MartenDb;

/// <summary>The stored form of the <see cref="Profile"/>: a single document with a fixed id.</summary>
public sealed record ProfileDocument
{
    /// <summary>The id of the one profile.</summary>
    public const string TheId = "profile";

    /// <summary>Always <see cref="TheId"/>.</summary>
    public string Id { get; init; } = TheId;

    /// <summary>See <see cref="Profile.Age"/>.</summary>
    public int Age { get; init; }

    /// <summary>See <see cref="Profile.MaxHeartRateOverride"/>.</summary>
    public int MaxHeartRateOverride { get; init; }

    /// <summary>See <see cref="Profile.StrengthPerWeek"/>.</summary>
    public int StrengthPerWeek { get; init; }

    /// <summary>See <see cref="Profile.HasBand"/>.</summary>
    public bool HasBand { get; init; }

    /// <summary>See <see cref="Profile.HasDoorAnchor"/>.</summary>
    public bool HasDoorAnchor { get; init; }

    /// <summary>See <see cref="Profile.HasRing"/>.</summary>
    public bool HasRing { get; init; }

    /// <summary>See <see cref="Profile.HasMat"/>.</summary>
    public bool HasMat { get; init; }

    /// <summary>The stored form of a profile.</summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The document.</returns>
    public static ProfileDocument From(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return new ProfileDocument
        {
            Age = profile.Age,
            MaxHeartRateOverride = profile.MaxHeartRateOverride,
            StrengthPerWeek = profile.StrengthPerWeek,
            HasBand = profile.HasBand,
            HasDoorAnchor = profile.HasDoorAnchor,
            HasRing = profile.HasRing,
            HasMat = profile.HasMat,
        };
    }

    /// <summary>The profile this document holds.</summary>
    /// <returns>The profile.</returns>
    public Profile ToProfile() => new Profile
    {
        Age = Age,
        MaxHeartRateOverride = MaxHeartRateOverride,
        StrengthPerWeek = StrengthPerWeek,
        HasBand = HasBand,
        HasDoorAnchor = HasDoorAnchor,
        HasRing = HasRing,
        HasMat = HasMat,
    };
}
