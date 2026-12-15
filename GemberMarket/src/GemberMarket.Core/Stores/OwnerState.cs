using GemberMarket.Core.Content;

namespace GemberMarket.Core.Stores;

/// <summary>A franchise owner during a scenario: their meters (BUILD_BRIEF §6.9).</summary>
internal sealed class OwnerState
{
    public OwnerState(OwnerEntry entry, PersonalityBalance personality)
    {
        Entry = entry;
        Personality = personality;
        Goodwill = entry.Goodwill;
        Credibility = entry.Credibility;
    }

    public OwnerEntry Entry { get; }

    public PersonalityBalance Personality { get; }

    public double Goodwill { get; set; }

    public double Credibility { get; set; }
}
