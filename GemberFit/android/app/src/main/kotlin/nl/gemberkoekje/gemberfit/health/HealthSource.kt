package nl.gemberkoekje.gemberfit.health

import nl.gemberkoekje.gemberfit.api.RecordDto
import java.time.Instant

/** A stretch of time, [start] inclusive, [end] exclusive. */
data class TimeSpan(val start: Instant, val end: Instant)

/** One change to a record in Health Connect, in the order Health Connect reports them. */
sealed interface RecordChange {
    data class Upsert(val record: RecordDto) : RecordChange
    data class Delete(val id: String) : RecordChange
}

/** A page of changes to the five kinds of records (all but steps). */
data class RecordChanges(
    val changes: List<RecordChange>,
    val nextToken: String,
    val hasMore: Boolean,
    /** The token is older than Health Connect keeps changes (30 days): read the last 30 days instead. */
    val expired: Boolean,
)

/** A page of changes to steps: which stretches changed, and whether anything was deleted. */
data class StepChanges(
    val changed: List<TimeSpan>,
    val anyDeleted: Boolean,
    val nextToken: String,
    val hasMore: Boolean,
    val expired: Boolean,
)

/**
 * What the sync needs from Health Connect. Steps have a change token of their own: their deletions
 * carry only an id that no hour knows, so a deletion there means summing the last 30 days again
 * (PLAN.md D13).
 */
interface HealthSource {
    suspend fun recordsChangesToken(): String

    suspend fun stepsChangesToken(): String

    suspend fun recordChanges(token: String): RecordChanges

    suspend fun stepChanges(token: String): StepChanges

    /** Every record of the five kinds in [start, end). */
    suspend fun readRecords(start: Instant, end: Instant): List<RecordDto>

    /**
     * Steps per minute in [start, end), keyed by the minute's start, with Health Connect's app
     * priority applied so band and phone steps don't count twice. Minutes without steps may be absent.
     */
    suspend fun stepMinutes(start: Instant, end: Instant): Map<Instant, Long>
}

/** Changes reduced to their end state: the last change to an id wins. */
data class Collapsed(val records: List<RecordDto>, val deleted: List<String>)

/** Reduces [changes] so no id is both stored and deleted: changed and then deleted is deleted. */
fun collapse(changes: List<RecordChange>): Collapsed {
    val last = LinkedHashMap<String, RecordChange>()
    for (change in changes) {
        val id = when (change) {
            is RecordChange.Upsert -> change.record.id
            is RecordChange.Delete -> change.id
        }
        last.remove(id)
        last[id] = change
    }
    return Collapsed(
        records = last.values.filterIsInstance<RecordChange.Upsert>().map { it.record },
        deleted = last.values.filterIsInstance<RecordChange.Delete>().map { it.id },
    )
}
