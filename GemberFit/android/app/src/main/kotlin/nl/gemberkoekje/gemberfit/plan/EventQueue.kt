package nl.gemberkoekje.gemberfit.plan

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map
import kotlinx.serialization.SerializationException
import nl.gemberkoekje.gemberfit.api.ApiJson
import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.EventsReceipt
import nl.gemberkoekje.gemberfit.api.EventsRequest
import nl.gemberkoekje.gemberfit.api.FeelFineDto
import nl.gemberkoekje.gemberfit.api.SessionLogDto
import nl.gemberkoekje.gemberfit.api.StopReason
import java.time.Duration
import java.time.Instant
import java.time.LocalDate

/** What an [EventRow] holds. */
enum class EventKind { None, Session, FeelFine }

/** An event read back from the queue, with when it was made and whether the backend has it. */
data class QueuedEvent(
    val id: String,
    val createdAt: Instant,
    val sent: Boolean,
    /** For a session log; empty for a feel-fine. */
    val session: SessionLogDto = SessionLogDto(),
    val feelFine: FeelFineDto = FeelFineDto(),
) {
    val isSession: Boolean get() = session.id.isNotEmpty()
}

/**
 * The events on the phone (D43): queued until the backend's 200, then kept a week so Vandaag knows
 * what happened today without the server.
 */
class EventQueue(private val dao: EventDao) {

    val all: Flow<List<QueuedEvent>> = dao.all().map { rows -> rows.mapNotNull(::read) }

    suspend fun add(session: SessionLogDto, at: Instant) {
        dao.add(EventRow(session.id, EventKind.Session.name, ApiJson.encodeToString(SessionLogDto.serializer(), session), at.toEpochMilli(), 0))
    }

    suspend fun add(feelFine: FeelFineDto, at: Instant) {
        dao.add(EventRow(feelFine.id, EventKind.FeelFine.name, ApiJson.encodeToString(FeelFineDto.serializer(), feelFine), at.toEpochMilli(), 0))
    }

    /**
     * Sends the oldest waiting events with [post] (`POST /api/events`) and marks them sent after the
     * 200. When the backend refuses the batch for what is in it (400), the events go one at a time and
     * the ones it refuses alone are dropped, so one bad log can't hold up the queue for good. Returns
     * how many events the backend stored.
     */
    suspend fun send(post: suspend (EventsRequest) -> ApiResult<EventsReceipt>, now: () -> Instant): Int {
        val batch = dao.queued().mapNotNull(::read).take(MAX_BATCH)
        if (batch.isEmpty()) return 0
        val result = post(request(batch))
        if (result is ApiResult.Ok) {
            sent(batch.map { it.id }, now())
            return batch.size
        }
        if (!refusedForContent(result)) return 0
        var stored = 0
        for (event in batch) {
            val single = post(request(listOf(event)))
            when {
                single is ApiResult.Ok -> {
                    sent(listOf(event.id), now())
                    stored++
                }
                refusedForContent(single) -> dao.forget(event.id)
                else -> break
            }
        }
        return stored
    }

    private fun refusedForContent(result: ApiResult<*>): Boolean = result is ApiResult.Refused && result.code == HTTP_BAD_REQUEST

    private fun request(events: List<QueuedEvent>) = EventsRequest(
        sessions = events.filter { it.isSession }.map { it.session },
        feelFines = events.filterNot { it.isSession }.map { it.feelFine },
    )

    private suspend fun sent(ids: List<String>, at: Instant) {
        dao.markSent(ids, at.toEpochMilli())
        dao.forgetSentBefore(at.minus(KEEP).toEpochMilli())
    }

    private fun read(row: EventRow): QueuedEvent? = try {
        val createdAt = Instant.ofEpochMilli(row.createdAt)
        when (row.kind) {
            EventKind.Session.name ->
                QueuedEvent(row.id, createdAt, row.sentAt > 0, session = ApiJson.decodeFromString(SessionLogDto.serializer(), row.json))
            EventKind.FeelFine.name ->
                QueuedEvent(row.id, createdAt, row.sentAt > 0, feelFine = ApiJson.decodeFromString(FeelFineDto.serializer(), row.json))
            else -> null
        }
    } catch (e: SerializationException) {
        null
    } catch (e: IllegalArgumentException) {
        null
    }

    private companion object {
        val KEEP: Duration = Duration.ofDays(7)

        /** Well under the backend's 500 per batch; the rest goes next time. */
        const val MAX_BATCH = 100
        const val HTTP_BAD_REQUEST = 400
    }
}

/** What the phone itself knows about today, before or without the backend's plan (D41, D43). */
data class LocalDay(
    /** The last session played today, or null. */
    val session: SessionLogDto? = null,
    /** That session is still in the queue. */
    val sessionQueued: Boolean = false,
    /** An unwell stop with no "Ik voel me weer goed" after it. */
    val unwell: Boolean = false,
    /** "Ik voel me weer goed" came after the last unwell stop. */
    val feelFineGiven: Boolean = false,
) {
    companion object {
        fun of(events: List<QueuedEvent>, today: LocalDate): LocalDay {
            val todays = events.filter { it.isSession && it.session.planDate == today.toString() }.maxByOrNull { it.createdAt }
            val lastUnwell = events.filter { it.isSession && it.session.stop.reason == StopReason.Unwell }.maxOfOrNull { it.createdAt }
            val lastFeelFine = events.filterNot { it.isSession }.maxOfOrNull { it.createdAt }
            return LocalDay(
                session = todays?.session,
                sessionQueued = todays != null && !todays.sent,
                unwell = lastUnwell != null && (lastFeelFine == null || lastFeelFine.isBefore(lastUnwell)),
                feelFineGiven = lastFeelFine != null && (lastUnwell == null || lastFeelFine.isAfter(lastUnwell)),
            )
        }
    }
}
