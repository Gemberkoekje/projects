using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>The planning view (Track S, BUILD_BRIEF §8.1): the flat map, the timeline and the day report. Built in S3.</summary>
public partial class PlanningRoot : Control
{
    /// <summary>The command line, set before the view enters the tree.</summary>
    public CommandLine Options { get; set; } = CommandLine.Parse([]);
}
