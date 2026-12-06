using System.Text.Json.Serialization;

namespace GemberFit.Api.Contracts;

/// <summary>
/// A Health Connect record on the wire. <c>type</c> says which kind; times carry the record's own
/// zone offset, or the phone's offset at that moment when Health Connect has none.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HeartRateDto), "heartRate")]
[JsonDerivedType(typeof(RestingHeartRateDto), "restingHeartRate")]
[JsonDerivedType(typeof(HeartRateVariabilityDto), "heartRateVariability")]
[JsonDerivedType(typeof(SleepDto), "sleep")]
[JsonDerivedType(typeof(ExerciseDto), "exercise")]
public abstract record RecordDto
{
    /// <summary>Health Connect's record id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The package name of the app that wrote it.</summary>
    public string Origin { get; init; } = string.Empty;

    /// <summary>The record as the backend keeps it.</summary>
    /// <returns>The record.</returns>
    public abstract HealthRecord ToRecord();
}

/// <summary>A series of heart-rate samples.</summary>
public sealed record HeartRateDto : RecordDto
{
    /// <summary>When the series starts.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>When the series ends.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>The samples.</summary>
    public IReadOnlyList<HeartRateSampleDto> Samples { get; init; } = [];

    /// <inheritdoc />
    public override HealthRecord ToRecord() => new HeartRate
    {
        Id = Id,
        Origin = Origin,
        Start = Start,
        End = End,
        Samples = (Samples ?? []).Select(sample => new HeartRateSample { Time = sample.Time, Bpm = sample.Bpm }).ToArray(),
    };
}

/// <summary>One heart-rate sample.</summary>
public sealed record HeartRateSampleDto
{
    /// <summary>When it was measured.</summary>
    public DateTimeOffset Time { get; init; }

    /// <summary>Beats per minute.</summary>
    public int Bpm { get; init; }
}

/// <summary>A resting heart rate: one measurement at one time.</summary>
public sealed record RestingHeartRateDto : RecordDto
{
    /// <summary>When it applies.</summary>
    public DateTimeOffset Time { get; init; }

    /// <summary>Beats per minute.</summary>
    public int Bpm { get; init; }

    /// <inheritdoc />
    public override HealthRecord ToRecord() => new RestingHeartRate { Id = Id, Origin = Origin, Start = Time, End = Time, Bpm = Bpm };
}

/// <summary>A heart-rate variability measurement.</summary>
public sealed record HeartRateVariabilityDto : RecordDto
{
    /// <summary>When it was measured.</summary>
    public DateTimeOffset Time { get; init; }

    /// <summary>RMSSD in milliseconds.</summary>
    public double RmssdMillis { get; init; }

    /// <inheritdoc />
    public override HealthRecord ToRecord() => new HeartRateVariability { Id = Id, Origin = Origin, Start = Time, End = Time, RmssdMillis = RmssdMillis };
}

/// <summary>A sleep session.</summary>
public sealed record SleepDto : RecordDto
{
    /// <summary>When the sleep starts.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>When it ends.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>The stages, possibly none.</summary>
    public IReadOnlyList<SleepStageDto> Stages { get; init; } = [];

    /// <inheritdoc />
    public override HealthRecord ToRecord() => new SleepSession
    {
        Id = Id,
        Origin = Origin,
        Start = Start,
        End = End,
        Stages = (Stages ?? []).Select(stage => new SleepStage { Start = stage.Start, End = stage.End, Stage = stage.Stage }).ToArray(),
    };
}

/// <summary>One sleep stage.</summary>
public sealed record SleepStageDto
{
    /// <summary>When it starts.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>When it ends.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>Health Connect's stage code.</summary>
    public int Stage { get; init; }
}

/// <summary>A workout logged on the band.</summary>
public sealed record ExerciseDto : RecordDto
{
    /// <summary>When it starts.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>When it ends.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>Health Connect's exercise type code.</summary>
    public int ExerciseType { get; init; }

    /// <summary>The title, if any.</summary>
    public string Title { get; init; } = string.Empty;

    /// <inheritdoc />
    public override HealthRecord ToRecord() => new ExerciseSession
    {
        Id = Id,
        Origin = Origin,
        Start = Start,
        End = End,
        ExerciseType = ExerciseType,
        Title = Title ?? string.Empty,
    };
}
