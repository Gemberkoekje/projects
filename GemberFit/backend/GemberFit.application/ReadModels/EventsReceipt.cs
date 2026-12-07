namespace GemberFit.application.ReadModels;

/// <summary>What <c>POST /api/events</c> stored; a 200 tells the phone to drop them from its queue (PLAN.md D43).</summary>
public sealed record EventsReceipt
{
    /// <summary>Session logs stored.</summary>
    public int Sessions { get; init; }

    /// <summary>"Ik voel me weer goed" events stored.</summary>
    public int FeelFines { get; init; }

    /// <summary>Today's plan after the events, so the phone knows whether to fetch it; 0 when it could not be made.</summary>
    public int PlanVersion { get; init; }
}
