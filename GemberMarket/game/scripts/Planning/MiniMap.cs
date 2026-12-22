using GemberMarket.Core.Map;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>The whole region, small, with a frame round the part the map shows. A click or drag moves the map there; the wheel zooms the map as usual.</summary>
public partial class MiniMap : Control
{
    private const float Wide = 300;
    private readonly RegionArt art;
    private readonly RoadMap map;
    private readonly RegionBackdrop backdrop;
    private Rect2 shown;

    /// <summary>A small map.</summary>
    /// <param name="shared">The region, worked out for drawing.</param>
    /// <param name="roadMap">The map in play.</param>
    /// <param name="texts">The view's texts.</param>
    public MiniMap(RegionArt shared, RoadMap roadMap, UiText texts)
    {
        ArgumentNullException.ThrowIfNull(shared);
        art = shared;
        map = roadMap;
        backdrop = new RegionBackdrop(shared, texts, true);
        AddChild(backdrop);
        CustomMinimumSize = new Vector2(Wide, Wide * art.Region.Size.Y / art.Region.Size.X);
        Size = CustomMinimumSize;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Pass;
        backdrop.Show(View);
    }

    /// <summary>The player picked a point of the region, in metres.</summary>
    public event Action<Vector2>? Picked;

    private MapView View
    {
        get
        {
            var scale = Wide / art.Region.Size.X;
            return new MapView(scale, -art.Region.Position * scale);
        }
    }

    /// <summary>Moves the frame.</summary>
    /// <param name="metres">The part of the region the map shows.</param>
    public void Show(Rect2 metres)
    {
        shown = metres;
        QueueRedraw();
    }

    /// <inheritdoc />
    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } or InputEventMouseMotion { ButtonMask: MouseButtonMask.Left })
        {
            Picked?.Invoke(View.ToMap(((InputEventMouse)@event).Position));
            AcceptEvent();
        }
    }

    /// <inheritdoc />
    public override void _Draw()
    {
        foreach (var area in map.File.Areas.Where(a => a.Kind != AreaKind.Water))
        {
            DrawColoredPolygon(View.ToScreen(MapView.Metres(area.Polygon)), PlanMap.AreaColour(area.Kind));
        }

        for (var s = 0; s < map.SegmentCount; s++)
        {
            if (map.Segment(s).RoadType is RoadType.Motorway or RoadType.MainRoad)
            {
                DrawPolyline(View.ToScreen(MapView.Metres(map.CentreLine(s).ToArray())), PlanMap.RoadColour(map.Segment(s).RoadType), 1.5f, true);
            }
        }

        DrawRect(View.ToScreen(shown).Intersection(new Rect2(Vector2.Zero, Size).Grow(-2)), Palette.Green, false, 2);
        DrawRect(new Rect2(Vector2.Zero, Size).Grow(-1), Palette.Green, false, 2);
    }
}
