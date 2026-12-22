using GemberMarket.Core.Commands;
using GemberMarket.Core.Events;
using GemberMarket.Core.Game;
using GemberMarket.Core.Projections;
using GemberMarket.Core.Review;
using GemberMarket.Core.Text;
using GemberMarket.Core.Visual;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The planning screen for one session (S3): a top bar with the day, clock, balance, speeds and the phase's action; the
/// map, or the day report in review; the side panel; the timeline along the bottom. It shows
/// <see cref="GameSession.ViewPlan"/> and the frame buffer and sends the player's commands; the session decides.
/// </summary>
public partial class PlanningScreen : Control
{
    private const int PanelWidth = 640;
    private readonly GameSession session;
    private readonly UiText text;
    private readonly EventLines eventLines;
    private readonly FrameBuffer frames;
    private readonly PlanMap map;
    private readonly PlanTimeline timeline;
    private readonly PlanPanel panel;
    private readonly Label title = new();
    private readonly Label phase = new();
    private readonly Label clock = new();
    private readonly Label balance = new();
    private readonly Label message = new() { AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Button action = new() { CustomMinimumSize = new Vector2(230, PlanningTheme.ControlHeight) };
    private readonly List<Button> speedButtons = [];
    private readonly PanelContainer reportPanel = new() { Visible = false };
    private readonly RichTextLabel report = new() { BbcodeEnabled = true, SelectionEnabled = true };
    private readonly int[] speeds;
    private readonly double gameSecondsPerSecond;
    private readonly int quietSpeed;
    private PlanView view;
    private string selectedTrip = "";
    private int speed;
    private double time;
    private int dayStartEvent;
    private int shownEvents;
    private int scannedEvents;
    private string panelKey = "";

    /// <summary>A screen for a session.</summary>
    /// <param name="game">The session, in any phase.</param>
    public PlanningScreen(GameSession game)
    {
        ArgumentNullException.ThrowIfNull(game);
        session = game;
        text = new UiText(session.Content.UiTexts);
        view = session.ViewPlan();
        eventLines = new EventLines(text, view);
        frames = session.CreateBuffer();
        map = new PlanMap(session.Content.Map, session.Content.RegionPlan, text, frames, view) { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        timeline = new PlanTimeline(view) { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel = new PlanPanel(text, eventLines) { CustomMinimumSize = new Vector2(PanelWidth, 0), SizeFlagsVertical = SizeFlags.ExpandFill };
        speeds = [0, .. session.Content.Balance.Clock.Speeds];
        gameSecondsPerSecond = session.Content.Balance.Clock.GameSecondsPerRealSecond;
        quietSpeed = session.Content.Balance.Clock.QuietSpeed;
        time = session.Now;
        Theme = PlanningTheme.Create();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Build();
        panel.CommandsSent += Send;
        panel.TripSelected += Select;
        timeline.TripPicked += Select;
        action.Pressed += OnAction;
        Refresh();
    }

    /// <summary>The flat map, for the screenshot mode to move.</summary>
    public PlanMap Map => map;

    /// <summary>Selects the day's first trip, if there is one.</summary>
    public void SelectFirstTrip()
    {
        var trips = session.ViewPlan().Trips;
        selectedTrip = trips.Count > 0 ? trips[0].Id : "";
    }

    /// <summary>Carries out commands in order, shows what was refused, and redraws.</summary>
    /// <param name="commands">The commands.</param>
    public void Send(IReadOnlyList<GameCommand> commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        var refused = new List<string>();
        foreach (var command in commands)
        {
            var result = session.Handle(command);
            refused.AddRange(result.Rejections.Select(r => text.T(UiTextKeys.Refused, ("text", r.Text))));
            var created = result.Events.FirstOrDefault(e => e.Kind == EventKind.TripCreated);
            if (created is not null)
            {
                selectedTrip = created.Trip;
            }

            if (command is StartDay && result.Accepted)
            {
                SetSpeed(1);
            }
        }

        message.Text = string.Join("\n", refused);
        message.AddThemeColorOverride("font_color", Palette.BadText);
        time = session.Now;
        Refresh();
    }

    /// <summary>Runs the clock to a time today, past any pause, and redraws.</summary>
    /// <param name="to">Game seconds.</param>
    public void RunTo(int to)
    {
        for (var guard = 0; session.Now < to && guard < 1000; guard++)
        {
            session.Advance(to);
        }

        time = session.Now;
        session.Fill(frames, time);
        Refresh();
    }

    /// <summary>Scrolls the day report to its end, where the failures and their causes are.</summary>
    public void ScrollReportToEnd() => report.ScrollToLine(Math.Max(0, report.GetLineCount() - 1));

    /// <summary>Stops the clock.</summary>
    public void Pause() => SetSpeed(0);

    /// <summary>Starts the clock at 1×, as the player's 1× button does.</summary>
    public void Play() => SetSpeed(1);

    /// <summary>Runs the clock until every trip is back, past any pause, and redraws.</summary>
    public void RunUntilBack()
    {
        for (var guard = 0; !session.AllTripsBack && guard < 1000; guard++)
        {
            session.Advance(session.Now + 3600);
        }

        time = session.Now;
        session.Fill(frames, time);
        Refresh();
    }

    /// <summary>Takes a new view of the session and updates every part of the screen.</summary>
    public void Refresh()
    {
        view = session.ViewPlan();
        if (view.Phase == DayPhase.Plan && view.Trips.All(t => t.Id != selectedTrip))
        {
            selectedTrip = view.Trips.Count > 0 ? view.Trips[0].Id : "";
        }

        FindDayStart();
        title.Text = text.T(
            UiTextKeys.Title,
            ("scenario", session.Scenario.Name),
            ("day", UiText.Number(view.Day + 1)),
            ("days", UiText.Number(session.Scenario.Days)),
            ("weekday", view.Weekday.ToString()));
        UpdatePhase();
        balance.Text = text.T(UiTextKeys.Balance, ("amount", UiText.Money(session.Balance)));
        UpdateClock();
        UpdateAction();
        UpdateReport();
        eventLines.Remember(view);
        map.SelectedTrip = selectedTrip;
        timeline.SelectedTrip = selectedTrip;
        timeline.Now = time;
        map.Show(view);
        timeline.Show(view);
        panel.ShowDay(view, selectedTrip, Today());
        panelKey = PanelKey();
        foreach (var button in speedButtons)
        {
            button.Disabled = view.Phase != DayPhase.Running;
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (session.Phase != DayPhase.Running)
        {
            return;
        }

        if (speed > 0)
        {
            Tick(delta);
        }

        session.Fill(frames, time);
        UpdateClock();
        UpdateAction();
        view = session.ViewPlan();
        UpdatePhase();
        map.Show(view);
        timeline.Now = time;
        timeline.Show(view);
        var shown = PanelKey();
        if (shown != panelKey)
        {
            panel.ShowDay(view, selectedTrip, Today());
            panelKey = shown;
            balance.Text = text.T(UiTextKeys.Balance, ("amount", UiText.Money(session.Balance)));
        }
    }

    // Moves the clock on by the frame's share of the speed; stops on an auto-pause and when the day has nothing left.
    // While the day is quiet it runs at the quiet speed, or the player's if faster, and lands on the next trip's loading.
    private void Tick(double delta)
    {
        var quietUntil = QuietUntil(view);
        var rate = quietUntil >= 0 ? Math.Max(speeds[speed], quietSpeed) : speeds[speed];
        var target = time + (delta * rate * gameSecondsPerSecond);
        if (quietUntil > session.Now)
        {
            target = Math.Min(target, quietUntil);
        }

        var before = session.Now;
        var result = session.Advance((int)Math.Floor(target));
        if (result.Paused)
        {
            SetSpeed(0);
            var cause = session.Events.FirstOrDefault(e => e.Sequence == result.PausedOn);
            message.Text = text.T(UiTextKeys.Paused, ("text", cause is null ? "" : eventLines.Describe(cause)));
            message.AddThemeColorOverride("font_color", Palette.Green);
            time = session.Now;
            return;
        }

        time = session.Now < (int)Math.Floor(target) ? session.Now : target;
        if (session.Now == before && session.Now < (int)Math.Floor(target))
        {
            SetSpeed(0);
        }
    }

    private void Build()
    {
        var background = new ColorRect { Color = Palette.Paper };
        background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(background);
        var page = new VBoxContainer();
        page.AddThemeConstantOverride("separation", 0);
        page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(page);

        var bar = new PanelContainer();
        var barRow = new HBoxContainer();
        barRow.AddThemeConstantOverride("separation", 18);
        foreach (var label in new[] { title, clock })
        {
            label.AddThemeFontOverride("font", PlanningTheme.Heading);
            label.AddThemeFontSizeOverride("font_size", 26);
            label.AddThemeColorOverride("font_color", Palette.Green);
        }

        phase.AddThemeColorOverride("font_color", Palette.Muted);
        balance.AddThemeFontOverride("font", PlanningTheme.Heading);
        balance.AddThemeFontSizeOverride("font_size", 22);
        barRow.AddChild(Margin(title, 18, 10));
        barRow.AddChild(phase);
        barRow.AddChild(clock);
        barRow.AddChild(balance);
        barRow.AddChild(message);
        var group = new ButtonGroup();
        for (var i = 0; i < speeds.Length; i++)
        {
            var index = i;
            var label = i == 0 ? text.T(UiTextKeys.Pause) : text.T(UiTextKeys.Speed, ("speed", UiText.Number(speeds[i])));
            var button = PlanningTheme.ActionButton(label, () => SetSpeed(index));
            button.ToggleMode = true;
            button.ButtonGroup = group;
            button.CustomMinimumSize = new Vector2(i == 0 ? 90 : 64, PlanningTheme.ControlHeight);
            speedButtons.Add(button);
            barRow.AddChild(button);
        }

        barRow.AddChild(Margin(action, 0, 10, 18));
        foreach (var label in new[] { phase, balance, message })
        {
            label.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }

        clock.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        bar.AddChild(barRow);
        page.AddChild(bar);
        page.AddChild(new HSeparator());

        var middle = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        middle.AddThemeConstantOverride("separation", 0);
        var left = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        map.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        left.AddChild(map);
        reportPanel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        reportPanel.AddChild(Margin(report, 28, 20, 28));
        left.AddChild(reportPanel);
        middle.AddChild(left);
        middle.AddChild(new VSeparator());
        var side = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        side.AddChild(panel);
        middle.AddChild(side);
        page.AddChild(middle);
        page.AddChild(new HSeparator());
        page.AddChild(timeline);
        SetSpeed(0);
    }

    private void Select(string trip)
    {
        selectedTrip = trip;
        Refresh();
    }

    private void SetSpeed(int index)
    {
        speed = Math.Clamp(index, 0, speeds.Length - 1);
        for (var i = 0; i < speedButtons.Count; i++)
        {
            speedButtons[i].SetPressedNoSignal(i == speed);
        }
    }

    private void OnAction()
    {
        switch (session.Phase)
        {
            case DayPhase.Plan:
                Send([new StartDay()]);
                break;
            case DayPhase.Running:
                Send([new EndDay()]);
                break;
            case DayPhase.Review:
                Send([new NextDay()]);
                break;
        }
    }

    // The phase's name; while the day runs and is quiet, until when and whether the clock is fast-forwarding.
    private void UpdatePhase()
    {
        var quietUntil = QuietUntil(view);
        phase.Text = quietUntil >= 0
            ? text.T(speed > 0 ? UiTextKeys.PhaseQuietFast : UiTextKeys.PhaseQuiet, ("time", UiText.Clock(quietUntil)))
            : text.T(view.Phase switch
            {
                DayPhase.Plan => UiTextKeys.PhasePlan,
                DayPhase.Running => UiTextKeys.PhaseRunning,
                DayPhase.Review => UiTextKeys.PhaseReview,
                _ => UiTextKeys.PhaseEnded,
            });
    }

    // The day is quiet while it runs and no trip is loading, on the road or at a store (S3.1, Q50). Then it is quiet
    // until the next planned trip starts loading, or the day's end if none is; −1 when it isn't quiet.
    private static int QuietUntil(PlanView day)
    {
        if (day.Phase != DayPhase.Running || day.Trips.Any(t => t.Status is not (TripStatus.Planned or TripStatus.Back)))
        {
            return -1;
        }

        return day.Trips.Where(t => t.Status == TripStatus.Planned).Select(t => t.LoadStart).DefaultIfEmpty(day.DayEnd).Min();
    }

    private void UpdateClock() => clock.Text = UiText.Clock((int)Math.Floor(time));

    private void UpdateAction()
    {
        (action.Text, action.Disabled) = session.Phase switch
        {
            DayPhase.Plan => (text.T(UiTextKeys.StartDay), false),
            DayPhase.Running => (text.T(UiTextKeys.EndDay), !session.AllTripsBack),
            DayPhase.Review => (text.T(UiTextKeys.NextDay), false),
            _ => (text.T(UiTextKeys.PhaseEnded), true),
        };
        action.TooltipText = session.Phase == DayPhase.Running && !session.AllTripsBack ? text.T(UiTextKeys.TripsStillOut) : "";
    }

    // In review the report of the day just ended takes the map's place; at the end, the last day's with the final balance.
    private void UpdateReport()
    {
        var showing = view.Phase is DayPhase.Review or DayPhase.Ended && session.Reviews.Count > 0;
        reportPanel.Visible = showing;
        map.Visible = !showing;
        if (!showing)
        {
            return;
        }

        var review = session.Reviews[^1];
        var weekday = (Weekday)((((int)session.Scenario.StartsOn - 1 + review.Day) % 7) + 1);
        var markdown = DayReport.ToMarkdown(review, session.Scenario.Name, weekday.ToString());
        if (view.Phase == DayPhase.Ended)
        {
            markdown = text.T(UiTextKeys.ScenarioEnded, ("amount", UiText.Money(session.Balance))) + "\n\n" + markdown;
        }

        report.Text = ReportText.ToBbCode(markdown);
        report.ScrollToLine(0);
    }

    // The index of today's first event: the last DayStarted, or the scenario's start.
    private void FindDayStart()
    {
        for (var i = session.Events.Count - 1; i >= 0; i--)
        {
            if (session.Events[i].Kind == EventKind.DayStarted)
            {
                dayStartEvent = i;
                return;
            }
        }

        dayStartEvent = 0;
    }

    // What the side panel shows while the day runs: the phase, each trip's and stop's state, the log's length. The panel
    // is rebuilt only when this changes, so a number being typed into it isn't thrown away by the clock.
    private string PanelKey()
    {
        for (; scannedEvents < session.Events.Count; scannedEvents++)
        {
            if (eventLines.Shows(session.Events[scannedEvents]))
            {
                shownEvents++;
            }
        }

        var trips = string.Join(";", view.Trips.Select(t => $"{t.Id}:{t.Status}:{string.Join(",", t.Stops.Select(s => $"{s.State}{s.Arrived >= 0}"))}"));
        return $"{view.Day}:{view.Phase}:{shownEvents}:{trips}";
    }

    private IReadOnlyList<GameEvent> Today() => session.Events.Skip(dayStartEvent).ToArray();

    private static MarginContainer Margin(Control child, int horizontal, int vertical, int right = -1)
    {
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", horizontal);
        margin.AddThemeConstantOverride("margin_right", right >= 0 ? right : horizontal);
        margin.AddThemeConstantOverride("margin_top", vertical);
        margin.AddThemeConstantOverride("margin_bottom", vertical);
        margin.AddChild(child);
        if (child is RichTextLabel)
        {
            child.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            child.SizeFlagsVertical = SizeFlags.ExpandFill;
        }

        return margin;
    }
}
