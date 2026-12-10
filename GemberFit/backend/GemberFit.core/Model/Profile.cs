namespace GemberFit.core.Model;

/// <summary>What Instellingen knows about the user, sent by the app (PLAN.md D30, D46).</summary>
public sealed record Profile
{
    /// <summary>The youngest age the app accepts.</summary>
    public const int MinAge = 10;

    /// <summary>The oldest age the app accepts.</summary>
    public const int MaxAge = 100;

    /// <summary>The lowest maximum heart rate the app accepts as an override.</summary>
    public const int MinMaxHeartRate = 120;

    /// <summary>The highest maximum heart rate the app accepts as an override.</summary>
    public const int MaxMaxHeartRate = 230;

    /// <summary>The most strength sessions a week the app offers.</summary>
    public const int MaxStrengthPerWeek = 7;

    /// <summary>Strength sessions per week until the app sends a profile (PLAN.md D56).</summary>
    public const int DefaultStrengthPerWeek = 3;

    /// <summary>A profile with nothing entered yet.</summary>
    public static readonly Profile Empty = new Profile();

    /// <summary>The age in years; 0 when not entered.</summary>
    public int Age { get; init; }

    /// <summary>The maximum heart rate the user entered; 0 when it is estimated from the age.</summary>
    public int MaxHeartRateOverride { get; init; }

    /// <summary>Strength sessions per week.</summary>
    public int StrengthPerWeek { get; init; }

    /// <summary>True when the user has a resistance band (D46).</summary>
    public bool HasBand { get; init; }

    /// <summary>True when the user has a door anchor for the band (D46).</summary>
    public bool HasDoorAnchor { get; init; }

    /// <summary>True when the user has a fitness ring that can be pulled apart (D46).</summary>
    public bool HasRing { get; init; }

    /// <summary>True when the user has an exercise mat (D46).</summary>
    public bool HasMat { get; init; }

    /// <summary>Checks the values against the ranges the app offers.</summary>
    /// <returns>OK, or what is out of range.</returns>
    public Result Validate()
    {
        var messages = new List<IValidationMessage>();
        if (Age != 0 && (Age < MinAge || Age > MaxAge))
        {
            messages.Add(ValidationMessage.Error($"An age is 0 (not entered) or {MinAge}–{MaxAge}, not {Age}.", nameof(Age)));
        }

        if (MaxHeartRateOverride != 0 && (MaxHeartRateOverride < MinMaxHeartRate || MaxHeartRateOverride > MaxMaxHeartRate))
        {
            messages.Add(ValidationMessage.Error(
                $"A maximum heart rate is 0 (estimated) or {MinMaxHeartRate}–{MaxMaxHeartRate}, not {MaxHeartRateOverride}.",
                nameof(MaxHeartRateOverride)));
        }

        if (StrengthPerWeek < 0 || StrengthPerWeek > MaxStrengthPerWeek)
        {
            messages.Add(ValidationMessage.Error($"Strength sessions per week are 0–{MaxStrengthPerWeek}, not {StrengthPerWeek}.", nameof(StrengthPerWeek)));
        }

        return Result.WithMessages(messages);
    }
}
