namespace GemberMarket.Core.Review;

/// <summary>A driver's meters and hours at the day's end.</summary>
/// <param name="Driver">The driver's id.</param>
/// <param name="Name">Their name.</param>
/// <param name="Fatigue">Fatigue, 0 to 100, after tonight's change.</param>
/// <param name="FatigueChange">Tonight's change.</param>
/// <param name="Trust">Trust, 0 to 100.</param>
/// <param name="ShiftHours">From the first loading to the last return; 0 on a day off.</param>
/// <param name="DrivingHours">Hours behind the wheel.</param>
public sealed record DriverMeters(string Driver, string Name, double Fatigue, double FatigueChange, double Trust, double ShiftHours, double DrivingHours);
