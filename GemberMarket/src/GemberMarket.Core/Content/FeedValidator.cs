using System.Globalization;
using GemberMarket.Core.Map;
using GemberMarket.Core.Visual;

namespace GemberMarket.Core.Content;

/// <summary>The checks on a scripted feed against its map: references, ranges, one-way streets and no jumps between moves.</summary>
internal sealed class FeedValidator
{
    private const double Tolerance = 1e-9;
    private const int MaximumCongestion = 3;
    private readonly FeedScript script;
    private readonly RoadMap map;
    private readonly string file;
    private readonly List<ContentProblem> problems = [];

    private FeedValidator(FeedScript script, RoadMap map, string file)
    {
        this.script = script;
        this.map = map;
        this.file = file;
    }

    /// <summary>Every problem in the script.</summary>
    public static List<ContentProblem> Validate(FeedScript script, RoadMap map, string file)
    {
        var validator = new FeedValidator(script, map, file);
        validator.Run();
        return validator.problems;
    }

    private void Run()
    {
        var expectedId = Path.GetFileNameWithoutExtension(file);
        if (!string.Equals(script.Id, expectedId, StringComparison.Ordinal))
        {
            Error("$.id", $"id '{script.Id}' doesn't match the file name '{expectedId}'");
        }

        if (!string.Equals(script.Map, map.Id, StringComparison.Ordinal))
        {
            Error("$.map", $"the script is for map '{script.Map}', not '{map.Id}'");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var v = 0; v < script.Vehicles.Count; v++)
        {
            var vehicle = script.Vehicles[v];
            var path = $"$.vehicles[{v}]";
            if (!ContentReader.IsValidId(vehicle.Id))
            {
                Error($"{path}.id", $"'{vehicle.Id}' is not a valid id");
            }

            if (!ids.Add(vehicle.Id))
            {
                Error($"{path}.id", $"id '{vehicle.Id}' is used twice");
            }

            if (string.IsNullOrWhiteSpace(vehicle.Name))
            {
                Error($"{path}.name", "name is empty");
            }

            if (string.IsNullOrWhiteSpace(vehicle.Livery))
            {
                Error($"{path}.livery", "livery is empty");
            }

            if (vehicle.Moves.Count == 0)
            {
                Error($"{path}.moves", "a vehicle needs at least one move");
            }

            for (var m = 0; m < vehicle.Moves.Count; m++)
            {
                CheckMove(vehicle.Moves, m, $"{path}.moves[{m}]");
            }
        }

        for (var i = 0; i < script.Traffic.Count; i++)
        {
            CheckTraffic(i);
        }

        if (script.Loop && script.Vehicles.Count == 0 && script.Traffic.Count == 0)
        {
            Error("$.loop", "an empty script can't loop");
        }
    }

    private void CheckMove(IReadOnlyList<FeedMove> moves, int m, string path)
    {
        var move = moves[m];
        if (move.From < 0 || move.From > 1)
        {
            Error($"{path}.from", "a fraction runs from 0 to 1");
        }

        if (move.To < 0 || move.To > 1)
        {
            Error($"{path}.to", "a fraction runs from 0 to 1");
        }

        if (!(move.Seconds > 0))
        {
            Error($"{path}.seconds", "a move takes more than 0 seconds");
        }

        if (move.Motion == VehicleMotion.None)
        {
            Error($"{path}.motion", "motion is not set");
        }

        var standing = Math.Abs(move.To - move.From) < Tolerance;
        if (move.DoorsOpen && !standing)
        {
            Error($"{path}.doorsOpen", "doors open only while standing still (from equals to)");
        }

        if (!map.TryGetSegment(move.Segment, out var segment))
        {
            Error($"{path}.segment", $"map '{map.Id}' has no segment '{move.Segment}'");
            return;
        }

        var road = map.Segment(segment);
        if (move.Lane < 0 || move.Lane >= road.LanesPerDirection)
        {
            Error($"{path}.lane", $"segment '{road.Id}' has {road.LanesPerDirection} lane(s) each way");
        }

        if (road.OneWay && !standing && move.To < move.From)
        {
            Error($"{path}.to", $"segment '{road.Id}' is one-way from '{road.From}' to '{road.To}'");
        }

        if (m > 0 && map.TryGetSegment(moves[m - 1].Segment, out var previousSegment))
        {
            CheckJoin(moves[m - 1], previousSegment, move, segment, path);
        }
    }

    // A move starts where the one before ended: at the same fraction of the same segment, or at the
    // node where the previous segment was left.
    private void CheckJoin(FeedMove previous, int previousSegment, FeedMove move, int segment, string path)
    {
        if (previousSegment == segment)
        {
            if (Math.Abs(previous.To - move.From) > Tolerance)
            {
                Error($"{path}.from", $"the move before ended at {previous.To.ToString(CultureInfo.InvariantCulture)}, so this one starts there");
            }

            return;
        }

        if (!TryEndNode(previousSegment, previous.To, out var leftAt))
        {
            Error($"{path}.segment", $"the move before ended part-way along '{previous.Segment}', so this one stays on it");
            return;
        }

        if (!TryEndNode(segment, move.From, out var enteredAt))
        {
            Error($"{path}.from", "a move onto a new segment starts at one of its ends (0 or 1)");
            return;
        }

        if (leftAt != enteredAt)
        {
            Error($"{path}.segment", $"'{move.Segment}' doesn't start where '{previous.Segment}' was left");
        }
    }

    private bool TryEndNode(int segment, double fraction, out int node)
    {
        node = -1;
        if (Math.Abs(fraction) < Tolerance)
        {
            node = map.SegmentFrom(segment);
        }
        else if (Math.Abs(fraction - 1) < Tolerance)
        {
            node = map.SegmentTo(segment);
        }

        return node >= 0;
    }

    private void CheckTraffic(int i)
    {
        var traffic = script.Traffic[i];
        var path = $"$.traffic[{i}]";
        if (!map.TryGetSegment(traffic.Segment, out _))
        {
            Error($"{path}.segment", $"map '{map.Id}' has no segment '{traffic.Segment}'");
        }

        if (traffic.End.Seconds <= traffic.Start.Seconds)
        {
            Error($"{path}.end", "end comes after start (a feed's traffic doesn't run past midnight)");
        }

        if (traffic.Density < 0 || traffic.Density > 1)
        {
            Error($"{path}.density", "density runs from 0 to 1");
        }

        if (!(traffic.SpeedFactor > 0) || traffic.SpeedFactor > 1)
        {
            Error($"{path}.speedFactor", "the speed factor is above 0, up to 1");
        }

        if (traffic.Congestion < 0 || traffic.Congestion > MaximumCongestion)
        {
            Error($"{path}.congestion", $"congestion runs from 0 to {MaximumCongestion}");
        }

        for (var j = 0; j < i; j++)
        {
            var other = script.Traffic[j];
            if (string.Equals(other.Segment, traffic.Segment, StringComparison.Ordinal)
                && traffic.Start.Seconds < other.End.Seconds
                && other.Start.Seconds < traffic.End.Seconds)
            {
                Error($"{path}.start", $"overlaps traffic[{j}] on the same segment");
            }
        }
    }

    private void Error(string path, string message) =>
        problems.Add(new ContentProblem(ProblemSeverity.Error, file, path, message));
}
