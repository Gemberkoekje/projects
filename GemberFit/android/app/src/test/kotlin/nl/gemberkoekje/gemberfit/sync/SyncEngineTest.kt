package nl.gemberkoekje.gemberfit.sync

import kotlinx.coroutines.test.runTest
import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.IngestReceipt
import nl.gemberkoekje.gemberfit.health.RecordChange
import nl.gemberkoekje.gemberfit.health.RecordChanges
import nl.gemberkoekje.gemberfit.health.StepChanges
import nl.gemberkoekje.gemberfit.health.TimeSpan
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.Duration
import java.time.Instant

class SyncEngineTest {
    private val now = Instant.parse("2026-12-06T10:30:00Z")
    private val source = FakeHealthSource()
    private val api = FakeApi()
    private val state = MemoryState()
    private val engine = SyncEngine(source, api, state) { now }

    private fun started() {
        state.recordsToken = "r1"
        state.stepsToken = "s1"
    }

    @Test
    fun start_takes_both_tokens_and_backfills_from_the_next_whole_hour() = runTest {
        assertEquals(SyncEngine.Outcome.Done, engine.start())

        assertEquals("new-r1", state.recordsToken)
        assertEquals("new-s2", state.stepsToken)
        assertEquals(Instant.parse("2026-12-06T11:00:00Z"), state.backfillFrom)
        assertEquals(state.backfillFrom, state.backfillCursor)
    }

    @Test
    fun sync_before_start_does_nothing() = runTest {
        assertEquals(SyncEngine.Outcome.NotStarted, engine.syncChanges())
        assertTrue(api.sent.isEmpty())
    }

    @Test
    fun backfill_goes_back_a_week_at_a_time_and_stops_after_eight_empty_weeks() = runTest {
        source.records += resting("week-1", Instant.parse("2026-12-01T07:00:00Z"))
        source.records += resting("week-4", Instant.parse("2026-11-10T07:00:00Z"))
        val progress = mutableListOf<SyncEngine.Progress>()

        assertEquals(SyncEngine.Outcome.Done, engine.backfill { progress += it })

        assertEquals(listOf("week-1", "week-4"), api.sentIds)
        assertEquals(2, api.sent.size)
        assertEquals(12, progress.size)
        assertTrue(state.backfillDone)
        assertEquals(Instant.parse("2026-11-10T07:00:00Z"), state.earliestData)
        assertEquals(state.backfillFrom!!.minus(Duration.ofDays(12L * 7)), state.backfillCursor)
    }

    @Test
    fun backfill_stops_after_a_year_of_data() = runTest {
        for (day in 0L until 400L) source.records += resting("day-$day", now.minus(Duration.ofDays(day)))

        engine.backfill()

        assertTrue(state.backfillDone)
        assertEquals(state.backfillFrom!!.minus(SyncEngine.MAX_HISTORY), state.backfillCursor)
        assertEquals(52, api.sent.size)
    }

    @Test
    fun backfill_goes_on_where_a_failed_upload_stopped() = runTest {
        source.records += resting("week-1", Instant.parse("2026-12-01T07:00:00Z"))
        source.records += resting("week-2", Instant.parse("2026-11-25T07:00:00Z"))
        api.answers += ApiResult.Ok(IngestReceipt(1, 0, 0))
        api.answers += ApiResult.Unreachable("no route")

        val first = engine.backfill()
        val cursorAfterFailure = state.backfillCursor
        val second = engine.backfill()

        assertEquals(SyncEngine.Outcome.Failed(SyncEngine.Failure.Unreachable("no route")), first)
        assertEquals(state.backfillFrom!!.minus(SyncEngine.WEEK), cursorAfterFailure)
        assertEquals(SyncEngine.Outcome.Done, second)
        assertEquals(listOf("week-1", "week-2", "week-2"), api.sentIds)
    }

    @Test
    fun backfill_sends_hours_of_steps_with_their_minutes() = runTest {
        source.steps[Instant.parse("2026-12-05T08:40:00Z")] = 95
        source.steps[Instant.parse("2026-12-05T08:41:00Z")] = 102

        engine.backfill()

        val hour = api.sent.single().stepHours.single()
        assertEquals("2026-12-05T08:00:00.000Z", hour.start)
        assertEquals(60, hour.minutes.size)
        assertEquals(95, hour.minutes[40])
        assertEquals(102, hour.minutes[41])
        assertEquals(197, hour.minutes.sum())
    }

    @Test
    fun changes_are_sent_collapsed_and_the_token_moves_on() = runTest {
        started()
        source.recordPages["r1"] = RecordChanges(
            changes = listOf(
                RecordChange.Upsert(resting("a", now)),
                RecordChange.Upsert(resting("b", now)),
                RecordChange.Delete("a"),
                RecordChange.Delete("c"),
            ),
            nextToken = "r2",
            hasMore = false,
            expired = false,
        )

        assertEquals(SyncEngine.Outcome.Done, engine.syncChanges())

        val request = api.sent.single()
        assertEquals(listOf("b"), request.records.map { it.id })
        assertEquals(listOf("a", "c"), request.deleted)
        assertEquals("r2", state.recordsToken)
    }

    @Test
    fun a_failed_upload_keeps_the_token_so_the_retry_sends_the_same_changes() = runTest {
        started()
        source.recordPages["r1"] = RecordChanges(listOf(RecordChange.Upsert(resting("a", now))), "r2", hasMore = false, expired = false)
        api.answers += ApiResult.Unreachable("timeout")

        val first = engine.syncChanges()
        val tokenAfterFailure = state.recordsToken
        val second = engine.syncChanges()

        assertEquals(SyncEngine.Outcome.Failed(SyncEngine.Failure.Unreachable("timeout")), first)
        assertEquals("r1", tokenAfterFailure)
        assertEquals(SyncEngine.Outcome.Done, second)
        assertEquals(listOf("a", "a"), api.sentIds)
        assertEquals("r2", state.recordsToken)
    }

    @Test
    fun a_wrong_device_token_stops_the_sync() = runTest {
        started()
        source.recordPages["r1"] = RecordChanges(listOf(RecordChange.Upsert(resting("a", now))), "r2", hasMore = false, expired = false)
        api.answers += ApiResult.Unauthorized

        assertEquals(SyncEngine.Outcome.Failed(SyncEngine.Failure.Unauthorized), engine.syncChanges())
        assertEquals("r1", state.recordsToken)
    }

    @Test
    fun pages_of_changes_are_followed_to_the_end() = runTest {
        started()
        source.recordPages["r1"] = RecordChanges(listOf(RecordChange.Upsert(resting("a", now))), "r2", hasMore = true, expired = false)
        source.recordPages["r2"] = RecordChanges(listOf(RecordChange.Upsert(resting("b", now))), "r3", hasMore = false, expired = false)

        engine.syncChanges()

        assertEquals(listOf("a", "b"), api.sentIds)
        assertEquals("r3", state.recordsToken)
    }

    @Test
    fun large_changes_go_in_pieces_with_the_deletions_last() = runTest {
        started()
        val upserts = (1..1200).map { RecordChange.Upsert(resting("r$it", now)) }
        source.recordPages["r1"] = RecordChanges(upserts + RecordChange.Delete("gone"), "r2", hasMore = false, expired = false)

        engine.syncChanges()

        assertEquals(listOf(500, 500, 200), api.sent.map { it.records.size })
        assertEquals(listOf(emptyList(), emptyList(), listOf("gone")), api.sent.map { it.deleted })
    }

    @Test
    fun an_expired_records_token_takes_a_new_token_and_reads_the_last_30_days() = runTest {
        started()
        source.recordPages["r1"] = RecordChanges(emptyList(), "r1", hasMore = false, expired = true)
        source.records += resting("recent", now.minus(Duration.ofDays(10)))
        source.records += resting("old", now.minus(Duration.ofDays(40)))

        assertEquals(SyncEngine.Outcome.Done, engine.syncChanges())

        assertEquals(listOf("recent"), api.sentIds)
        assertEquals("new-r1", state.recordsToken)
    }

    @Test
    fun changed_steps_send_the_hours_they_touch_including_empty_minutes() = runTest {
        started()
        source.stepPages["s1"] = StepChanges(
            changed = listOf(TimeSpan(Instant.parse("2026-12-06T08:50:00Z"), Instant.parse("2026-12-06T09:10:00Z"))),
            anyDeleted = false,
            nextToken = "s2",
            hasMore = false,
            expired = false,
        )
        source.steps[Instant.parse("2026-12-06T08:55:00Z")] = 40

        engine.syncChanges()

        val hours = api.sent.single().stepHours
        assertEquals(listOf("2026-12-06T08:00:00.000Z", "2026-12-06T09:00:00.000Z"), hours.map { it.start })
        assertEquals(40, hours[0].minutes.sum())
        assertEquals(0, hours[1].minutes.sum())
        assertEquals("s2", state.stepsToken)
    }

    @Test
    fun a_deleted_steps_record_sums_the_last_30_days_again() = runTest {
        started()
        source.stepPages["s1"] = StepChanges(emptyList(), anyDeleted = true, nextToken = "s2", hasMore = false, expired = false)

        engine.syncChanges()

        val hours = api.sent.flatMap { it.stepHours }
        assertEquals(30 * 24 + 1, hours.size)
        assertEquals("2026-11-06T10:00:00.000Z", hours.first().start)
        assertEquals("2026-12-06T10:00:00.000Z", hours.last().start)
        assertTrue(api.sent.all { it.stepHours.size <= SyncEngine.HOURS_PER_UPLOAD })
        assertEquals("s2", state.stepsToken)
    }

    @Test
    fun an_expired_steps_token_sums_the_last_30_days_under_a_new_token() = runTest {
        started()
        source.stepPages["s1"] = StepChanges(emptyList(), anyDeleted = false, nextToken = "s1", hasMore = false, expired = true)

        engine.syncChanges()

        assertEquals(30 * 24 + 1, api.sent.flatMap { it.stepHours }.size)
        assertEquals("new-s1", state.stepsToken)
    }

    @Test
    fun no_changes_send_nothing() = runTest {
        started()

        assertEquals(SyncEngine.Outcome.Done, engine.syncChanges())

        assertTrue(api.sent.isEmpty())
    }

    @Test
    fun a_health_connect_error_ends_the_run_without_moving_the_token() = runTest {
        started()
        source.failWith = SecurityException("permission withdrawn")

        val outcome = engine.syncChanges()

        assertEquals(SyncEngine.Outcome.Failed(SyncEngine.Failure.HealthConnect("permission withdrawn")), outcome)
        assertEquals("r1", state.recordsToken)
        assertNull(state.earliestData)
    }
}
