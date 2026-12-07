using GemberFit.core.Model;

namespace GemberFit.core.Planning;

/// <summary>
/// The equipment the user has (PLAN.md D46), switched on in Instellingen. Furniture (a chair, the
/// counter, a wall, a table) is always there; a band, a door anchor, a fitness ring and a mat only
/// once switched on.
/// </summary>
public sealed record Gear
{
    /// <summary>No equipment switched on: the default until the user says otherwise.</summary>
    public static readonly Gear Nothing = new Gear();

    /// <summary>Every piece of equipment.</summary>
    public static readonly Gear All = new Gear { Band = true, DoorAnchor = true, Ring = true, Mat = true };

    /// <summary>True when the user has a resistance band.</summary>
    public bool Band { get; init; }

    /// <summary>True when the user has a door anchor for the band.</summary>
    public bool DoorAnchor { get; init; }

    /// <summary>True when the user has a fitness ring that can be pulled apart.</summary>
    public bool Ring { get; init; }

    /// <summary>True when the user has an exercise mat.</summary>
    public bool Mat { get; init; }

    /// <summary>The gear in a profile.</summary>
    /// <param name="profile">The profile from Instellingen.</param>
    /// <returns>The gear.</returns>
    public static Gear Of(Profile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        return new Gear { Band = profile.HasBand, DoorAnchor = profile.HasDoorAnchor, Ring = profile.HasRing, Mat = profile.HasMat };
    }

    /// <summary>Whether an exercise needs equipment that can be switched off.</summary>
    /// <param name="equipment">What the exercise needs.</param>
    /// <returns>True for a band, a band in a door anchor, a fitness ring or a mat.</returns>
    public static bool IsSwitchable(Equipment equipment)
        => equipment is Equipment.Band or Equipment.BandWithDoorAnchor or Equipment.Ring or Equipment.Mat;

    /// <summary>Whether an exercise's equipment is there.</summary>
    /// <param name="equipment">What the exercise needs.</param>
    /// <returns>True when the user can do it.</returns>
    public bool Has(Equipment equipment) => equipment switch
    {
        Equipment.None => false,
        Equipment.Band => Band,
        Equipment.BandWithDoorAnchor => Band && DoorAnchor,
        Equipment.Ring => Ring,
        Equipment.Mat => Mat,
        _ => true,
    };
}
