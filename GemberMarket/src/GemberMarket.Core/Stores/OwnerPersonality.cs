namespace GemberMarket.Core.Stores;

/// <summary>How a franchise owner orders and reacts (BUILD_BRIEF §6.9); the numbers are in <c>balance.json</c>.</summary>
public enum OwnerPersonality
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>Escalates every late delivery: goodwill drops faster.</summary>
    Complainer,

    /// <summary>Orders far too much, ignores the room it takes, and blames the chain for the waste.</summary>
    OverOrderer,

    /// <summary>The city-centre owner who keeps asking for night deliveries (messages only in the MVP).</summary>
    NightDeliveries,

    /// <summary>Takes setbacks lightly: goodwill drops slower.</summary>
    EasyGoing,
}
