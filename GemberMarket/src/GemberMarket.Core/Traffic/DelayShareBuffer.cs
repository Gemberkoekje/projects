using System.Runtime.CompilerServices;

namespace GemberMarket.Core.Traffic;

/// <summary>Fixed storage for a <see cref="DelaySplit"/>'s shares, so a split never allocates.</summary>
[InlineArray(DelaySplit.Capacity)]
internal struct DelayShareBuffer
{
    private DelayShare element;
}
