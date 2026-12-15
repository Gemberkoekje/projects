using System.Text.Json.Serialization;

namespace GemberMarket.Presentation.World.Rules;

/// <summary>A range written in the kit's JSON as [min, max].</summary>
/// <param name="Min">The smallest value.</param>
/// <param name="Max">The largest value.</param>
[JsonConverter(typeof(ValueRangeJsonConverter))]
internal readonly record struct ValueRange(double Min, double Max)
{
    /// <summary>Whether the range is the right way round and within the bounds given.</summary>
    public bool IsValid(double lowest, double highest) => Min <= Max && Min >= lowest && Max <= highest;
}
