using GemberFit.Api.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace GemberFit.test.Web;

/// <summary>The API over HTTP, with the store in memory: the token, the JSON contract and the answers.</summary>
public sealed class Api_specs
{
    /// <summary>
    /// One of each kind of record, as the phone will send them: the documented example in
    /// samples/ingest.json, so the example can't drift from the contract.
    /// </summary>
    private static readonly string EveryKind = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "ingest.json"));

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

    /// <summary>
    /// The real API, with the device token of <see cref="Fixtures.Token"/> and the store in memory.
    /// Any public type of the API assembly can name its entry point; <see cref="DeviceToken"/> does.
    /// </summary>
    private sealed class ApiFactory : WebApplicationFactory<DeviceToken>
    {
        public InMemoryHealthDataStore Store { get; } = new InMemoryHealthDataStore();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:Postgres", "Host=localhost;Database=never-opened");
            builder.UseSetting("Auth:DeviceToken", Fixtures.Token);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IHealthDataStore>();
                services.AddScoped<IHealthDataStore>(_ => Store);
            });
        }
    }
}
