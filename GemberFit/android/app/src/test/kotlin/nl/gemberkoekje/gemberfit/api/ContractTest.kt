package nl.gemberkoekje.gemberfit.api

import org.junit.Assert.assertEquals
import org.junit.Test
import java.io.File

/**
 * The app speaks the backend's contract: backend/samples/ingest.json, plan.json and events.json,
 * which the backend's own specs load.
 */
class ContractTest {
    private val sample = File("../../backend/samples/ingest.json").readText()
    private val planSample = File("../../backend/samples/plan.json").readText()
    private val eventsSample = File("../../backend/samples/events.json").readText()

    @Test
    fun the_backend_sample_reads_as_every_kind_of_record() {
        val request = ApiJson.decodeFromString(IngestRequest.serializer(), sample)

        assertEquals(
            listOf(
                HeartRateDto::class,
                RestingHeartRateDto::class,
                HeartRateVariabilityDto::class,
                SleepDto::class,
                ExerciseDto::class,
            ),
            request.records.map { it::class },
        )
        assertEquals(60, request.stepHours.single().minutes.size)
        assertEquals(listOf("sample-gone-1"), request.deleted)
    }

    @Test
    fun the_backend_sample_writes_back_unchanged() {
        val request = ApiJson.decodeFromString(IngestRequest.serializer(), sample)

        val written = ApiJson.encodeToJsonElement(IngestRequest.serializer(), request)

        assertEquals(ApiJson.parseToJsonElement(sample), written)
    }

    @Test
    fun the_backend_plan_sample_reads_with_its_reasons_and_sessions() {
        val plan = ApiJson.decodeFromString(PlanDto.serializer(), planSample)

        assertEquals("2026-12-07", plan.date)
        assertEquals(PlanKind.Indoor, plan.kind)
        assertEquals(listOf(ReasonTone.Lowers, ReasonTone.Normal, ReasonTone.Note), plan.reasons.map { it.tone })
        assertEquals(SessionVariant.Proposal, plan.session.variant)
        assertEquals(SessionVariant.Lighter, plan.lighter.variant)
        assertEquals("pull-ring-apart", plan.session.items[2].exercise.id)
        assertEquals("pull-prone-y", plan.session.items[2].easier.id)
        assertEquals(Metric.Seconds, plan.session.items[4].exercise.metric)
        assertEquals(PlanStepKind.WarmUp, plan.session.steps.first().kind)
        assertEquals(PlanStepKind.CoolDown, plan.session.steps.last().kind)
    }

    @Test
    fun the_backend_plan_sample_writes_back_unchanged() {
        val plan = ApiJson.decodeFromString(PlanDto.serializer(), planSample)

        val written = ApiJson.encodeToJsonElement(PlanDto.serializer(), plan)

        assertEquals(ApiJson.parseToJsonElement(planSample), written)
    }

    @Test
    fun the_backend_events_sample_reads_with_a_completed_and_a_stopped_session() {
        val events = ApiJson.decodeFromString(EventsRequest.serializer(), eventsSample)

        assertEquals(listOf(SessionOutcome.Completed, SessionOutcome.Stopped), events.sessions.map { it.outcome })
        assertEquals(listOf(SessionVariant.Proposal, SessionVariant.Lighter), events.sessions.map { it.variant })
        assertEquals(SetLogDto("core-wall-plank", 12, 12), events.sessions[0].exercises[4].sets.single())
        assertEquals(SessionStopDto(StopReason.Breath, 250, "legs-sit-stand-hands"), events.sessions[1].stop)
        assertEquals("2026-12-08T12:00:00+01:00", events.feelFines.single().at)
    }

    @Test
    fun the_backend_events_sample_writes_back_unchanged() {
        val events = ApiJson.decodeFromString(EventsRequest.serializer(), eventsSample)

        val written = ApiJson.encodeToJsonElement(EventsRequest.serializer(), events)

        assertEquals(ApiJson.parseToJsonElement(eventsSample), written)
    }

    @Test
    fun a_plan_kind_this_app_does_not_know_reads_as_none() {
        val plan = ApiJson.decodeFromString(PlanDto.serializer(), """{"date":"2026-12-08","kind":"outdoor","route":{}}""")

        assertEquals(PlanKind.None, plan.kind)
        assertEquals("2026-12-08", plan.date)
    }

    @Test
    fun the_status_reads_with_a_kind_that_has_nothing_yet() {
        val text = """{"types":[{"type":"steps","count":0,"latest":"0001-01-01T00:00:00+00:00"}]}"""

        val status = ApiJson.decodeFromString(SyncStatus.serializer(), text)

        assertEquals(TypeStatus("steps", 0, "0001-01-01T00:00:00+00:00"), status.types.single())
    }
}
