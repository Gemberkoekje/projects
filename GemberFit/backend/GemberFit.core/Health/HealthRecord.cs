namespace GemberFit.core.Health;

/// <summary>
/// A record read from Health Connect, kept as it arrived: cleaning happens in the model, never on
/// the way in. The id is Health Connect's own record id, so a record uploaded twice is kept once.
/// </summary>
public abstract record HealthRecord
{
    /// <summary>Health Connect's record id.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>The package name of the app that wrote the record (its data origin).</summary>
    public string Origin { get; init; } = string.Empty;

    /// <summary>When the record starts, with the record's own zone offset.</summary>
    public DateTimeOffset Start { get; init; }

    /// <summary>When the record ends; the same as <see cref="Start"/> for a single measurement.</summary>
    public DateTimeOffset End { get; init; }

    /// <summary>When the backend received this version of the record.</summary>
    public DateTimeOffset ReceivedOn { get; init; }

    /// <summary>The kind of record.</summary>
    public abstract RecordType Type { get; }

    /// <summary>
    /// Checks the record's shape. Its values (a heart rate of 250, a sample outside the record's
    /// time) are kept: judging them is the model's job, and refusing them would stall the sync.
    /// </summary>
    /// <returns>OK, or what is wrong with the shape.</returns>
    public Result Validate()
    {
        var messages = new List<IValidationMessage>();
        if (string.IsNullOrWhiteSpace(Id))
        {
            messages.Add(ValidationMessage.Error($"A {Type} record has no id.", nameof(Id)));
        }

        if (string.IsNullOrWhiteSpace(Origin))
        {
            messages.Add(ValidationMessage.Error($"{Type} record '{Id}' has no origin.", nameof(Origin)));
        }

        if (End < Start)
        {
            messages.Add(ValidationMessage.Error($"{Type} record '{Id}' ends before it starts.", nameof(End)));
        }

        return Result.WithMessages(messages);
    }
}
