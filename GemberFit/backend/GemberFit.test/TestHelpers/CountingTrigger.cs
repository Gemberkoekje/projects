namespace GemberFit.test.TestHelpers;

/// <summary>An <see cref="IModelTrigger"/> that only counts the requests.</summary>
internal sealed class CountingTrigger : IModelTrigger
{
    public int Requests { get; private set; }

    public void Request() => Requests++;
}
