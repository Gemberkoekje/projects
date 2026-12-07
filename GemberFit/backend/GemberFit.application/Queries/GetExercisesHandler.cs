namespace GemberFit.application.Queries;

/// <summary>
/// Answers <see cref="GetExercises"/> from the library and the equipment in the profile (PLAN.md D46,
/// D50): which exercises the user can do, and per ladder the rung the planner starts from.
/// </summary>
public sealed class GetExercisesHandler(IProfileStore profiles, ExerciseLibrary library)
{
    private readonly IProfileStore profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
    private readonly ExerciseLibrary library = library ?? throw new ArgumentNullException(nameof(library));

    /// <summary>Handles the query.</summary>
    /// <param name="query">The query.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>Every exercise, by ladder and from easy to hard.</returns>
    public Task<ExerciseList> HandleAsync(GetExercises query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        return ListAsync(cancellationToken);
    }

    private async Task<ExerciseList> ListAsync(CancellationToken cancellationToken)
    {
        var gear = Gear.Of(await profiles.GetAsync(cancellationToken));
        var current = Enum.GetValues<Pattern>()
            .Where(pattern => pattern != Pattern.None)
            .Select(pattern => library.StartOf(pattern, gear).Id)
            .ToHashSet(StringComparer.Ordinal);

        return new ExerciseList
        {
            Exercises = library.All
                .OrderBy(exercise => exercise.Pattern)
                .ThenBy(exercise => exercise.Level)
                .Select(exercise => LibraryExercise.Of(exercise, gear, current.Contains(exercise.Id)))
                .ToArray(),
        };
    }
}
