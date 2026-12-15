using GemberMarket.Core.Staff;

namespace GemberMarket.Core.Traffic;

/// <summary>A bulletin as one station airs it at one time (BUILD_BRIEF §6.4).</summary>
/// <param name="Time">Game seconds when it airs.</param>
/// <param name="Station">The station.</param>
/// <param name="IsAdvisory">True when it includes the hourly advisory, which lists everything going on.</param>
/// <param name="Items">What it reports.</param>
/// <param name="Text">The bulletin as the feed shows it.</param>
public sealed record RadioBulletin(int Time, RadioStation Station, bool IsAdvisory, IReadOnlyList<RadioItem> Items, string Text);
