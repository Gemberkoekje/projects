using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The planning view's look (BUILD_BRIEF §8.1): Inter for text, Space Grotesk for headings and numbers, GemberMarket
/// green buttons, controls at least 44 pixels tall.
/// </summary>
public static class PlanningTheme
{
    /// <summary>The smallest height of anything clickable.</summary>
    public const int ControlHeight = 44;

    /// <summary>Body text size.</summary>
    public const int TextSize = 17;

    /// <summary>Heading size.</summary>
    public const int HeadingSize = 22;

    /// <summary>Inter, the text font.</summary>
    public static FontFile Text { get; } = GD.Load<FontFile>("res://fonts/Inter/InterVariable.ttf");

    /// <summary>Space Grotesk bold, for headings and numbers.</summary>
    public static FontFile Heading { get; } = GD.Load<FontFile>("res://fonts/SpaceGrotesk/SpaceGrotesk-Bold.ttf");

    /// <summary>Builds the theme.</summary>
    /// <returns>The theme for the view's root.</returns>
    public static Theme Create()
    {
        var theme = new Theme
        {
            DefaultFont = Text,
            DefaultFontSize = TextSize,
        };

        foreach (var type in new[] { "Label", "Button", "OptionButton", "LineEdit", "SpinBox", "RichTextLabel" })
        {
            theme.SetColor("font_color", type, Palette.Ink);
        }

        theme.SetColor("default_color", "RichTextLabel", Palette.Ink);
        theme.SetFont("bold_font", "RichTextLabel", Heading);
        theme.SetFont("normal_font", "RichTextLabel", Text);
        theme.SetFontSize("normal_font_size", "RichTextLabel", TextSize);
        theme.SetFontSize("bold_font_size", "RichTextLabel", TextSize);
        theme.SetConstant("table_h_separation", "RichTextLabel", 18);

        var button = Box(Palette.Green, 6);
        theme.SetStylebox("normal", "Button", button);
        theme.SetStylebox("hover", "Button", Box(Palette.Green.Lightened(0.15f), 6));
        theme.SetStylebox("pressed", "Button", Box(Palette.Green.Darkened(0.25f), 6));
        theme.SetStylebox("disabled", "Button", Box(Palette.Rule, 6));
        theme.SetStylebox("focus", "Button", Outline(Palette.Orange));
        theme.SetColor("font_color", "Button", Colors.White);
        theme.SetColor("font_hover_color", "Button", Colors.White);
        theme.SetColor("font_pressed_color", "Button", Colors.White);
        theme.SetColor("font_focus_color", "Button", Colors.White);
        theme.SetColor("font_disabled_color", "Button", Palette.Muted);

        foreach (var type in new[] { "OptionButton" })
        {
            theme.SetStylebox("normal", type, Box(Palette.Panel, 6, Palette.Rule));
            theme.SetStylebox("hover", type, Box(Colors.White, 6, Palette.Green));
            theme.SetStylebox("pressed", type, Box(Colors.White, 6, Palette.Green));
            theme.SetStylebox("focus", type, Outline(Palette.Orange));
            theme.SetColor("font_color", type, Palette.Ink);
            theme.SetColor("font_hover_color", type, Palette.Ink);
            theme.SetColor("font_pressed_color", type, Palette.Ink);
            theme.SetColor("font_focus_color", type, Palette.Ink);
        }

        theme.SetStylebox("normal", "LineEdit", Box(Colors.White, 6, Palette.Rule));
        theme.SetStylebox("focus", "LineEdit", Outline(Palette.Orange));
        theme.SetColor("font_color", "LineEdit", Palette.Ink);
        theme.SetColor("caret_color", "LineEdit", Palette.Ink);
        theme.SetStylebox("panel", "PanelContainer", Box(Palette.Panel, 0));
        theme.SetStylebox("panel", "PopupMenu", Box(Colors.White, 4, Palette.Rule));
        theme.SetColor("font_color", "PopupMenu", Palette.Ink);
        theme.SetColor("font_hover_color", "PopupMenu", Palette.Ink);
        theme.SetStylebox("hover", "PopupMenu", Box(Palette.Paper, 4));
        theme.SetConstant("separation", "VBoxContainer", 8);
        theme.SetConstant("separation", "HBoxContainer", 8);
        return theme;
    }

    /// <summary>A heading label.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The label.</returns>
    public static Label HeadingLabel(string text)
    {
        var label = new Label { Text = text };
        label.AddThemeFontOverride("font", Heading);
        label.AddThemeFontSizeOverride("font_size", HeadingSize);
        label.AddThemeColorOverride("font_color", Palette.Green);
        return label;
    }

    /// <summary>A wrapping text label.</summary>
    /// <param name="text">The text.</param>
    /// <param name="colour">Its colour.</param>
    /// <returns>The label.</returns>
    public static Label TextLabel(string text, Color colour)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeColorOverride("font_color", colour);
        return label;
    }

    /// <summary>A button at least <see cref="ControlHeight"/> tall.</summary>
    /// <param name="text">The text.</param>
    /// <param name="action">What it does.</param>
    /// <returns>The button.</returns>
    public static Button ActionButton(string text, Action action)
    {
        var button = new Button { Text = text, CustomMinimumSize = new Vector2(ControlHeight, ControlHeight) };
        button.Pressed += action;
        return button;
    }

    /// <summary>One button of a choice, filled while it is the one that is on; the caller keeps that up to date.</summary>
    /// <param name="text">The text.</param>
    /// <param name="action">What it does.</param>
    /// <returns>The button.</returns>
    public static Button ChoiceButton(string text, Action action)
    {
        var button = ActionButton(text, action);
        button.ToggleMode = true;
        button.AddThemeStyleboxOverride("normal", Box(Palette.Panel, 6, Palette.Green));
        button.AddThemeStyleboxOverride("hover", Box(Colors.White, 6, Palette.Orange));
        button.AddThemeStyleboxOverride("pressed", Box(Palette.Green, 6));
        button.AddThemeStyleboxOverride("hover_pressed", Box(Palette.Green, 6));
        foreach (var state in new[] { "font_color", "font_hover_color", "font_focus_color" })
        {
            button.AddThemeColorOverride(state, Palette.Green);
        }

        button.AddThemeColorOverride("font_hover_pressed_color", Colors.White);
        return button;
    }

    private static StyleBoxFlat Box(Color fill, int radius) => Box(fill, radius, fill);

    private static StyleBoxFlat Box(Color fill, int radius, Color border)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill,
            BorderColor = border,
            ContentMarginLeft = 12,
            ContentMarginRight = 12,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };
        box.SetBorderWidthAll(border == fill ? 0 : 1);
        box.SetCornerRadiusAll(radius);
        return box;
    }

    private static StyleBoxFlat Outline(Color colour)
    {
        var box = new StyleBoxFlat { DrawCenter = false, BorderColor = colour };
        box.SetBorderWidthAll(2);
        box.SetCornerRadiusAll(6);
        return box;
    }
}
