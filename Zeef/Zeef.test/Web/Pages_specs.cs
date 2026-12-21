using Npgsql;
using NSubstitute;
using System.Net;
using System.Net.Http;
using Testcontainers.PostgreSql;
using static Zeef.test.TestHelpers.Fixtures;

namespace Zeef.test.Web;

/// <summary>
/// The pages, through HTTP, on a real PostgreSQL: sign in, search, choose, follow, release and the
/// rules. Each spec gets its own database and its own host.
/// </summary>
[NonParallelizable]
public sealed class Pages_specs : IAsyncDisposable
{
    private static readonly Release Dvd = Release("Debian 13.2 amd64 DVD-1");
    private static readonly Release Netinst = Release("Debian 13.2 netinst", indexer: Private);
    private static readonly Release Lure = Release("Debian 13.2 password unlocker");

    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17").Build();

    [OneTimeSetUp]
    public Task StartenAsync() => postgres.StartAsync();

    [OneTimeTearDown]
    public async Task StoppenAsync() => await postgres.DisposeAsync();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => postgres.DisposeAsync();

    [Test]
    public async Task every_page_asks_for_the_password_but_the_health_check_and_the_stylesheet_do_not()
    {
        await using var zeef = Host();
        using var client = zeef.CreateAnonymousClient();

        foreach (var page in new[] { "/", "/Bezig", "/Quarantaine", "/Regels" })
        {
            using var response = await client.GetAsync(new Uri(page, UriKind.Relative));
            response.StatusCode.Should().Be(HttpStatusCode.Redirect);
            response.Headers.Location!.ToString().Should().Contain("/Aanmelden?ReturnUrl=");
        }

        using var health = await client.GetAsync(new Uri("/healthz", UriKind.Relative));
        health.StatusCode.Should().Be(HttpStatusCode.OK);
        using var css = await client.GetAsync(new Uri("/css/site.css", UriKind.Relative));
        css.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task a_wrong_password_is_refused_and_the_right_one_signs_in_for_a_year_and_only_goes_somewhere_local()
    {
        await using var zeef = Host();
        using var client = zeef.CreateAnonymousClient();

        using (var wrong = await client.SubmitAsync("/Aanmelden", "/Aanmelden", ("Wachtwoord", "fout")))
        {
            wrong.StatusCode.Should().Be(HttpStatusCode.OK);
            (await wrong.Content.ReadAsStringAsync()).Should().Contain("Dat wachtwoord klopt niet.");
        }

        using (var outside = await client.SubmitAsync("/Aanmelden", "/Aanmelden", ("Wachtwoord", zeef.Password), ("ReturnUrl", "https://elders.invalid/")))
        {
            outside.StatusCode.Should().Be(HttpStatusCode.Redirect);
            outside.Headers.Location!.ToString().Should().Be("/");
            var cookie = outside.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("zeef=", StringComparison.Ordinal));
            var expires = DateTime.Parse(cookie.Split("expires=")[1].Split(';')[0], CultureInfo.InvariantCulture);
            expires.Should().BeAfter(DateTime.UtcNow.AddDays(360), "a device stays signed in for a year");
        }

        using var again = await client.GetAsync(new Uri("/Aanmelden?ReturnUrl=%2FRegels", UriKind.Relative));
        again.Headers.Location!.ToString().Should().Be("/Regels", "a signed-in device skips the form");
    }

    [Test]
    public async Task a_search_shows_each_result_with_its_points_the_weak_ones_folded_and_why_others_fell_off()
    {
        await using var zeef = await SearchableAsync();
        using var client = await zeef.CreateSignedInClientAsync();

        var page = Html.Text(await SearchAsync(client));

        page.Should().Contain("2 indexers doorzocht · 2 goed of twijfel · 1 zwak · 1 afgekeurd");
        page.Should().Contain($"Goed · {Ranked(Netinst).Score}").And.Contain($"Twijfel · {Ranked(Dvd).Score}");
        page.Should().Contain($"Waarom {Ranked(Netinst).Score} punten?").And.Contain("Privétracker (PrivateHD)");
        page.Should().Contain("Toon 1 zwak resultaat");
        page.Should().Contain("Afgekeurd (1): waarom?").And.Contain("Verdacht woord in de titel: 'password'.");
    }

    [Test]
    public async Task a_search_with_one_silent_indexer_still_shows_the_rest_and_says_so()
    {
        await using var zeef = await SearchableAsync();
        var prowlarr = zeef.Prowlarr;
        prowlarr.SearchAsync("debian", Category.Software, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Contains(Private)), Arg.Any<CancellationToken>())
            .Returns(Result.WithMessages<IReadOnlyList<Release>>(ValidationMessage.Error("Prowlarr gaf geen antwoord op tijd.")));
        using var client = await zeef.CreateSignedInClientAsync();

        var page = await SearchAsync(client);

        page.Should().Contain("PrivateHD antwoordde niet; de rest is wel doorzocht.");
        page.Should().Contain(Dvd.Title);
    }

    [Test]
    public async Task a_chosen_result_runs_under_bezig_with_a_counter_until_it_is_cancelled()
    {
        await using var zeef = await SearchableAsync();
        using var client = await zeef.CreateSignedInClientAsync();
        var search = await SearchAsync(client);

        using (var chosen = await ChooseAsync(client, search, Netinst))
        {
            chosen.Headers.Location!.ToString().Should().Be("/Bezig");
        }

        var bezig = await client.PageAsync("/Bezig");
        Html.Text(bezig).Should().Contain(Netinst.Title).And.Contain("Bestandslijst ophalen").And.Contain("1 bezig", "the tab counts it");
        bezig.Should().Contain("http-equiv=\"refresh\"");

        var id = Html.Hidden(bezig, "id").Single();
        using (var cancelled = await client.SubmitAsync("/Bezig", "/Bezig?handler=Annuleren", ("id", id)))
        {
            cancelled.StatusCode.Should().Be(HttpStatusCode.Redirect);
        }

        bezig = await client.PageAsync("/Bezig");
        Html.Text(bezig).Should().Contain("Er loopt niets.").And.Contain("Geannuleerd");
        bezig.Should().NotContain("http-equiv=\"refresh\"");
        await zeef.Torrents.ReceivedWithAnyArgs(1).RemoveAsync(default!, default, default);
    }

    [Test]
    public async Task a_rejected_download_offers_the_next_result_of_the_same_search()
    {
        await using var zeef = await SearchableAsync();
        using var client = await zeef.CreateSignedInClientAsync();
        var search = await SearchAsync(client);
        (await ChooseAsync(client, search, Netinst)).Dispose();
        await zeef.WithAsync<ISoftwareDownloadRepository>(async downloads =>
        {
            var id = Html.Hidden(await client.PageAsync("/Bezig"), "id").Single();
            var download = (await downloads.LoadAsync(SoftwareDownloadId.Create((Uuid)Guid.Parse(id)))).Value;
            var rejected = download
                .Inspected([File(0, "setup.exe.lnk", 1024)], new FileListVerdict { Accepted = false, Reasons = ["Verboden bestandstype (.lnk): setup.exe.lnk"] }).Value;
            (await downloads.SaveAsync(rejected)).IsValid.Should().BeTrue();
        });

        var bezig = await client.PageAsync("/Bezig");
        bezig.Should().Contain("Verboden bestandstype (.lnk): setup.exe.lnk");
        bezig.Should().Contain($"Probeer de volgende (Twijfel · {Ranked(Dvd).Score})").And.Contain(Dvd.Title);

        using (var next = await client.SubmitAsync(
            "/Bezig",
            "/Bezig?handler=Volgende",
            ("zoekopdracht", Html.Hidden(bezig, "zoekopdracht").Single()),
            ("index", Html.Hidden(bezig, "index").Single())))
        {
            next.StatusCode.Should().Be(HttpStatusCode.Redirect);
        }

        var after = Html.Text(await client.PageAsync("/Bezig"));
        after.Should().Contain("1 bezig").And.Contain(Netinst.Title, "the rejection stays in view");
        after.Should().NotContain("Probeer de volgende", "both results of the search are tried");
    }

    [Test]
    public async Task quarantine_releases_what_could_not_be_scanned_and_only_wipes_a_virus()
    {
        await using var zeef = Host();
        await zeef.WithAsync<ISoftwareDownloadRepository>(async downloads =>
        {
            (await downloads.SaveAsync(Quarantined("Krita 5.3.1 Portable", releasable: true, "Niet te scannen (archief, 3 GB, boven de grens van ClamAV): krita.zip"))).IsValid.Should().BeTrue();
            (await downloads.SaveAsync(Quarantined("Krita 5.3.1 Cracked", releasable: false, "ClamAV vond Win.Trojan.Agent in setup.exe"))).IsValid.Should().BeTrue();
        });
        using var client = await zeef.CreateSignedInClientAsync();

        var page = await client.PageAsync("/Quarantaine");
        Html.Text(page).Should().Contain("2 in quarantaine");
        var unscannableCard = Html.Card(page, "Krita 5.3.1 Portable");
        var virusCard = Html.Card(page, "Krita 5.3.1 Cracked");
        Html.Text(unscannableCard).Should().Contain("Niet te scannen").And.Contain("Wordt over 14 dagen gewist").And.Contain("Toch vrijgeven");
        Html.Text(virusCard).Should().Contain("Virus gevonden").And.Contain("Kan niet vrijgegeven worden · wordt over 14 dagen gewist").And.NotContain("Toch vrijgeven");
        var unscannable = Html.Hidden(unscannableCard, "id").Distinct().Single();
        var virus = Html.Hidden(virusCard, "id").Single();

        using (var refused = await client.SubmitAsync("/Quarantaine", "/Quarantaine?handler=Vrijgeven", ("id", virus)))
        {
            refused.StatusCode.Should().Be(HttpStatusCode.OK);
            WebUtility.HtmlDecode(await refused.Content.ReadAsStringAsync()).Should().Contain("ClamAV vond een virus: deze release wordt nooit vrijgegeven.");
        }

        (await client.SubmitAsync("/Quarantaine", "/Quarantaine?handler=Vrijgeven", ("id", unscannable))).Dispose();
        (await client.SubmitAsync("/Quarantaine", "/Quarantaine?handler=Wissen", ("id", virus))).Dispose();

        page = Html.Text(await client.PageAsync("/Quarantaine"));
        page.Should().Contain("Wordt vrijgegeven").And.Contain("Gaat zo naar Software/Krita 5.3.1 Portable.").And.NotContain("Krita 5.3.1 Cracked");
        await zeef.Library.ReceivedWithAnyArgs(1).PurgeAsync(default, default);
    }

    [Test]
    public async Task the_rules_page_rates_indexers_and_keeps_words_and_thresholds()
    {
        await using var zeef = Host();
        var prowlarr = zeef.Prowlarr;
        prowlarr.IndexersAsync(Arg.Any<CancellationToken>()).Returns(Indexers());
        using var client = await zeef.CreateSignedInClientAsync();

        var page = await client.PageAsync("/Regels");
        page.Should().Contain("LinuxTracker").And.Contain("PrivateHD").And.Contain("password");

        using (var saved = await client.SubmitAsync("/Regels", "/Regels", [.. Rules(), ("NieuwWoord", "keygen"), ("wegWoord", "survey")]))
        {
            saved.StatusCode.Should().Be(HttpStatusCode.Redirect);
        }

        page = await client.PageAsync("/Regels");
        page.Should().Contain("Opgeslagen.").And.Contain("keygen").And.NotContain(">survey<");
        await zeef.WithAsync<IRuleSetStore>(async rules =>
        {
            var stored = await rules.LoadAsync();
            stored.TierOf(Curated).Should().Be(IndexerTier.Curated);
            stored.TierOf(Private).Should().Be(IndexerTier.Private);
            stored.BlockedWords.Should().Contain("keygen").And.NotContain("survey");
        });

        using var refused = await client.SubmitAsync("/Regels", "/Regels", [.. Rules(green: 20)]);
        refused.StatusCode.Should().Be(HttpStatusCode.OK);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("Groen vanaf moet hoger zijn dan oranje vanaf.");
    }

    [Test]
    public async Task without_prowlarr_the_rules_page_says_so_and_keeps_the_ratings()
    {
        await using var zeef = Host();
        await zeef.WithAsync<IRuleSetStore>(rules => rules.SaveAsync(Fixtures.Rules));
        var prowlarr = zeef.Prowlarr;
        prowlarr.IndexersAsync(Arg.Any<CancellationToken>())
            .Returns(Result.WithMessages<IReadOnlyList<Indexer>>(ValidationMessage.Error("Prowlarr is niet bereikbaar.")));
        using var client = await zeef.CreateSignedInClientAsync();

        (await client.PageAsync("/Regels")).Should().Contain("De indexers konden niet uit Prowlarr komen: Prowlarr is niet bereikbaar.");
        (await client.SubmitAsync("/Regels", "/Regels", ("MinimumSeeders", "8"), ("GroenVanaf", "50"), ("OranjeVanaf", "25"))).Dispose();

        await zeef.WithAsync<IRuleSetStore>(async rules =>
        {
            var stored = await rules.LoadAsync();
            stored.MinimumSeeders.Should().Be(8);
            stored.TierOf(Private).Should().Be(IndexerTier.Private);
        });
    }

    private static (string Name, string Value)[] Rules(int green = 50)
        => [("Tiers[1]", "Curated"), ("Tiers[2]", "Private"), ("Woorden", "password"), ("Woorden", "survey"), ("MinimumSeeders", "5"), ("GroenVanaf", green.ToString(CultureInfo.InvariantCulture)), ("OranjeVanaf", "25")];

    private static Result<IReadOnlyList<Indexer>> Indexers()
        => Result.For<IReadOnlyList<Indexer>>(
        [
            new Indexer { Id = Curated, Name = "LinuxTracker", Enabled = true },
            new Indexer { Id = Private, Name = "PrivateHD", Enabled = true },
        ]);

    private static async Task<string> SearchAsync(HttpClient client)
    {
        using var searched = await client.SubmitAsync("/", "/?handler=Zoeken", ("q", "debian"), ("c", "Software"));
        searched.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var location = searched.Headers.Location!.ToString();
        location.Should().StartWith("/?zoekopdracht=");
        return await client.PageAsync(location);
    }

    private static async Task<HttpResponseMessage> ChooseAsync(HttpClient client, string search, Release release)
    {
        var place = Html.Hidden(search, "index")[Array.IndexOf(Titles(search), release.Title)];
        var id = Html.Hidden(search, "zoekopdracht")[0];
        return await client.SubmitAsync($"/?zoekopdracht={id}", "/?handler=Downloaden", ("zoekopdracht", id), ("index", place));
    }

    private static string[] Titles(string page)
        => [.. System.Text.RegularExpressions.Regex.Matches(page, """<p class="titel">([^<]+)</p>""", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1)).Select(m => m.Groups[1].Value)];

    private static SoftwareDownload Quarantined(string title, bool releasable, string reason)
        => SoftwareDownload.Choose("krita", Category.Software, Ranked(Release(title))).Value
            .TorrentAdded(Guid.NewGuid().ToString("N")).Value
            .Inspected([File(0, "krita.zip", 1 << 20)], new FileListVerdict { Accepted = true }).Value
            .DownloadStarted().Value
            .DownloadCompleted("/data/@Downloads/complete/software").Value
            .Scanned([], new ScanVerdict { Clean = false, Releasable = releasable, Reasons = [reason] }).Value;

    private async Task<ZeefWebApplicationFactory> SearchableAsync()
    {
        var zeef = Host();
        await zeef.WithAsync<IRuleSetStore>(rules => rules.SaveAsync(Fixtures.Rules));
        zeef.Prowlarr.IndexersAsync(Arg.Any<CancellationToken>()).Returns(Indexers());
        var weak = Release("Debian 13.2 live", seeders: 2000) with { PublishedOn = Clock.UtcNow().AddHours(-1) };
        zeef.Prowlarr.SearchAsync("debian", Category.Software, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Contains(Curated)), Arg.Any<CancellationToken>())
            .Returns(Result.For<IReadOnlyList<Release>>([Dvd, Lure, weak]));
        zeef.Prowlarr.SearchAsync("debian", Category.Software, Arg.Is<IReadOnlyCollection<int>>(ids => ids.Contains(Private)), Arg.Any<CancellationToken>())
            .Returns(Result.For<IReadOnlyList<Release>>([Netinst]));
        return zeef;
    }

    private ZeefWebApplicationFactory Host()
    {
        var database = $"zeef_{Guid.NewGuid():N}";
        using (var connection = new NpgsqlConnection(postgres.GetConnectionString()))
        {
            connection.Open();
            using var command = new NpgsqlCommand($"CREATE DATABASE {database}", connection);
            command.ExecuteNonQuery();
        }

        return new ZeefWebApplicationFactory(new NpgsqlConnectionStringBuilder(postgres.GetConnectionString()) { Database = database }.ConnectionString);
    }
}
