using System.Diagnostics.CodeAnalysis;
using GemberMarket.Core.Map;

namespace GemberMarket.Core.Content;

/// <summary>Loads and checks <see cref="TrafficContent"/> against the map it will run on.</summary>
public static class TrafficContentLoader
{
    /// <summary>roadTypes.json.</summary>
    public const string RoadTypesPath = "roadTypes.json";

    /// <summary>balance.json.</summary>
    public const string BalancePath = "balance.json";

    /// <summary>drivers.json.</summary>
    public const string DriversPath = "drivers.json";

    /// <summary>vehicleTypes.json.</summary>
    public const string VehicleTypesPath = "vehicleTypes.json";

    /// <summary>text/driverNotes.json.</summary>
    public const string DriverNotesPath = "text/driverNotes.json";

    /// <summary>text/radio.json.</summary>
    public const string RadioPath = "text/radio.json";

    /// <summary>Loads the traffic content and checks it.</summary>
    /// <param name="source">The content folder.</param>
    /// <param name="map">The map the content must fit (curve overrides, street names).</param>
    /// <returns>The content.</returns>
    /// <exception cref="ContentLoadException">When a file is missing, malformed or fails a check.</exception>
    public static TrafficContent Load(IContentSource source, RoadMap map)
    {
        var problems = new List<ContentProblem>();
        if (!TryRead(source, problems, out var content))
        {
            throw new ContentLoadException(ContentReader.Sorted(problems));
        }

        problems.AddRange(TrafficContentValidator.Validate(content, map));
        ContentReader.ThrowOnErrors(ContentReader.Sorted(problems));
        return content;
    }

    /// <summary>Checks the traffic content without throwing.</summary>
    /// <param name="source">The content folder.</param>
    /// <param name="map">The map the content must fit.</param>
    /// <returns>Every problem found, errors first.</returns>
    public static IReadOnlyList<ContentProblem> Check(IContentSource source, RoadMap map)
    {
        var problems = new List<ContentProblem>();
        if (TryRead(source, problems, out var content))
        {
            problems.AddRange(TrafficContentValidator.Validate(content, map));
        }

        return ContentReader.Sorted(problems);
    }

    private static bool TryRead(IContentSource source, List<ContentProblem> problems, [MaybeNullWhen(false)] out TrafficContent content)
    {
        ArgumentNullException.ThrowIfNull(source);
        content = null;

        // Parse every file before giving up, so one run reports the problems in all of them.
        ContentReader.TryParse<RoadTypesFile>(source, RoadTypesPath, problems, out var roadTypes);
        ContentReader.TryParse<BalanceFile>(source, BalancePath, problems, out var balance);
        ContentReader.TryParse<DriversFile>(source, DriversPath, problems, out var drivers);
        ContentReader.TryParse<VehicleTypesFile>(source, VehicleTypesPath, problems, out var vehicleTypes);
        ContentReader.TryParse<DriverNotesFile>(source, DriverNotesPath, problems, out var notes);
        ContentReader.TryParse<RadioTextsFile>(source, RadioPath, problems, out var radio);
        if (roadTypes is null || balance is null || drivers is null || vehicleTypes is null || notes is null || radio is null)
        {
            return false;
        }

        content = new TrafficContent
        {
            RoadTypes = roadTypes,
            Balance = balance,
            Drivers = drivers,
            VehicleTypes = vehicleTypes,
            DriverNotes = notes,
            Radio = radio,
        };
        return true;
    }
}
