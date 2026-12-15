namespace GemberMarket.Core.Visual;

/// <summary>What a vehicle is doing this frame, for the world to show (braking lights, queuing, open doors).</summary>
public enum VehicleMotion
{
    None = 0,
    Driving,
    Slowing,
    Queuing,
    Stopped,
    Unloading,
}
