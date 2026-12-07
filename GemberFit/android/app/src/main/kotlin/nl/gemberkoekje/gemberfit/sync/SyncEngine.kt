package nl.gemberkoekje.gemberfit.sync

import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.IngestApi
import nl.gemberkoekje.gemberfit.api.IngestRequest
import nl.gemberkoekje.gemberfit.api.RecordDto
import nl.gemberkoekje.gemberfit.api.StepsHourDto
import nl.gemberkoekje.gemberfit.health.HealthSource
import nl.gemberkoekje.gemberfit.health.collapse
import java.time.Duration
import java.time.Instant
import java.time.temporal.ChronoUnit

/**
 * Moves Health Connect data to the backend (PLAN.md, slice 1c).
 *
 * - [start] takes the change tokens first, so nothing written during the backfill slips between.
 * - [backfill] then reads history a week at a time, newest first, with the app open (D14).
 * - [syncChanges] uploads what changed since the tokens, and only then moves them on: a failed
 *   upload is simply tried again, and the backend's upserts make retries harmless.
 */
class SyncEngine(
    private val source: HealthSource,
    private val api: IngestApi,
    private val state: SyncState,
    private val clock: () -> Instant = Instant::now,
) {
    sealed interface Failure {
        data object Unauthorized : Failure
        data class Unreachable(val reason: String) : Failure
        data class Refused(val code: Int, val body: String) : Failure
        data class HealthConnect(val reason: String) : Failure
    }

    sealed interface Outcome {
        data object Done : Outcome

        /** No change tokens yet: the first start hasn't happened. */
        data object NotStarted : Outcome
        data class Failed(val failure: Failure) : Outcome
    }

    /** The backfill has reached back to [reachedBack]. */
    data class Progress(val weeksDone: Int, val reachedBack: Instant)

    suspend fun start(): Outcome = guard {
        takeTokens()
        Outcome.Done
    }

    suspend fun backfill(onProgress: (Progress) -> Unit = {}): Outcome = backfillLock.withLock {
        guard {
            takeTokens()
            val from = checkNotNull(state.backfillFrom)
            var cursor = state.backfillCursor ?: from
            var weeks = (Duration.between(cursor, from).toDays() / WEEK.toDays()).toInt()
            while (!state.backfillDone) {
                val weekStart = cursor.minus(WEEK)
                val records = source.readRecords(weekStart, cursor)
                val minutes = source.stepMinutes(weekStart, cursor)
                upload(records, StepHours.build(StepHours.withSteps(minutes), minutes), emptyList())
                    ?.let { return@withLock Outcome.Failed(it) }

                val earliest = (records.map { it.startInstant() } + minutes.filterValues { it > 0 }.keys).minOrNull()
                if (earliest == null) {
                    state.emptyWeeks += 1
                } else {
                    state.emptyWeeks = 0
                    state.earliestData = minOf(state.earliestData ?: earliest, earliest)
                }
                cursor = weekStart
                state.backfillCursor = cursor
                weeks += 1
                if (state.emptyWeeks >= EMPTY_WEEKS_TO_STOP || Duration.between(cursor, from) >= MAX_HISTORY) {
                    state.backfillDone = true
                }
                onProgress(Progress(weeks, cursor))
            }
            Outcome.Done
        }
    }

    suspend fun syncChanges(): Outcome = syncLock.withLock {
        guard {
            if (state.recordsToken == null || state.stepsToken == null) return@withLock Outcome.NotStarted
            syncRecords()?.let { return@withLock Outcome.Failed(it) }
            syncSteps()?.let { return@withLock Outcome.Failed(it) }
            Outcome.Done
        }
    }

    private suspend fun takeTokens() {
        if (state.recordsToken != null && state.stepsToken != null) return
        state.recordsToken = source.recordsChangesToken()
        state.stepsToken = source.stepsChangesToken()
        // An hour boundary, so every week of the backfill is whole hours of steps.
        val from = StepHours.hourStart(clock()).plus(1, ChronoUnit.HOURS)
        state.backfillFrom = from
        state.backfillCursor = from
        state.emptyWeeks = 0
        state.backfillDone = false
    }

    private suspend fun syncRecords(): Failure? {
        var token = state.recordsToken ?: return null
        while (true) {
            val page = source.recordChanges(token)
            if (page.expired) {
                // New token first, then read: whatever changes after it comes with the next sync.
                // Records deleted while the token was expired stay on the backend (NOTES.md).
                val fresh = source.recordsChangesToken()
                val now = clock()
                upload(source.readRecords(now.minus(LOOK_BACK), now), emptyList(), emptyList())?.let { return it }
                state.recordsToken = fresh
                return null
            }
            val collapsed = collapse(page.changes)
            upload(collapsed.records, emptyList(), collapsed.deleted)?.let { return it }
            state.recordsToken = page.nextToken
            token = page.nextToken
            if (!page.hasMore) return null
        }
    }

    private suspend fun syncSteps(): Failure? {
        var token = state.stepsToken ?: return null
        val hours = sortedSetOf<Instant>()
        var resumAll = false
        while (true) {
            val page = source.stepChanges(token)
            if (page.expired) {
                token = source.stepsChangesToken()
                resumAll = true
                break
            }
            page.changed.forEach { hours += StepHours.hoursTouched(it) }
            resumAll = resumAll || page.anyDeleted
            token = page.nextToken
            if (!page.hasMore) break
        }
        if (resumAll) {
            val now = clock()
            hours += StepHours.hoursBetween(StepHours.hourStart(now.minus(LOOK_BACK)), now)
        }
        if (hours.isNotEmpty()) {
            val minutes = HashMap<Instant, Long>()
            for (day in hours.map(StepHours::dayStart).distinct()) {
                minutes += source.stepMinutes(day, day.plus(1, ChronoUnit.DAYS))
            }
            upload(emptyList(), StepHours.build(hours, minutes), emptyList())?.let { return it }
        }
        state.stepsToken = token
        return null
    }

    /** Uploads in pieces; the deletions go with the last piece. Null when everything arrived. */
    private suspend fun upload(records: List<RecordDto>, hours: List<StepsHourDto>, deleted: List<String>): Failure? {
        if (records.isEmpty() && hours.isEmpty() && deleted.isEmpty()) return null
        val recordChunks = records.chunked(RECORDS_PER_UPLOAD)
        val hourChunks = hours.chunked(HOURS_PER_UPLOAD)
        val count = maxOf(recordChunks.size, hourChunks.size, 1)
        for (i in 0 until count) {
            val request = IngestRequest(
                records = recordChunks.getOrElse(i) { emptyList() },
                stepHours = hourChunks.getOrElse(i) { emptyList() },
                deleted = if (i == count - 1) deleted else emptyList(),
            )
            when (val result = api.ingest(request)) {
                is ApiResult.Ok -> Unit
                ApiResult.Unauthorized -> return Failure.Unauthorized
                is ApiResult.Refused -> return Failure.Refused(result.code, result.body)
                is ApiResult.Unreachable -> return Failure.Unreachable(result.reason)
            }
        }
        return null
    }

    /** Health Connect throws (permission withdrawn, rate limit, provider gone): that ends the run. */
    private inline fun guard(block: () -> Outcome): Outcome =
        try {
            block()
        } catch (e: CancellationException) {
            throw e
        } catch (e: Exception) {
            Outcome.Failed(Failure.HealthConnect(e.message ?: e.javaClass.simpleName))
        }

    companion object {
        val WEEK: Duration = Duration.ofDays(7)

        /** How far back Health Connect keeps changes, and so how far an expired token reads back. */
        val LOOK_BACK: Duration = Duration.ofDays(30)

        /** The backfill stops after a year, or after this many empty weeks in a row (PLAN.md D18). */
        val MAX_HISTORY: Duration = Duration.ofDays(52L * 7)
        const val EMPTY_WEEKS_TO_STOP = 8

        const val RECORDS_PER_UPLOAD = 500
        const val HOURS_PER_UPLOAD = 24 * 7

        // One backfill and one sync at a time, across every engine in the process.
        private val backfillLock = Mutex()
        private val syncLock = Mutex()
    }
}
