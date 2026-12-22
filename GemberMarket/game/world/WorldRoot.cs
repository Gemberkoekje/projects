using GemberMarket.Core.Content;
using GemberMarket.Presentation.World.Filming;
using GemberMarket.Presentation.World.Rules;
using GemberMarket.Presentation.World.Traffic;
using Godot;

namespace GemberMarket.Presentation.World;

/// <summary>
/// The root of the 3D world (Track W). It loads a map through Core and has the world build it as a village, a town
/// (the region's Centrum) or a city, as game/world/sizes.json says; the demo's buttons switch between them. In
/// screenshot mode it writes one PNG per view of one size, then quits. It also plays a scripted feed, followed by the
/// camera, or a film of one (<see cref="FilmPlayer"/>); while Godot records a movie, the end of the film ends the game.
/// </summary>
public partial class WorldRoot : Node3D
{
    // Frames to wait before the first screenshot, so shadows and SSAO have settled, and after each camera move.
    private const int FramesBeforeFirstShot = 10;
    private const int FramesPerShot = 4;
    private int frames;
    private int shot;
    private bool failed;
    private SizeList sizes = new() { Default = "", Sizes = [] };
    private int wanted = -1;
    private int waited;

    // What is on, if anything: a feed and the film that looks at it.
    private readonly List<(FeedPlayer Feed, FilmPlayer Film)> playing = [];
    private double filmTime;

    /// <summary>The command line, set before the world enters the tree.</summary>
    public CommandLine Options { get; set; } = CommandLine.Parse([]);

    private Neighbourhood World => GetNode<Neighbourhood>("Centrum");

    private DemoBar Bar => GetNode<DemoBar>("DemoBar");

    /// <inheritdoc />
    public override void _Ready()
    {
        try
        {
            sizes = KitLoader.LoadSizes(Source);
            var film = Options.Film.Length > 0 ? [KitLoader.LoadFilm(Source, Options.Film)] : new List<FilmRule>();
            var size = sizes.Find(film.Count > 0 ? film[0].Size : Options.Size);
            Build(size);
            if (film.Count > 0 || Options.Feed.Length > 0)
            {
                Play(film.Count > 0 ? film[0].Feed : Options.Feed, film);
            }

            if (Options.ShotsDir.Length > 0)
            {
                Neighbourhood.HoldStill();
                return;
            }

            if (playing.Count > 0)
            {
                return;
            }

            var bar = new DemoBar { Name = "DemoBar" };
            AddChild(bar);
            bar.OfferSizes(sizes.Sizes, Choose);
            OfferViews(sizes.Sizes.TakeWhile(s => s != size).Count());
        }
        catch (Exception ex) when (ex is ContentLoadException or InvalidDataException)
        {
            GD.PushError(ex.Message);
            failed = true;
            if (Options.ShotsDir.Length > 0)
            {
                GetTree().Quit(1);
            }
        }
    }

    private static GodotContentSource Source => new("res://world/");

    private void Build(SizeRule size)
    {
        playing.Clear();
        var map = MapLoader.Load(new GodotContentSource(size.From == SizeMap.Game ? "res://content/" : "res://world/"), size.Map);
        GD.Print($"GemberMarket: map '{map.Id}' has {map.NodeCount} nodes, {map.SegmentCount} segments and {map.File.Sites.Count} site(s).");
        World.Build(map, size);
    }

    // Plays a feed in the world just built, seen through a film or else by a camera that follows its first vehicle.
    private void Play(string feedId, List<FilmRule> films)
    {
        StopPlaying();
        var feed = FeedLoader.Load(Source, feedId, World.Built.Map);
        var player = new FeedPlayer(World.Built, feed, KitLoader.LoadDeliveries(Source, World.Built.Kit.Models));
        var film = films.Count > 0 ? films[0] : FilmPlayer.Following(player, feedId);
        playing.Add((player, new FilmPlayer(World, player, film)));
        filmTime = 0;
        playing[0].Film.Show(0);
        GD.Print($"GemberMarket world: film '{film.Id}' is {playing[0].Film.Length:0} s: {string.Join(", ", playing[0].Film.Takes.Select(t => $"{t.Id} at {t.Start:0}"))}.");
    }

    private void StopPlaying()
    {
        foreach (var (feed, _) in playing)
        {
            feed.Remove();
        }

        playing.Clear();
    }

    // Building takes a few seconds, so say so first and build once that is on screen.
    private void Choose(int index)
    {
        wanted = index;
        waited = 0;
        Bar.Say($"Building the {sizes.Sizes[index].Name.ToLowerInvariant()}…");
    }

    private void BuildWanted()
    {
        if (wanted < 0 || ++waited < 3)
        {
            return;
        }

        var index = wanted;
        wanted = -1;
        try
        {
            Build(sizes.Sizes[index]);
            OfferViews(index);
        }
        catch (Exception ex) when (ex is ContentLoadException or InvalidDataException)
        {
            GD.PushError(ex.Message);
            Bar.Say("That didn't work; the reason is in the log.");
        }
    }

    private void OfferViews(int size)
    {
        var film = sizes.Sizes[size].Film;
        Bar.OfferViews(size, World.Views, film.Length > 0 ? KitLoader.LoadFilm(Source, film).Name : "", ShowView, () => PlayFilm(film));
    }

    private void ShowView(int view)
    {
        StopPlaying();
        World.Show(World.Views[view]);
    }

    private void PlayFilm(string id)
    {
        try
        {
            var film = KitLoader.LoadFilm(Source, id);
            Play(film.Feed, [film]);
        }
        catch (Exception ex) when (ex is ContentLoadException or InvalidDataException)
        {
            GD.PushError(ex.Message);
            Bar.Say("That didn't work; the reason is in the log.");
        }
    }

    // The film runs on the clock, or by the frame while Godot records it (--write-movie).
    private void RunFilm(double delta)
    {
        // A hitch on screen shouldn't make the film jump; a recording has a fixed step, however large.
        filmTime += OS.HasFeature("movie") ? delta : Math.Min(delta, 0.1);
        var film = playing[0].Film;
        if (filmTime >= film.Length)
        {
            if (OS.HasFeature("movie"))
            {
                GetTree().Quit(0);
                return;
            }

            filmTime = 0;
        }

        film.Show(filmTime);
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        if (Options.ShotsDir.Length == 0 || failed)
        {
            BuildWanted();
            if (playing.Count > 0)
            {
                RunFilm(delta);
            }

            return;
        }

        frames++;
        if (playing.Count > 0)
        {
            ShootFilm(playing[0].Film);
            return;
        }

        if (shot >= World.Views.Count || frames < (shot == 0 ? FramesBeforeFirstShot : FramesPerShot))
        {
            if (World.Views.Count == 0)
            {
                GD.PushError("GemberMarket: screenshot mode found no views.");
                GetTree().Quit(1);
            }

            return;
        }

        if (!Save(World.Views[shot].Id))
        {
            return;
        }

        frames = 0;
        if (++shot < World.Views.Count)
        {
            World.Show(World.Views[shot]);
        }
        else
        {
            GetTree().Quit(0);
        }
    }

    // Three pictures of every take: near its start, in the middle and near its end.
    private void ShootFilm(FilmPlayer film)
    {
        var moments = film.Takes.SelectMany((t, i) => new[] { 0.05, 0.5, 0.95 }.Select((share, j) => ($"{i + 1:00}-{t.Id}-{j + 1}", t.Start + (t.Seconds * share)))).ToList();
        if (frames == 1)
        {
            film.Show(moments[shot].Item2);
        }

        if (frames < (shot == 0 ? FramesBeforeFirstShot : FramesPerShot) || !Save(moments[shot].Item1))
        {
            return;
        }

        frames = 0;
        if (++shot == moments.Count)
        {
            GetTree().Quit(0);
        }
    }

    private bool Save(string name)
    {
        var folder = OutputPaths.Resolve(Options.ShotsDir);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name + ".png");
        var error = GetViewport().GetTexture().GetImage().SavePng(path);
        GD.Print($"GemberMarket: screenshot {path} ({error}).");
        if (error == Error.Ok)
        {
            return true;
        }

        GetTree().Quit(1);
        return false;
    }
}
