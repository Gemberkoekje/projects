using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GemberFit.core.Planning;

/// <summary>
/// The exercise library (PLAN.md D39): seed data in <c>exercises.json</c>, embedded in this assembly
/// and read once. The code owns it, so it is not stored in PostgreSQL. Easier and harder follow from
/// the order on each ladder.
/// </summary>
public sealed class ExerciseLibrary
{
    /// <summary>The name of the embedded <c>exercises.json</c>.</summary>
    public const string ResourceName = "GemberFit.core.Planning.exercises.json";

    private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly Lazy<ExerciseLibrary> Embedded = new Lazy<ExerciseLibrary>(LoadEmbedded);

    private readonly Dictionary<string, Exercise> byId;

    private ExerciseLibrary(IReadOnlyList<Exercise> exercises)
    {
        All = exercises;
        byId = exercises
            .GroupBy(exercise => exercise.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);
    }

    /// <summary>The embedded library; a broken <c>exercises.json</c> throws, which the specs catch first.</summary>
    public static ExerciseLibrary Default => Embedded.Value;

    /// <summary>Every exercise, in file order.</summary>
    public IReadOnlyList<Exercise> All { get; }

    /// <summary>Reads a library from JSON and checks it.</summary>
    /// <param name="json">The text of an <c>exercises.json</c>.</param>
    /// <returns>The library, or what is wrong with it.</returns>
    public static Result<ExerciseLibrary> Parse(string json)
    {
        LibraryFile file;
        try
        {
            file = JsonSerializer.Deserialize<LibraryFile>(json ?? string.Empty, Json);
        }
        catch (JsonException ex)
        {
            return Result.WithMessages<ExerciseLibrary>(ValidationMessage.Error($"The library can't be read: {ex.Message}"));
        }

        var library = new ExerciseLibrary(file?.Exercises ?? []);
        var check = library.Validate();
        if (!check.IsValid)
        {
            return Result.WithMessages<ExerciseLibrary>(check.Messages);
        }

        return library;
    }

    /// <summary>Finds an exercise by its id.</summary>
    /// <param name="id">The id, such as <c>push-wall</c>.</param>
    /// <param name="exercise">The exercise, when there is one.</param>
    /// <returns>True when the library has it.</returns>
    public bool TryGet(string id, out Exercise exercise) => byId.TryGetValue(id ?? string.Empty, out exercise);

    /// <summary>The exercises of one ladder, easiest first.</summary>
    /// <param name="pattern">The ladder.</param>
    /// <returns>The exercises; none for <see cref="Pattern.None"/>.</returns>
    public IReadOnlyList<Exercise> Ladder(Pattern pattern)
        => All.Where(exercise => exercise.Pattern == pattern).OrderBy(exercise => exercise.Level).ToArray();

    /// <summary>
    /// The rung a ladder starts at (D39) with the user's equipment (D46): the rung marked
    /// <see cref="Exercise.Start"/>, or when that needs equipment the user lacks, the nearest rung
    /// below it they can do, else the nearest above it.
    /// </summary>
    /// <param name="pattern">The ladder.</param>
    /// <param name="gear">The user's equipment.</param>
    /// <returns>The exercise; every ladder has a rung that needs no equipment (checked by <see cref="Validate"/>).</returns>
    public Exercise StartOf(Pattern pattern, Gear gear)
    {
        ArgumentNullException.ThrowIfNull(gear);

        var ladder = Ladder(pattern);
        var start = ladder.First(exercise => exercise.Start);
        return gear.Has(start.Equipment)
            ? start
            : ladder.LastOrDefault(rung => rung.Level < start.Level && gear.Has(rung.Equipment))
              ?? ladder.First(rung => rung.Level > start.Level && gear.Has(rung.Equipment));
    }

    /// <summary>The easier version of an exercise: the nearest rung down that the user can do (D38, D46).</summary>
    /// <param name="exercise">An exercise of this library.</param>
    /// <param name="gear">The user's equipment.</param>
    /// <returns>That rung, or the exercise itself when there is none below it.</returns>
    public Exercise Easier(Exercise exercise, Gear gear)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(gear);

        return Ladder(exercise.Pattern).LastOrDefault(rung => rung.Level < exercise.Level && gear.Has(rung.Equipment)) ?? exercise;
    }

    /// <summary>Checks the rules of the brief and of D38/D39.</summary>
    /// <returns>OK, or every rule that is broken.</returns>
    public Result Validate()
    {
        var messages = new List<IValidationMessage>();
        foreach (var duplicate in All.GroupBy(exercise => exercise.Id, StringComparer.Ordinal).Where(group => group.Count() > 1))
        {
            messages.Add(ValidationMessage.Error($"The id '{duplicate.Key}' is used {duplicate.Count()} times.", nameof(Exercise.Id)));
        }

        foreach (var exercise in All)
        {
            messages.AddRange(Check(exercise));
        }

        foreach (var pattern in Enum.GetValues<Pattern>().Where(pattern => pattern != Pattern.None))
        {
            messages.AddRange(CheckLadder(pattern));
        }

        return Result.WithMessages(messages);
    }

    private static IEnumerable<IValidationMessage> Check(Exercise exercise)
    {
        var id = exercise.Id;
        if (!IsKebabCase(id))
        {
            yield return ValidationMessage.Error($"The id '{id}' is not lower-case words joined by hyphens.", nameof(Exercise.Id));
        }

        if (string.IsNullOrWhiteSpace(exercise.Name) || string.IsNullOrWhiteSpace(exercise.How) || string.IsNullOrWhiteSpace(exercise.Where))
        {
            yield return ValidationMessage.Error($"'{id}' needs a name, an instruction and a place.", nameof(Exercise.Name));
        }

        foreach (var message in CheckTexts(exercise))
        {
            yield return message;
        }

        if (exercise.Pattern == Pattern.None || exercise.Metric == Metric.None || exercise.Position == Position.None || exercise.Equipment == Equipment.None)
        {
            yield return ValidationMessage.Error($"'{id}' needs a pattern, a metric, a position and equipment.", nameof(Exercise.Pattern));
        }

        if (exercise.Min < 1 || exercise.Max < exercise.Min)
        {
            yield return ValidationMessage.Error($"'{id}' has the range {exercise.Min}–{exercise.Max}; it needs 1 ≤ min ≤ max.", nameof(Exercise.Min));
        }

        var timed = exercise.Metric == Metric.Seconds;
        if (timed ? exercise.SecondsPerRep != 0 : exercise.SecondsPerRep < 1)
        {
            yield return ValidationMessage.Error(
                $"'{id}' has {exercise.SecondsPerRep} seconds per repetition; that is 0 for seconds and at least 1 for repetitions.",
                nameof(Exercise.SecondsPerRep));
        }

        var lying = exercise.Position == Position.Bed;
        if (lying == string.IsNullOrWhiteSpace(exercise.WhereOnMat))
        {
            yield return ValidationMessage.Error(
                lying ? $"'{id}' is done lying down, so it needs a place on the mat." : $"'{id}' is not done lying down, so it has no place on the mat.",
                nameof(Exercise.WhereOnMat));
        }

        if ((exercise.Position == Position.Floor) != (exercise.Equipment == Equipment.Mat))
        {
            yield return ValidationMessage.Error($"'{id}': the floor and the mat go together (D46).", nameof(Exercise.Position));
        }
    }

    /// <summary>D47: a starting position, 2 to 4 steps and 1 or 2 things to watch, none of them blank.</summary>
    private static IEnumerable<IValidationMessage> CheckTexts(Exercise exercise)
    {
        var id = exercise.Id;
        if (string.IsNullOrWhiteSpace(exercise.Setup))
        {
            yield return ValidationMessage.Error($"'{id}' needs a starting position.", nameof(Exercise.Setup));
        }

        var steps = exercise.Steps ?? [];
        if (steps.Count is < 2 or > 4 || steps.Any(string.IsNullOrWhiteSpace))
        {
            yield return ValidationMessage.Error($"'{id}' has {steps.Count} steps; it needs 2 to 4, none blank.", nameof(Exercise.Steps));
        }

        var watch = exercise.Watch ?? [];
        if (watch.Count is < 1 or > 2 || watch.Any(string.IsNullOrWhiteSpace))
        {
            yield return ValidationMessage.Error($"'{id}' has {watch.Count} things to watch; it needs 1 or 2, none blank.", nameof(Exercise.Watch));
        }
    }

    private IEnumerable<IValidationMessage> CheckLadder(Pattern pattern)
    {
        var ladder = Ladder(pattern);
        if (ladder.Count == 0)
        {
            yield return ValidationMessage.Error($"There is no {pattern} ladder.", nameof(Exercise.Pattern));
            yield break;
        }

        if (!ladder.Select(exercise => exercise.Level).SequenceEqual(Enumerable.Range(1, ladder.Count)))
        {
            yield return ValidationMessage.Error($"The {pattern} ladder's levels are not 1 to {ladder.Count}.", nameof(Exercise.Level));
        }

        var starts = ladder.Count(exercise => exercise.Start);
        if (starts != 1)
        {
            yield return ValidationMessage.Error($"The {pattern} ladder has {starts} starting rungs instead of one.", nameof(Exercise.Start));
        }

        if (ladder.All(exercise => Gear.IsSwitchable(exercise.Equipment)))
        {
            yield return ValidationMessage.Error($"Every rung of the {pattern} ladder needs equipment; one needs none (D46).", nameof(Exercise.Equipment));
        }
    }

    private static bool IsKebabCase(string id)
        => !string.IsNullOrEmpty(id)
        && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
        && !id.StartsWith('-')
        && !id.EndsWith('-')
        && !id.Contains("--", StringComparison.Ordinal);

    private static ExerciseLibrary LoadEmbedded()
    {
        using var stream = typeof(ExerciseLibrary).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The resource {ResourceName} is missing from the build.");
        using var reader = new StreamReader(stream);
        var library = Parse(reader.ReadToEnd());
        return library.IsValid
            ? library.Value
            : throw new InvalidOperationException($"{ResourceName} is broken: {library.Errors.First().Message}");
    }

    /// <summary>The shape of <c>exercises.json</c>.</summary>
    private sealed record LibraryFile
    {
        /// <summary>Every exercise.</summary>
        public IReadOnlyList<Exercise> Exercises { get; init; } = [];
    }
}
