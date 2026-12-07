using JasperFx;
using Marten;
using Weasel.Core;

namespace GemberFit.infrastructure.MartenDb;

/// <summary>The one Marten set-up, shared by the API and the tests against a real PostgreSQL.</summary>
public static class MartenSetup
{
    /// <summary>Configures Marten as a document store (PLAN.md D2).</summary>
    /// <param name="options">The options to fill.</param>
    /// <param name="connectionString">The PostgreSQL connection string.</param>
    public static void Configure(StoreOptions options, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Connection(connectionString);
        options.AutoCreateSchemaObjects = AutoCreate.CreateOrUpdate;

        // Enums by name, so inserting a member never silently changes stored data.
        options.UseSystemTextJsonForSerialization(EnumStorage.AsString);

        // One table for every Health Connect record, keyed by Health Connect's id: a deletion from
        // Health Connect carries only the id, not the kind of record. The aliases are stored with
        // each row, so they must never change. A deletion only marks the row (mt_deleted), so "deleted
        // in Health Connect" stays apart from "never arrived"; Marten's queries leave marked rows out.
        options.Schema.For<HealthRecord>()
            .Identity(x => x.Id)
            .SoftDeleted()
            .AddSubClass<HeartRate>("heart_rate")
            .AddSubClass<RestingHeartRate>("resting_heart_rate")
            .AddSubClass<HeartRateVariability>("heart_rate_variability")
            .AddSubClass<SleepSession>("sleep_session")
            .AddSubClass<ExerciseSession>("exercise_session")
            .Index(x => x.End);

        options.Schema.For<StepsHour>().Identity(x => x.Id).Index(x => x.Start);

        // The model's output (PLAN.md D31): one row per local day, keyed by the date as text, and
        // replaced as a whole at every run, so never soft-deleted.
        options.Schema.For<DailyMetrics>().Identity(x => x.Id).DocumentAlias("daily_metrics");

        // The one profile the app sends (PLAN.md D30).
        options.Schema.For<ProfileDocument>().Identity(x => x.Id).DocumentAlias("profile");

        // Today's plan (PLAN.md D40): one per local day, keyed by the date as text.
        options.Schema.For<Plan>().Identity(x => x.Id).DocumentAlias("plan");

        // The phone's training events (D43), keyed by the ids the phone made, so a resend upserts.
        options.Schema.For<SessionLog>().Identity(x => x.Id).DocumentAlias("session_log").Index(x => x.StartedAt);
        options.Schema.For<FeelFine>().Identity(x => x.Id).DocumentAlias("feel_fine");

        // The latest forecast (PLAN.md D55): one document, replaced at every fetch.
        options.Schema.For<Forecast>().Identity(x => x.Id).DocumentAlias("forecast");
    }
}
