namespace GpuStick.Core.Line;

/// <summary>What a job does when the user has the GPU.</summary>
public enum RunMode
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Don't start, and tell the session to ask the user.</summary>
    Ask = 1,

    /// <summary>The session has asked: stay in line until the user lets it run.</summary>
    Wait = 2,

    /// <summary>The user said yes in the chat: only wait for other sessions.</summary>
    UserOk = 3,
}
