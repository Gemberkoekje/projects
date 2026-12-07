package nl.gemberkoekje.gemberfit.plan

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.EventsReceipt
import nl.gemberkoekje.gemberfit.api.EventsRequest
import nl.gemberkoekje.gemberfit.api.FeelFineDto
import nl.gemberkoekje.gemberfit.api.SessionLogDto
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.Duration
import java.time.Instant

/** The queue in memory, as Room would keep it. */
private class FakeEventDao : EventDao {
    val rows = MutableStateFlow(listOf<EventRow>())

    override suspend fun add(row: EventRow) {
        rows.value = rows.value.filterNot { it.id == row.id } + row
    }

    override suspend fun queued(): List<EventRow> = rows.value.filter { it.sentAt == 0L }.sortedBy { it.createdAt }

    override suspend fun markSent(ids: List<String>, at: Long) {
        rows.value = rows.value.map { if (it.id in ids) it.copy(sentAt = at) else it }
    }

    override suspend fun forgetSentBefore(before: Long) {
        rows.value = rows.value.filterNot { it.sentAt > 0 && it.createdAt < before }
    }

    override suspend fun forget(id: String) {
        rows.value = rows.value.filterNot { it.id == id }
    }

    override fun all(): Flow<List<EventRow>> = rows
}

class EventQueueTest {
    private val dao = FakeEventDao()
    private val queue = EventQueue(dao)
    private val now = Instant.parse("2026-12-07T18:00:00Z")
    private val posted = mutableListOf<EventsRequest>()

    private fun session(id: String) = SessionLogDto(id = id, planDate = "2026-12-07")

    private fun answering(vararg results: ApiResult<EventsReceipt>): suspend (EventsRequest) -> ApiResult<EventsReceipt> {
        val answers = ArrayDeque(results.toList())
        return { request ->
            posted += request
            answers.removeFirst()
        }
    }

    @Test
    fun the_queue_leaves_in_one_batch_after_the_200() = runTest {
        queue.add(session("s-1"), now)
        queue.add(FeelFineDto("f-1", "2026-12-07T19:00:00+01:00"), now.plusSeconds(1))

        val stored = queue.send(answering(ApiResult.Ok(EventsReceipt(1, 1, 2))), { now })

        assertEquals(2, stored)
        assertEquals(listOf("s-1"), posted.single().sessions.map { it.id })
        assertEquals(listOf("f-1"), posted.single().feelFines.map { it.id })
        assertTrue(queue.all.first().all { it.sent })
        assertEquals(0, queue.send(answering(), { now }))
    }

    @Test
    fun without_the_server_everything_waits() = runTest {
        queue.add(session("s-1"), now)

        val stored = queue.send(answering(ApiResult.Unreachable("no route")), { now })

        assertEquals(0, stored)
        assertFalse(queue.all.first().single().sent)
    }

    @Test
    fun a_refused_batch_goes_one_by_one_and_only_the_refused_event_is_dropped() = runTest {
        queue.add(session("good"), now)
        queue.add(session("bad"), now.plusSeconds(1))

        val stored = queue.send(
            answering(
                ApiResult.Refused(400, "ended more than a day after it started"),
                ApiResult.Ok(EventsReceipt(1, 0, 2)),
                ApiResult.Refused(400, "ended more than a day after it started"),
            ),
            { now },
        )

        assertEquals(1, stored)
        assertEquals(listOf(2, 1, 1), posted.map { it.sessions.size })
        assertEquals(listOf("good"), queue.all.first().map { it.id })
    }

    @Test
    fun a_server_error_drops_nothing() = runTest {
        queue.add(session("s-1"), now)

        queue.send(answering(ApiResult.Refused(500, "")), { now })

        assertEquals(1, posted.size)
        assertEquals(listOf("s-1"), queue.all.first().map { it.id })
    }

    @Test
    fun sent_events_stay_a_week_for_vandaag() = runTest {
        queue.add(session("old"), now.minus(Duration.ofDays(8)))
        queue.send(answering(ApiResult.Ok(EventsReceipt(1, 0, 1))), { now.minus(Duration.ofDays(8)) })
        queue.add(session("new"), now)

        queue.send(answering(ApiResult.Ok(EventsReceipt(1, 0, 1))), { now })

        assertEquals(listOf("new"), queue.all.first().map { it.id })
    }
}
