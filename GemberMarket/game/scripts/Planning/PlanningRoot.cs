using System.Threading.Tasks;
using GemberMarket.Core.Bots;
using GemberMarket.Core.Commands;
using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Core.Text;
using Godot;

namespace GemberMarket.Presentation.Planning;

/// <summary>
/// The planning view's root (Track S, S3; BUILD_BRIEF §8.1, §10). It loads the content through Core, starts the
/// scenario from <c>--scenario</c> and <c>--seed</c> (Baseline and 1 by default) and shows a <see cref="PlanningScreen"/>.
/// With <c>--shots</c> it plans the first day with the naive bot, saves a picture of each phase and quits.
/// </summary>
public partial class PlanningRoot : Control
{
    private const string DefaultScenario = "baseline";
    private const int FramesPerShot = 4;

    /// <summary>The command line, set before the view enters the tree.</summary>
    public CommandLine Options { get; set; } = CommandLine.Parse([]);

    /// <inheritdoc />
    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var scenario = Options.Scenario.Length > 0 ? Options.Scenario : DefaultScenario;
        GameContent content;
        try
        {
            content = GameContentLoader.Load(new GodotContentSource("res://content/"));
        }
        catch (Exception ex) when (ex is ContentLoadException or InvalidDataException)
        {
            Fail(ex.Message);
            return;
        }

        if (content.Scenarios.All(s => s.Id != scenario))
        {
            Fail($"There is no scenario '{scenario}'; there are {string.Join(", ", content.Scenarios.Select(s => s.Id))}.");
            return;
        }

        var session = GameSession.Start(content, scenario, Options.Seed);
        GD.Print($"GemberMarket: planning '{scenario}' with seed {Options.Seed}.");
        var screen = new PlanningScreen(session);
        AddChild(screen);
        if (Options.ShotsDir.Length > 0)
        {
            _ = ShootAsync(screen, session);
        }
    }

    // The screenshot mode (rule 9): the empty plan, the naive bot's plan, the day running, and the day's review.
    private async Task ShootAsync(PlanningScreen screen, GameSession session)
    {
        try
        {
            var folder = OutputPaths.Resolve(Options.ShotsDir);
            Directory.CreateDirectory(folder);
            await Shoot(folder, "plan-empty");

            var refused = new List<Rejection>();
            NaiveBot.Plan(session, refused);
            screen.SelectFirstTrip();
            screen.Refresh();
            await Shoot(folder, "plan");

            screen.Send([new StartDay()]);
            screen.Pause();
            var firstArrival = session.ViewPlan().Trips.SelectMany(t => t.Stops).Select(s => s.Arrival).DefaultIfEmpty(session.Now).Min();
            screen.RunTo(firstArrival - 300);
            await Shoot(folder, "running");

            screen.RunTo(firstArrival + 600);
            await Shoot(folder, "running-stop");

            screen.RunUntilBack();
            screen.Send([new EndDay()]);
            await Shoot(folder, "review");

            // Day 2 by hand, through the panel's own buttons: a trip, both stores with today's orders, then the day.
            screen.Send([new NextDay()]);
            var text = new UiText(session.Content.UiTexts);
            await Press(screen, text.T(UiTextKeys.TripsNew));
            await Press(screen, text.T(UiTextKeys.StopAdd));
            await Press(screen, text.T(UiTextKeys.StopFill));
            await Choose(screen, session.ViewPlan().Stores[1].Name);
            await Press(screen, text.T(UiTextKeys.StopAdd));
            await Press(screen, text.T(UiTextKeys.StopFill), 1);
            await Shoot(folder, "plan-by-hand");
            if (session.ViewPlan().Problems.Count > 0 || session.ViewPlan().Trips.Count != 1 || session.ViewPlan().Trips[0].Stops.Count != 2)
            {
                throw new InvalidOperationException("Planning day 2 through the panel didn't give one trip to both stores that can run.");
            }

            await Press(screen, text.T(UiTextKeys.StartDay));
            screen.Pause();
            screen.RunUntilBack();
            await Press(screen, text.T(UiTextKeys.EndDay));
            await Shoot(folder, "review-by-hand");

            // The last day as the naive bot would play it, and the end of the scenario.
            screen.Send([new NextDay()]);
            NaiveBot.Plan(session, refused);
            screen.Send([new StartDay()]);
            screen.Pause();
            screen.RunUntilBack();
            screen.Send([new EndDay()]);
            screen.Send([new NextDay()]);
            await Shoot(folder, "ended");
            screen.ScrollReportToEnd();
            await Shoot(folder, "ended-failures");
            GD.Print($"GemberMarket: the scenario ended at € {UiText.Money(session.Balance)}, log hash {session.LogHash()[..16]}.");

            foreach (var rejection in refused)
            {
                GD.Print($"GemberMarket: the naive bot was refused: {rejection.Text}");
            }

            GetTree().Quit(refused.Count == 0 ? 0 : 1);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            GD.PushError($"GemberMarket: screenshot mode failed: {ex.Message}");
            GetTree().Quit(1);
        }
    }

    // Presses the nth button with this text, as a player would, and waits for the screen to take the command.
    private async Task Press(PlanningScreen screen, string label, int nth = 0)
    {
        var button = screen.FindChildren("*", nameof(Button), true, false).OfType<Button>().Where(b => b.Text == label && !b.Disabled).Skip(nth).FirstOrDefault()
            ?? throw new InvalidOperationException($"There is no button '{label}' to press.");
        button.EmitSignal(BaseButton.SignalName.Pressed);
        await Frames(2);
    }

    // Picks an item in whichever drop-down offers it.
    private async Task Choose(PlanningScreen screen, string item)
    {
        foreach (var choice in screen.FindChildren("*", nameof(OptionButton), true, false).OfType<OptionButton>())
        {
            for (var i = 0; i < choice.ItemCount; i++)
            {
                if (choice.GetItemText(i) == item)
                {
                    choice.Select(i);
                    choice.EmitSignal(OptionButton.SignalName.ItemSelected, i);
                    await Frames(1);
                    return;
                }
            }
        }

        throw new InvalidOperationException($"No drop-down offers '{item}'.");
    }

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
    }

    private async Task Shoot(string folder, string name)
    {
        await Frames(FramesPerShot);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var path = Path.Combine(folder, name + ".png");
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"GemberMarket: screenshot {path} ({error}).");
        if (error != Error.Ok)
        {
            throw new IOException($"Couldn't save {path}: {error}.");
        }
    }

    private void Fail(string problem)
    {
        GD.PushError($"GemberMarket: {problem}");
        var label = PlanningTheme.TextLabel(problem, Palette.BadText);
        label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(label);
        if (Options.ShotsDir.Length > 0)
        {
            GetTree().Quit(1);
        }
    }
}
