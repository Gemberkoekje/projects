using GemberMarket.Core.Causes;

namespace GemberMarket.Core.Review;

/// <summary>A cause in a failure's chain: depth 1 is the failure's own cause, depth 2 what that came from.</summary>
/// <param name="Depth">1 or 2.</param>
/// <param name="Cause">The cause.</param>
public sealed record CauseStep(int Depth, Cause Cause);
