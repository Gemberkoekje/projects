namespace GemberFit.application.Queries;

/// <summary>Every exercise of the library, for Oefeningen (PLAN.md D50, D51).</summary>
public sealed record GetExercises : IQuery<ExerciseList>
{
    /// <summary>The one query.</summary>
    public static readonly GetExercises All = new GetExercises();
}
