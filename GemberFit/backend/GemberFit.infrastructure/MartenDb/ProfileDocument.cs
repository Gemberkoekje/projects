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
        };
    }

    /// <summary>The profile this document holds.</summary>
    /// <returns>The profile.</returns>
    public Profile ToProfile() => new Profile
    {
        Age = Age,
        MaxHeartRateOverride = MaxHeartRateOverride,
        StrengthPerWeek = StrengthPerWeek,
    };
}
