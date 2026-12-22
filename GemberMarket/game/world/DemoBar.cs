using GemberMarket.Presentation.Planning;
using GemberMarket.Presentation.World.Rules;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The buttons over the 3D world's demo: a row to choose a place, from small to large and then those on the tour, one
/// for the stretches of country between them, and one to choose a view. The number keys choose a place too, and the left and right arrows step
/// through the views.
/// </summary>
public partial class DemoBar : CanvasLayer
{
    // The keys 1 to 9.
    private const int NumberKeys = 9;

    private readonly HFlowContainer sizeRow = new();
    private readonly HFlowContainer countryRow = new();
    private readonly HFlowContainer viewRow = new();
    private readonly Label message = new();
    private readonly List<Button> sizeButtons = [];
    private readonly List<Button> viewButtons = [];
    private Action<int> chooseSize = _ => { };
    private Action<int> chooseView = _ => { };
    private int view;
    private int filmButton = -1;
    private Action playFilm = () => { };

    /// <inheritdoc />
    public override void _Ready()
    {
        var margin = new MarginContainer { Theme = PlanningTheme.Create(), MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        foreach (var side in new[] { "margin_left", "margin_top", "margin_right" })
        {
            margin.AddThemeConstantOverride(side, 16);
        }

        var rows = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        margin.AddChild(rows);
        rows.AddChild(sizeRow);
        rows.AddChild(countryRow);
        rows.AddChild(viewRow);
        AddChild(margin);
        message.AddThemeFontOverride("font", PlanningTheme.Heading);
        message.AddThemeFontSizeOverride("font_size", PlanningTheme.HeadingSize);
        message.AddThemeColorOverride("font_color", Colors.White);
        message.AddThemeColorOverride("font_outline_color", Colors.Black);
        message.AddThemeConstantOverride("outline_size", 6);
        message.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
    }

    /// <summary>Fills the row of sizes.</summary>
    /// <param name="sizes">The sizes, in order.</param>
    /// <param name="choose">Called with the index of the size chosen.</param>
    internal void OfferSizes(IReadOnlyList<SizeRule> sizes, Action<int> choose)
    {
        ArgumentNullException.ThrowIfNull(sizes);
        chooseSize = choose;
        Fill(sizeRow, sizeButtons, sizes.Select((s, i) => i < NumberKeys ? $"{i + 1}  {s.Name}" : s.Name), i => chooseSize(i));
        foreach (var (button, _) in sizeButtons.Zip(sizes).Where(b => b.Second.Country.Length > 0))
        {
            button.Reparent(countryRow, false);
        }

        sizeRow.AddChild(message);
    }

    /// <summary>Fills the row of views, for the size that was just built.</summary>
    /// <param name="size">The index of the size shown.</param>
    /// <param name="views">Its views, in order; the first is on screen.</param>
    /// <param name="film">The name of the film that can be played here; empty for none.</param>
    /// <param name="choose">Called with the index of the view chosen.</param>
    /// <param name="play">Called when the film is chosen; choosing a view ends it.</param>
    internal void OfferViews(int size, IReadOnlyList<ShotView> views, string film, Action<int> choose, Action play)
    {
        ArgumentNullException.ThrowIfNull(views);
        ArgumentNullException.ThrowIfNull(film);
        chooseView = choose;
        playFilm = play;
        message.Text = "";
        filmButton = film.Length > 0 ? views.Count : -1;
        var names = views.Select(v => char.ToUpperInvariant(v.Id[0]) + v.Id[1..].Replace('-', ' '));
        Fill(viewRow, viewButtons, film.Length > 0 ? names.Append(film) : names, ShowView);
        Mark(sizeButtons, size);
        view = 0;
        Mark(viewButtons, view);
    }

    /// <summary>Shows a line beside the sizes, such as that one is being built or why it can't be.</summary>
    /// <param name="text">The text.</param>
    internal void Say(string text) => message.Text = text;

    /// <inheritdoc />
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        var size = (int)(key.Keycode - Key.Key1);
        if (size >= 0 && size < Math.Min(NumberKeys, sizeButtons.Count))
        {
            chooseSize(size);
        }
        else if (viewButtons.Count > 0 && key.Keycode is Key.Left or Key.Right)
        {
            ShowView((view + (key.Keycode == Key.Right ? 1 : viewButtons.Count - 1)) % viewButtons.Count);
        }
    }

    private void ShowView(int index)
    {
        view = index;
        Mark(viewButtons, view);
        if (index == filmButton)
        {
            playFilm();
        }
        else
        {
            chooseView(index);
        }
    }

    private static void Fill(Container row, List<Button> buttons, IEnumerable<string> names, Action<int> choose)
    {
        foreach (var button in buttons)
        {
            button.GetParent().RemoveChild(button);
            button.QueueFree();
        }

        buttons.Clear();
        foreach (var name in names)
        {
            var index = buttons.Count;
            var button = PlanningTheme.ActionButton(name, () => choose(index));
            button.FocusMode = Control.FocusModeEnum.None;
            button.ToggleMode = true;
            buttons.Add(button);
            row.AddChild(button);
        }
    }

    // The chosen button stays pressed, in orange.
    private static void Mark(List<Button> buttons, int chosen)
    {
        for (var i = 0; i < buttons.Count; i++)
        {
            buttons[i].SetPressedNoSignal(i == chosen);
            buttons[i].SelfModulate = i == chosen ? new Color(1.9f, 1.25f, 0.65f) : Colors.White;
        }
    }
}
