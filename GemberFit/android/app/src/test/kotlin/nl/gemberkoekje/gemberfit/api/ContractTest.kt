package nl.gemberkoekje.gemberfit.api

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

/**
 * The app speaks the backend's contract: backend/samples/ingest.json, plan.json, events.json and
 * exercises.json, which the backend's own specs load.
 */
class ContractTest {
    private val sample = File("../../backend/samples/ingest.json").readText()
    private val planSample = File("../../backend/samples/plan.json").readText()
    private val eventsSample = File("../../backend/samples/events.json").readText()
    private val exercisesSample = File("../../backend/samples/exercises.json").readText()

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
        assertEquals(PlanKind.Outdoor, plan.kind)
        assertEquals(listOf(ReasonTone.Normal, ReasonTone.Lowers, ReasonTone.Note), plan.reasons.map { it.tone })
        assertEquals(SessionVariant.Proposal, plan.session.variant)
        assertEquals(SessionVariant.Lighter, plan.lighter.variant)
        assertEquals("pull-ring-apart", plan.session.items[2].exercise.id)
        assertEquals("pull-prone-y", plan.session.items[2].easier.id)
        assertEquals(Metric.Seconds, plan.session.items[4].exercise.metric)
        assertEquals(PlanStepKind.WarmUp, plan.session.steps.first().kind)
        assertEquals(PlanStepKind.CoolDown, plan.session.steps.last().kind)
    }

    @Test
    fun the_backend_plan_sample_reads_with_its_walk_weather_and_week() {
        val plan = ApiJson.decodeFromString(PlanDto.serializer(), planSample)

        assertEquals(SessionVariant.Walk, plan.walk.variant)
        assertEquals(18, plan.walk.minutes)
        assertEquals(listOf(WalkPace.Easy, WalkPace.Brisk), plan.walk.stretches.take(2).map { it.pace })
        assertEquals(plan.walk.seconds, plan.walk.stretches.sumOf { it.seconds })
        assertEquals(SessionVariant.LighterWalk, plan.lighterWalk.variant)
        assertEquals("Droog de hele dag · 6°C", plan.weather)
        assertEquals(3, plan.week.strengthTarget)
        assertEquals(
            listOf(WeekDayKind.Walk, WeekDayKind.Walk, WeekDayKind.Strength, WeekDayKind.Strength, WeekDayKind.Walk, WeekDayKind.Walk, WeekDayKind.Strength),
            plan.week.days.map { it.kind },
        )
        assertEquals(DayWeather.Wet, plan.week.days[2].weather)
    }

    @Test
    fun every_exercise_in_the_plan_sample_says_how_it_is_done() {
        val plan = ApiJson.decodeFromString(PlanDto.serializer(), planSample)
        val session = plan.session
        val exercises = session.items.flatMap { listOf(it.exercise, it.easier) } + session.warmUp + session.coolDown

        for (exercise in exercises) {
            assertTrue(exercise.id, exercise.setup.isNotBlank())
            assertTrue(exercise.id, exercise.steps.size in 2..4)
            assertTrue(exercise.id, exercise.watch.size in 1..2)
        }
    }

    @Test
    fun the_backend_exercises_sample_reads_by_ladder_with_one_current_rung_each() {
        val list = ApiJson.decodeFromString(ExerciseListDto.serializer(), exercisesSample)

        assertEquals(32, list.exercises.size)
        assertEquals(ExercisePattern.entries.drop(1), list.exercises.map { it.pattern }.distinct())
        assertEquals(8, list.exercises.count { it.current })
        val pull = list.exercises.filter { it.pattern == ExercisePattern.Pull }
        assertEquals("pull-ring-apart", pull.single { it.current }.id)
        assertEquals(Equipment.BandWithDoorAnchor, pull[2].equipment)
        assertFalse(pull[2].available)
        assertEquals(listOf("Op bed"), list.exercises.filter { it.id == "hinge-bridge" }.map { it.where })
    }

    @Test
    fun the_backend_exercises_sample_writes_back_unchanged() {
        val list = ApiJson.decodeFromString(ExerciseListDto.serializer(), exercisesSample)

        val written = ApiJson.encodeToJsonElement(ExerciseListDto.serializer(), list)

        assertEquals(ApiJson.parseToJsonElement(exercisesSample), written)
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

        assertEquals(listOf(SessionOutcome.Completed, SessionOutcome.Stopped, SessionOutcome.Completed), events.sessions.map { it.outcome })
        assertEquals(listOf(SessionVariant.Proposal, SessionVariant.Lighter, SessionVariant.Walk), events.sessions.map { it.variant })
        assertEquals(SetLogDto("core-wall-plank", 12, 12), events.sessions[0].exercises[4].sets.single())
        assertEquals(SessionStopDto(StopReason.Breath, 250, "legs-sit-stand-hands"), events.sessions[1].stop)
        assertEquals("2026-12-08T12:00:00+01:00", events.feelFines.single().at)
        assertEquals(StretchLogDto(WalkPace.Easy, 120, 120), events.sessions[2].stretches[5])
        assertEquals(610, events.sessions[2].easyFromSecond)
    }

    @Test
    fun the_backend_events_sample_writes_back_unchanged() {
        val events = ApiJson.decodeFromString(EventsRequest.serializer(), eventsSample)

        val written = ApiJson.encodeToJsonElement(EventsRequest.serializer(), events)

        assertEquals(ApiJson.parseToJsonElement(eventsSample), written)
    }

    @Test
    fun a_plan_kind_this_app_does_not_know_reads_as_none() {
        val plan = ApiJson.decodeFromString(PlanDto.serializer(), """{"date":"2026-12-08","kind":"cycling","route":{}}""")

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
