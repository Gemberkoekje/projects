namespace GemberFit.core.Training;

/// <summary>"Ik voel me weer goed": ends the rest after an unwell stop (PLAN.md D41).</summary>
public sealed record FeelFine
{
    /// <summary>The phone's id for this event.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>When it was tapped.</summary>
    public DateTimeOffset At { get; init; }

    /// <summary>When the backend received it; set by the backend.</summary>
    public DateTimeOffset ReceivedOn { get; init; }

    /// <summary>Checks the event as it arrived.</summary>
    /// <returns>OK, or what is wrong.</returns>
    public Result Validate()
    {
        var messages = new List<IValidationMessage>();
        if (string.IsNullOrWhiteSpace(Id) || Id.Length > SessionLog.MaxIdLength)
        {
            messages.Add(ValidationMessage.Error($"A feel-fine event needs an id of 1 to {SessionLog.MaxIdLength} characters.", nameof(Id)));
        }

        if (At == default)
        {
            messages.Add(ValidationMessage.Error("A feel-fine event needs the time it was tapped.", nameof(At)));
        }

        return Result.WithMessages(messages);
    }
}
