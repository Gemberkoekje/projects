using GemberFit.Api.Auth;
using GemberFit.Api.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace GemberFit.test.Web;

/// <summary>The API over HTTP, with the store in memory: the token, the JSON contract and the answers.</summary>
public sealed class Api_specs
{
    /// <summary>
    /// One of each kind of record, as the phone will send them: the documented example in
    /// samples/ingest.json, so the example can't drift from the contract.
    /// </summary>
    private static readonly string EveryKind = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "ingest.json"));

    /// <summary>A completed and a stopped session, a walk and a "Ik voel me weer goed": the example in samples/events.json.</summary>
    private static readonly string SampleEvents = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "events.json"));

    /// <summary>A first plan with the fitness ring: the example in samples/plan.json, which the app's ContractTest reads.</summary>
    private static readonly string SamplePlan = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "plan.json"));

    /// <summary>The library with only the fitness ring switched on: the example in samples/exercises.json, which the app's ContractTest reads.</summary>
    private static readonly string SampleExercises = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "exercises.json"));

    [Test]
    public async Task healthz_answers_without_a_token()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var response = await client.GetAsync(new Uri("/healthz", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [TestCase(null)]
    [TestCase("Bearer wrong-token-0123456789-abcdefghijklmnop")]
    [TestCase("Basic " + Fixtures.Token)]
    [TestCase("Bearer ")]
    public async Task the_API_refuses_requests_without_the_device_token(string authorization)
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();
        if (authorization is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
        }

        using var status = await client.GetAsync(new Uri("/api/status", UriKind.Relative));
        using var ingest = await PostAsync(client, EveryKind);

        status.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        ingest.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        api.Store.Saves.Should().Be(0);
    }

    [Test]
    public async Task an_upload_with_every_kind_of_record_is_stored_as_sent()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var response = await PostAsync(client, EveryKind);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var receipt = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        receipt.RootElement.GetProperty("records").GetInt32().Should().Be(5);
        receipt.RootElement.GetProperty("stepHours").GetInt32().Should().Be(1);
        receipt.RootElement.GetProperty("deleted").GetInt32().Should().Be(1);

        var heartRate = api.Store.Records.OfType<HeartRate>().Single();
        heartRate.Start.Offset.Should().Be(TimeSpan.FromHours(1), "the record keeps its own zone offset");
        heartRate.Samples.Select(sample => sample.Bpm).Should().Equal(72, 131);
        api.Store.Records.OfType<RestingHeartRate>().Single().Bpm.Should().Be(66);
        api.Store.Records.OfType<HeartRateVariability>().Single().RmssdMillis.Should().Be(41.5);
        api.Store.Records.OfType<SleepSession>().Single().Stages.Select(stage => stage.Stage).Should().Equal(5, 4);
        api.Store.Records.OfType<ExerciseSession>().Single().Should().Match<ExerciseSession>(exercise => exercise.ExerciseType == 79 && exercise.Title == "Wandelen");
        api.Store.Hours.Single().LastStepEnd().Should().Be(new DateTimeOffset(2026, 12, 05, 08, 42, 00, TimeSpan.Zero));
    }

    [Test]
    public async Task an_invalid_upload_gets_a_400_with_the_reasons()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var response = await PostAsync(client, """{ "stepHours": [ { "start": "2026-12-05T08:30:00Z", "minutes": [ 1, 2 ] } ] }""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("whole hour").And.Contain("2 minutes");
        api.Store.Saves.Should().Be(0);
    }

    [Test]
    public async Task an_unknown_kind_of_record_gets_a_400()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var response = await PostAsync(client, """{ "records": [ { "type": "bloodPressure", "id": "bp-1", "origin": "x" } ] }""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        api.Store.Saves.Should().Be(0);
    }

    [Test]
    public async Task the_status_lists_every_kind_of_data()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);
        using var upload = await PostAsync(client, EveryKind);

        using var response = await client.GetAsync(new Uri("/api/status", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var status = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        using var lines = status.RootElement.GetProperty("types").EnumerateArray();
        var types = lines.ToDictionary(type => type.GetProperty("type").GetString(), type => type.GetProperty("count").GetInt32(), StringComparer.Ordinal);
        types.Should().BeEquivalentTo(new Dictionary<string, int>
        {
            ["heartRate"] = 1,
            ["restingHeartRate"] = 1,
            ["heartRateVariability"] = 1,
            ["sleep"] = 1,
            ["exercise"] = 1,
            ["steps"] = 1,
        });
    }

    [Test]
    public async Task the_model_endpoints_need_the_device_token()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var profile = await PutProfileAsync(client, """{ "age": 40 }""");
        using var metrics = await client.GetAsync(new Uri("/api/metrics", UriKind.Relative));
        using var recompute = await client.PostAsync(new Uri("/api/metrics/recompute", UriKind.Relative), content: null);

        profile.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        metrics.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        recompute.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task the_profile_sets_the_maximum_heart_rate_in_the_status()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var saved = await PutProfileAsync(client, """{ "age": 40, "maxHeartRateOverride": 0, "strengthPerWeek": 2 }""");
        using var response = await client.GetAsync(new Uri("/api/status", UriKind.Relative));

        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        api.Profiles.Profile.Should().Be(new Profile { Age = 40, StrengthPerWeek = 2 });
        using var status = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var max = status.RootElement.GetProperty("maxHeartRate");
        max.GetProperty("value").GetInt32().Should().Be(180);
        max.GetProperty("source").GetString().Should().Be("estimated");
    }

    [Test]
    public async Task the_profile_carries_the_equipment_switches()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var saved = await PutProfileAsync(client, """{ "age": 40, "strengthPerWeek": 3, "hasBand": true, "hasDoorAnchor": false, "hasRing": true, "hasMat": true }""");

        saved.StatusCode.Should().Be(HttpStatusCode.OK);
        api.Profiles.Profile.Should().Be(new Profile { Age = 40, StrengthPerWeek = 3, HasBand = true, HasRing = true, HasMat = true });
        using var body = JsonDocument.Parse(await saved.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("hasBand").GetBoolean().Should().BeTrue();
        body.RootElement.GetProperty("hasDoorAnchor").GetBoolean().Should().BeFalse();
    }

    [Test]
    public async Task a_profile_out_of_range_gets_a_400()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var response = await PutProfileAsync(client, """{ "age": 4 }""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("age");
        api.Profiles.Saves.Should().Be(0);
    }

    [Test]
    public async Task recomputing_twice_answers_with_the_same_fingerprint()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);
        using var upload = await PostAsync(client, EveryKind);

        using var first = JsonDocument.Parse(await RecomputeAsync(client));
        using var second = JsonDocument.Parse(await RecomputeAsync(client));

        first.RootElement.GetProperty("days").GetInt32().Should().BePositive();
        first.RootElement.GetProperty("from").GetString().Should().Be("2026-12-05");
        second.RootElement.GetProperty("fingerprint").GetString().Should().Be(first.RootElement.GetProperty("fingerprint").GetString());
        second.RootElement.GetProperty("modelVersion").GetInt32().Should().Be(DailyModel.Version);
    }

    [Test]
    public async Task the_metrics_come_back_per_day()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);
        using var upload = await PostAsync(client, EveryKind);
        await RecomputeAsync(client);

        using var response = await client.GetAsync(new Uri("/api/metrics?from=2026-12-05&to=2026-12-05", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var page = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        using var days = page.RootElement.GetProperty("days").EnumerateArray();
        var day = days.Single();
        day.GetProperty("date").GetString().Should().Be("2026-12-05");
        day.GetProperty("loadSource").GetString().Should().Be("heartRateAndSteps");
        day.GetProperty("modelVersion").GetInt32().Should().Be(DailyModel.Version);
    }

    [TestCase("from=5-12-2026")]
    [TestCase("from=2026-12-06&to=2026-12-05")]
    public async Task a_range_that_cannot_be_read_gets_a_400(string query)
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var response = await client.GetAsync(new Uri("/api/metrics?" + query, UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task new_data_runs_the_model_on_its_own()
    {
        using var api = new ApiFactory(recomputeDelaySeconds: 0.2);
        using var client = Authorized(api);

        using var upload = await PostAsync(client, EveryKind);

        for (var wait = 0; wait < 100 && api.Metrics.Replacements == 0; wait++)
        {
            await Task.Delay(100);
        }

        api.Metrics.Replacements.Should().Be(1);
        api.Metrics.Rows.Should().NotBeEmpty();
    }

    [Test]
    public async Task the_plan_endpoints_need_the_device_token()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var plan = await client.GetAsync(new Uri("/api/plan", UriKind.Relative));
        using var events = await PostEventsAsync(client, SampleEvents);

        plan.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        events.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        api.Events.Saves.Should().Be(0);
    }

    [Test]
    public async Task the_plan_is_made_when_the_phone_asks_for_it()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var response = await client.GetAsync(new Uri("/api/plan", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var plan = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = plan.RootElement;
        root.GetProperty("version").GetInt32().Should().Be(1);
        root.GetProperty("kind").GetString().Should().Be("indoor", "without a forecast every day is indoor");
        root.GetProperty("headline").GetString().Should().Be("Gewone training");
        root.GetProperty("reasons")[0].GetProperty("tone").GetString().Should().Be("note");
        var session = root.GetProperty("session");
        session.GetProperty("minutes").GetInt32().Should().Be(10);
        session.GetProperty("warmUp").GetProperty("name").GetString().Should().Be("Marcheren op de plaats");
        session.GetProperty("items")[0].GetProperty("exercise").GetProperty("metric").GetString().Should().Be("reps");
        var wall = session.GetProperty("items")[0].GetProperty("exercise");
        wall.GetProperty("setup").GetString().Should().NotBeNullOrWhiteSpace();
        wall.GetProperty("steps").GetArrayLength().Should().Be(2);
        wall.GetProperty("watch").GetArrayLength().Should().Be(2);
        session.GetProperty("steps")[0].GetProperty("kind").GetString().Should().Be("warmUp");
        root.GetProperty("lighter").GetProperty("variant").GetString().Should().Be("lighter");
        root.GetProperty("walk").GetProperty("variant").GetString().Should().Be("walk");
        root.GetProperty("walk").GetProperty("stretches")[0].GetProperty("pace").GetString().Should().Be("easy");
        root.GetProperty("weather").GetString().Should().BeEmpty();
        root.GetProperty("week").GetProperty("days").GetArrayLength().Should().Be(7);
    }

    [Test]
    public void the_plan_sample_has_every_field_the_api_sends_and_no_other()
    {
        var options = new JsonSerializerOptions { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
        ApiJson.Configure(options);

        var plan = JsonSerializer.Deserialize<Plan>(SamplePlan, options);

        JsonNode.DeepEquals(JsonSerializer.SerializeToNode(plan, options), JsonNode.Parse(SamplePlan)).Should().BeTrue(
            "read and written again, the sample must come out the same, so it can't drift from the contract");
    }

    [Test]
    public async Task the_exercises_need_the_device_token()
    {
        using var api = new ApiFactory();
        using var client = api.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/exercises", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task the_exercises_sample_is_what_the_api_answers_with_the_fitness_ring()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);
        using var saved = await PutProfileAsync(client, """{ "age": 40, "hasRing": true }""");

        using var response = await client.GetAsync(new Uri("/api/exercises", UriKind.Relative));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonNode.DeepEquals(JsonNode.Parse(await response.Content.ReadAsStringAsync()), JsonNode.Parse(SampleExercises)).Should().BeTrue(
            "samples/exercises.json is the API's answer, so the app's ContractTest reads the real contract");
    }

    [Test]
    public async Task events_are_stored_as_sent_and_a_resend_changes_nothing()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var first = await PostEventsAsync(client, SampleEvents);
        using var second = await PostEventsAsync(client, SampleEvents);

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        using var receipt = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        receipt.RootElement.GetProperty("sessions").GetInt32().Should().Be(3);
        receipt.RootElement.GetProperty("feelFines").GetInt32().Should().Be(1);
        receipt.RootElement.GetProperty("planVersion").GetInt32().Should().BePositive();

        var stored = api.Events.Events;
        stored.Sessions.Should().HaveCount(3);
        stored.FeelFines.Should().ContainSingle();
        var completed = stored.Sessions[0];
        completed.Variant.Should().Be(SessionVariant.Proposal);
        completed.StartedAt.Offset.Should().Be(TimeSpan.FromHours(1));
        completed.Exercises.Single(exercise => exercise.ExerciseId == "core-wall-plank").Sets.Single().Should().Be(
            new SetLog { ExerciseId = "core-wall-plank", Target = 12, Done = 12 });
        completed.ReceivedOn.Should().NotBe(default);
        stored.Sessions[1].Stop.Should().Be(new SessionStop { Reason = StopReason.Breath, AtSecond = 250, ExerciseId = "legs-sit-stand-hands" });
        var walk = stored.Sessions[2];
        walk.Should().BeEquivalentTo(new { Variant = SessionVariant.Walk, PlannedMinutes = 18, EasyFromSecond = 610 });
        walk.Stretches.Select(stretch => stretch.Pace).Should().Equal(
            WalkPace.Easy, WalkPace.Brisk, WalkPace.Easy, WalkPace.Brisk, WalkPace.Easy, WalkPace.Easy, WalkPace.Easy);
        walk.Exercises.Should().BeEmpty();
    }

    [Test]
    public async Task an_invalid_event_gets_a_400_and_nothing_is_stored()
    {
        using var api = new ApiFactory();
        using var client = Authorized(api);

        using var response = await PostEventsAsync(client, """{ "feelFines": [ { "id": "fine-1" } ] }""");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("time it was tapped");
        api.Events.Saves.Should().Be(0);
    }

    private static HttpClient Authorized(ApiFactory api)
    {
        var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Fixtures.Token);
        return client;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PostAsync(new Uri("/api/ingest", UriKind.Relative), content);
    }

    private static async Task<HttpResponseMessage> PostEventsAsync(HttpClient client, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PostAsync(new Uri("/api/events", UriKind.Relative), content);
    }

    private static async Task<HttpResponseMessage> PutProfileAsync(HttpClient client, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PutAsync(new Uri("/api/profile", UriKind.Relative), content);
    }

    private static async Task<string> RecomputeAsync(HttpClient client)
    {
        using var response = await client.PostAsync(new Uri("/api/metrics/recompute", UriKind.Relative), content: null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>
    /// The real API, with the device token of <see cref="Fixtures.Token"/> and the store in memory.
    /// Any public type of the API assembly can name its entry point; <see cref="DeviceToken"/> does.
    /// </summary>
    private sealed class ApiFactory(double recomputeDelaySeconds = 30) : WebApplicationFactory<DeviceToken>
    {
        public InMemoryHealthDataStore Store { get; } = new InMemoryHealthDataStore();

        public InMemoryProfileStore Profiles { get; } = new InMemoryProfileStore();

        public InMemoryDailyMetricsStore Metrics { get; } = new InMemoryDailyMetricsStore();

        public InMemoryPlanStore Plans { get; } = new InMemoryPlanStore();

        public InMemoryEventStore Events { get; } = new InMemoryEventStore();

        public InMemoryForecastStore Forecasts { get; } = new InMemoryForecastStore();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:Postgres", "Host=localhost;Database=never-opened");
            builder.UseSetting("Auth:DeviceToken", Fixtures.Token);
            builder.UseSetting("Model:RecomputeDelaySeconds", recomputeDelaySeconds.ToString(CultureInfo.InvariantCulture));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IHealthDataStore>();
                services.AddScoped<IHealthDataStore>(_ => Store);
                services.RemoveAll<IProfileStore>();
                services.AddScoped<IProfileStore>(_ => Profiles);
                services.RemoveAll<IDailyMetricsStore>();
                services.AddScoped<IDailyMetricsStore>(_ => Metrics);
                services.RemoveAll<IPlanStore>();
                services.AddScoped<IPlanStore>(_ => Plans);
                services.RemoveAll<IEventStore>();
                services.AddScoped<IEventStore>(_ => Events);
                services.RemoveAll<IForecastStore>();
                services.AddScoped<IForecastStore>(_ => Forecasts);
            });
        }
    }
}
