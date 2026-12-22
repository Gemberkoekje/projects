namespace GemberMarket.Presentation.World.Rules;

/// <summary>Where a size's map comes from.</summary>
internal enum SizeMap
{
    /// <summary>Not set.</summary>
    None = 0,

    /// <summary>The game's own maps, game/content/maps/.</summary>
    Game,

    /// <summary>Maps only the 3D world shows, game/world/maps/.</summary>
    Demo,
}
