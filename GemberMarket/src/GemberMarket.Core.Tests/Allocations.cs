namespace GemberMarket.Core.Tests;

/// <summary>Checks that code allocates nothing on the managed heap, for the "does not allocate" tests.</summary>
internal static class Allocations
{
    private const int Attempts = 3;

    /// <summary>
    /// Runs the body once to warm it up, then measures it up to three times and passes as soon as one run allocates
    /// nothing on this thread. The runtime itself now and then allocates a little on the thread while the body runs
    /// (recompiling a hot method part-way through a loop, for one), which made a single measurement flaky on CI. An
    /// allocation in the code under test happens on every run, so it still fails.
    /// </summary>
    /// <param name="body">The code to measure, typically a loop of calls.</param>
    public static void AssertNone(Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        body();
        var least = long.MaxValue;
        for (var attempt = 0; attempt < Attempts && least > 0; attempt++)
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            body();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.Equal(0, least);
    }
}
