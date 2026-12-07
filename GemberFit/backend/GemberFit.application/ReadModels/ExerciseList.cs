namespace GemberFit.application.ReadModels;

/// <summary>The answer to <c>GET /api/exercises</c> (PLAN.md D51): the whole library, for Oefeningen.</summary>
public sealed record ExerciseList
{
    /// <summary>Every exercise, by ladder (push, legs, pull, hinge, core, calves, cardio, cool-down) and from easy to hard.</summary>
    public IReadOnlyList<LibraryExercise> Exercises { get; init; } = [];
}
