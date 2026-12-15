using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using GemberMarket.Core.Content;
using GemberMarket.Core.Game;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Traffic;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The root of the 3D world (Track W). It loads the region through Core, has the world build the Centrum
/// neighbourhood and brings its street to life from a scripted feed (W3). Modes, from the command line after "--":
/// <list type="bullet">
/// <item>live (<c>--world</c>, or <c>--feed &lt;id&gt;</c>): the feed plays, the camera follows the van; Space pauses, Tab changes view;</item>
/// <item><c>--shots &lt;dir&gt;</c>: one PNG per view in game/world/shots.json at the view's time, then quits
/// (<c>--only a,b</c> shoots the views whose ids start with a or b);</item>
/// <item><c>--capture</c>: the follow camera over a fixed stretch of the feed, a fixed step per frame, for Godot's
/// Movie Maker (<c>--write-movie</c>), then quits;</item>
/// <item><c>--perf &lt;dir&gt;</c>: flies a fixed camera path through the neighbourhood at 1080p with vsync off,
/// writes each frame's time to frames.csv and a summary to summary.txt (BUILD_BRIEF §9.8), then quits.</item>
/// </list>
/// </summary>
public partial class WorldRoot : Node3D
{
    // Frames to wait before the first screenshot, so shadows and SSAO have settled, and after each camera move.
    private const int FramesBeforeFirstShot = 10;
    private const int FramesPerShot = 4;

    // Frames a capture holds still at its start while the renderer settles.
    private const int CaptureSettle = 3;

    private readonly FollowCamera follow = new();
    private readonly List<ShotView> shots = [];
    private readonly List<string> perfRows = [];
    private readonly Stopwatch streetWatch = new();
    private Mode mode = Mode.Live;
    private LivingStreet? living;
    private int frames;
    private int shot;
    private bool failed;
    private bool paused;
    private int view = -1;
    private ulong lastTicks;

    private enum Mode
    {
        None = 0,
        Live,
        Shots,
        Capture,
        Perf,
    }

    /// <summary>The command line, set before the world enters the tree.</summary>
    public CommandLine Options { get; set; } = CommandLine.Parse([]);

    private Neighbourhood World => GetNode<Neighbourhood>("Centrum");

    private LivingStreet Street => living ?? throw new InvalidOperationException("The living street isn't built.");

    /// <inheritdoc />
    public override void _Ready()
    {
        mode = Options.ShotsDir.Length > 0 ? Mode.Shots : Has("--capture") ? Mode.Capture : Value("--perf").Length > 0 ? Mode.Perf : Mode.Live;
        try
        {
            var map = MapLoader.Load(new GodotContentSource("res://content/"), "region");
            GD.Print($"GemberMarket: map '{map.Id}' has {map.NodeCount} nodes, {map.SegmentCount} segments and {map.File.Sites.Count} site(s).");
            var parts = World.Build(map);
            var feedId = Options.Feed.Length > 0 ? Options.Feed : parts.Kit.Street.Feed;
            var path = $"{FeedLoader.Folder}/{feedId}.json";
            var source = new GodotContentSource("res://world/");
            if (!source.Exists(path))
            {
                throw new InvalidDataException($"No feed '{feedId}' (world/{path}).");
            }

            var script = JsonSerializer.Deserialize<FeedScript>(source.ReadText(path), ContentJson.Options)
                ?? throw new InvalidDataException($"world/{path} is empty.");
            var feed = FeedLoader.Build(script, map, path);
            living = new LivingStreet(this, parts, feed, script);
            foreach (var shotView in World.Views)
            {
                if (shotView.Vehicle.Length > 0 && !Street.HasVehicle(shotView.Vehicle))
                {
                    throw new InvalidDataException($"Shot '{shotView.Id}' follows '{shotView.Vehicle}', which feed '{feedId}' lacks.");
                }
            }

            if (!Street.HasVehicle(Street.Rules.Follow.Vehicle))
            {
                throw new InvalidDataException($"world/{KitLoader.StreetFile}: the follow camera follows '{Street.Rules.Follow.Vehicle}', which feed '{feedId}' lacks.");
            }

            Start(feed.Start);
        }
        catch (Exception ex) when (ex is ContentLoadException or InvalidDataException or JsonException)
        {
            GD.PushError(ex.Message);
            failed = true;
            if (mode != Mode.Live)
            {
                GetTree().Quit(1);
            }
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (failed || living is null)
        {
            return;
        }

        switch (mode)
        {
            case Mode.Shots:
                Shoot();
                break;
            case Mode.Capture:
                Capture();
                break;
            case Mode.Perf:
                Perf();
                break;
            default:
                Live(delta);
                break;
        }
    }

    /// <inheritdoc />
    public override void _UnhandledInput(InputEvent @event)
    {
        if (mode != Mode.Live || failed || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (key.Keycode == Key.Space)
        {
            paused = !paused;
        }
        else if (key.Keycode == Key.Tab && World.Views.Count > 0)
        {
            // Follow the van, then each named view in turn.
            view = view + 1 >= World.Views.Count ? -1 : view + 1;
            follow.Snap(view < 0 ? VanTarget() : Target(World.Views[view]));
        }
    }

    private void Start(double feedStart)
    {
        var rules = Street.Rules;
        switch (mode)
        {
            case Mode.Shots:
                var only = Value("--only").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                shots.AddRange(World.Views.Where(v => only.Length == 0 || only.Any(o => v.Id.StartsWith(o, StringComparison.Ordinal))));
                if (shots.Count == 0)
                {
                    throw new InvalidDataException("Screenshot mode found no views in game/world/shots.json (or none matching --only).");
                }

                Prepare(shots[0]);
                break;
            case Mode.Capture:
                Street.Reset(ClockTime.Parse(rules.Capture.Start).Seconds);
                Street.Draw();
                FollowVan((float)rules.Capture.Distance, 0);
                break;
            case Mode.Perf:
                DisplayServer.WindowSetSize(new Vector2I(1920, 1080));
                DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                Engine.MaxFps = 0;
                RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
                shots.AddRange(rules.Perf.Views.Select(id => World.Views.First(v => v.Id == id)));
                Street.Reset(ClockTime.Parse(rules.Perf.Start).Seconds);
                Street.Draw();
                FlyTo(0);
                break;
            default:
                Street.Reset(feedStart);
                Street.Draw();
                FollowVan((float)rules.Follow.Distance, 0);
                break;
        }
    }

    // Screenshots: the street run to each view's time, drawn, the camera framed, a few frames to settle, a PNG.
    private void Shoot()
    {
        frames++;
        if (frames < (shot == 0 ? FramesBeforeFirstShot : FramesPerShot))
        {
            return;
        }

        var current = shots[shot];
        var folder = OutputPaths.Resolve(Options.ShotsDir);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, current.Id + ".png");
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        var (movers, walkers, stuck, runInto) = Street.Counts;
        GD.Print($"GemberMarket: screenshot {path} at {Clock(Street.Now)} with {movers} cars and cyclists, {walkers} people on foot, {stuck} taken off stuck and {runInto} in a van's way ({error}).");
        if (error != Error.Ok)
        {
            GetTree().Quit(1);
            return;
        }

        frames = 0;
        if (++shot < shots.Count)
        {
            Prepare(shots[shot]);
        }
        else
        {
            GetTree().Quit(0);
        }
    }

    // Every view starts the street afresh from its warm-up, so a view looks the same whichever views run with it.
    private void Prepare(ShotView next)
    {
        Street.Reset(next.Time);
        Street.Draw();
        if (next.Vehicle.Length > 0 && !Street.TryGetVehicle(next.Vehicle, 0, out _))
        {
            GD.PushError($"Shot '{next.Id}': '{next.Vehicle}' isn't on the street at {Clock(next.Time)}.");
            GetTree().Quit(1);
            failed = true;
            return;
        }

        World.Show(next with { Target = Target(next) });
    }

    // The capture: a fixed stretch of game time per frame, so Movie Maker's frames are evenly spaced and repeat exactly.
    private void Capture()
    {
        var capture = Street.Rules.Capture;
        frames++;
        var total = (int)Math.Round(capture.Seconds * capture.Fps);
        if (frames > CaptureSettle + total)
        {
            GD.Print($"GemberMarket: captured {total} frames from {capture.Start} at {capture.Fps} fps, ending at {Clock(Street.Now)}.");
            GetTree().Quit(0);
            return;
        }

        if (frames > CaptureSettle)
        {
            Street.RunTo(Street.Now + (capture.Pace / capture.Fps));
            Street.Draw();
            FollowVan((float)capture.Distance, 1f / capture.Fps);
        }
    }

    // The frame-time run: the street moves a fixed step per frame while the camera flies its path.
    private void Perf()
    {
        var perf = Street.Rules.Perf;
        var now = Time.GetTicksUsec();
        var frameMs = lastTicks == 0 ? 0 : (now - lastTicks) / 1000.0;
        lastTicks = now;
        if (frames >= perf.WarmUpFrames && frames > 0)
        {
            var rid = GetViewport().GetViewportRid();
            var (movers, walkers, _, _) = Street.Counts;
            perfRows.Add(string.Join(
                ',',
                (frames - perf.WarmUpFrames).ToString(CultureInfo.InvariantCulture),
                frameMs.ToString("0.###", CultureInfo.InvariantCulture),
                RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid).ToString("0.###", CultureInfo.InvariantCulture),
                RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid).ToString("0.###", CultureInfo.InvariantCulture),
                streetWatch.Elapsed.TotalMilliseconds.ToString("0.###", CultureInfo.InvariantCulture),
                RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame).ToString(CultureInfo.InvariantCulture),
                RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame).ToString(CultureInfo.InvariantCulture),
                RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalObjectsInFrame).ToString(CultureInfo.InvariantCulture),
                movers.ToString(CultureInfo.InvariantCulture),
                walkers.ToString(CultureInfo.InvariantCulture)));
        }

        frames++;
        if (frames >= perf.WarmUpFrames + perf.Frames)
        {
            WritePerf();
            GetTree().Quit(0);
            return;
        }

        streetWatch.Restart();
        Street.RunTo(Street.Now + perf.StepPerFrame);
        Street.Draw();
        streetWatch.Stop();
        FlyTo(Math.Clamp((frames - perf.WarmUpFrames) / (float)perf.Frames, 0, 1));
    }

    // The perf path: from view to view in the order street.json lists them, eased at each.
    private void FlyTo(float progress)
    {
        var legs = shots.Count - 1;
        var at = Math.Min(progress * legs, legs - 1e-4f);
        var k = (int)Math.Floor(at);
        var t = at - k;
        t = t * t * (3 - (2 * t));
        var a = shots[k];
        var b = shots[k + 1];
        var yaw = a.Yaw + (Mathf.Wrap(b.Yaw - a.Yaw, -180, 180) * t);
        var distance = MathF.Exp(Mathf.Lerp(MathF.Log(a.Distance), MathF.Log(b.Distance), t));
        World.Show(new ShotView("perf", Target(a).Lerp(Target(b), t), yaw, Mathf.Lerp(a.Pitch, b.Pitch, t), distance, "", Street.Now));
    }

    private void WritePerf()
    {
        var folder = OutputPaths.Resolve(Value("--perf"));
        Directory.CreateDirectory(folder);
        var csv = new StringBuilder("frame,frame_ms,render_cpu_ms,render_gpu_ms,street_ms,draw_calls,primitives,objects,movers,walkers\n");
        foreach (var row in perfRows)
        {
            csv.Append(row).Append('\n');
        }

        File.WriteAllText(Path.Combine(folder, "frames.csv"), csv.ToString());
        var times = perfRows.Select(r => double.Parse(r.Split(',')[1], CultureInfo.InvariantCulture)).Order().ToArray();
        var streetMs = perfRows.Select(r => double.Parse(r.Split(',')[4], CultureInfo.InvariantCulture)).ToArray();
        double Quantile(double q) => times.Length == 0 ? 0 : times[Math.Clamp((int)Math.Ceiling(q * times.Length) - 1, 0, times.Length - 1)];
        var size = GetViewport().GetVisibleRect().Size;
        var summary = string.Create(
            CultureInfo.InvariantCulture,
            $"GemberMarket frame times: {times.Length} frames at {size.X}x{size.Y} on {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()}), "
            + $"{OS.GetProcessorCount()} CPU threads\n"
            + $"frame ms: mean {times.DefaultIfEmpty().Average():0.0}, median {Quantile(0.5):0.0}, p95 {Quantile(0.95):0.0}, p99 {Quantile(0.99):0.0}, worst {times.DefaultIfEmpty().Max():0.0} "
            + $"(mean {1000 / Math.Max(0.001, times.DefaultIfEmpty().Average()):0.0} fps)\n"
            + $"street (traffic and drawing it) ms: mean {streetMs.DefaultIfEmpty().Average():0.00}, worst {streetMs.DefaultIfEmpty().Max():0.00}\n");
        File.WriteAllText(Path.Combine(folder, "summary.txt"), summary);
        GD.Print(summary + $"GemberMarket: wrote {Path.Combine(folder, "frames.csv")}.");
    }

    // Live: the feed plays at the street's pace; the camera follows the van, or stays on a named view.
    private void Live(double delta)
    {
        var rules = Street.Rules;
        if (!paused)
        {
            Street.RunTo(Street.Now + (Math.Min(delta, 0.1) * rules.Pace));
            Street.Draw();
        }

        if (view < 0)
        {
            FollowVan((float)rules.Follow.Distance, (float)delta);
        }
        else
        {
            var current = World.Views[view];
            World.Show(current with { Target = follow.Follow(Target(current), (float)delta, (float)rules.Follow.Lag) });
        }
    }

    private void FollowVan(float distance, float dt)
    {
        var rules = Street.Rules.Follow;
        if (!Street.TryGetVehicle(rules.Vehicle, rules.Lead, out var target))
        {
            if (!Street.HasVehicle(rules.Vehicle))
            {
                return;
            }
        }

        var position = dt <= 0 ? Snap(target) : follow.Follow(target, dt, (float)rules.Lag);
        World.Show(new ShotView("follow", position, (float)rules.Yaw, (float)rules.Pitch, distance, rules.Vehicle, Street.Now));
    }

    private Vector3 Snap(Vector3 target)
    {
        follow.Snap(target);
        return target;
    }

    // Where the followed van will be a moment ahead.
    private Vector3 VanTarget()
    {
        Street.TryGetVehicle(Street.Rules.Follow.Vehicle, Street.Rules.Follow.Lead, out var van);
        return van;
    }

    // A view's point: its own, or where its vehicle is now.
    private Vector3 Target(ShotView shotView)
    {
        if (shotView.Vehicle.Length == 0)
        {
            return shotView.Target;
        }

        Street.TryGetVehicle(shotView.Vehicle, 0, out var position);
        return position;
    }

    private bool Has(string flag) => Options.Args.Contains(flag, StringComparer.Ordinal);

    private string Value(string flag)
    {
        var args = Options.Args;
        for (var i = 0; i + 1 < args.Count; i++)
        {
            if (args[i] == flag && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                return args[i + 1];
            }
        }

        return "";
    }

    private static string Clock(double seconds) =>
        string.Create(CultureInfo.InvariantCulture, $"{(int)seconds / 3600:00}:{(int)seconds % 3600 / 60:00}:{seconds % 60:00.0}");
}
