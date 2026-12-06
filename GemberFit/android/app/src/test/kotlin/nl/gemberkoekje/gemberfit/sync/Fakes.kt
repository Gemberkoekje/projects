package nl.gemberkoekje.gemberfit.sync

import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.IngestApi
import nl.gemberkoekje.gemberfit.api.IngestReceipt
import nl.gemberkoekje.gemberfit.api.IngestRequest
import nl.gemberkoekje.gemberfit.api.RecordDto
import nl.gemberkoekje.gemberfit.api.RestingHeartRateDto
import nl.gemberkoekje.gemberfit.health.HealthSource
import nl.gemberkoekje.gemberfit.health.RecordChanges
import nl.gemberkoekje.gemberfit.health.StepChanges
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Instant

/** Health Connect as a test sets it up: stored records and steps, and pages of changes per token. */
class FakeHealthSource : HealthSource {
    val records = mutableListOf<RecordDto>()
    val steps = mutableMapOf<Instant, Long>()
    val recordPages = mutableMapOf<String, RecordChanges>()
    val stepPages = mutableMapOf<String, StepChanges>()
    val reads = mutableListOf<Pair<Instant, Instant>>()
    var failWith: Exception? = null
    private var tokens = 0

    override suspend fun recordsChangesToken(): String = "new-r${++tokens}"

    override suspend fun stepsChangesToken(): String = "new-s${++tokens}"

    override suspend fun recordChanges(token: String): RecordChanges {
        failWith?.let { throw it }
        return recordPages[token] ?: RecordChanges(emptyList(), token, hasMore = false, expired = false)
    }

    override suspend fun stepChanges(token: String): StepChanges =
        stepPages[token] ?: StepChanges(emptyList(), anyDeleted = false, nextToken = token, hasMore = false, expired = false)

    override suspend fun readRecords(start: Instant, end: Instant): List<RecordDto> {
        reads += start to end
        return records.filter { it.startInstant() >= start && it.startInstant() < end }
    }

    override suspend fun stepMinutes(start: Instant, end: Instant): Map<Instant, Long> =
        steps.filterKeys { it >= start && it < end }
}

/** The backend: answers from [answers] first, then OK. Every request sent is kept in [sent]. */
class FakeApi : IngestApi {
    val sent = mutableListOf<IngestRequest>()
    val answers = ArrayDeque<ApiResult<IngestReceipt>>()

    override suspend fun ingest(request: IngestRequest): ApiResult<IngestReceipt> {
        sent += request
        return answers.removeFirstOrNull()
            ?: ApiResult.Ok(IngestReceipt(request.records.size, request.stepHours.size, request.deleted.size))
    }

    val sentIds: List<String> get() = sent.flatMap { r -> r.records.map { it.id } }
}

class MemoryState : SyncState {
    override var recordsToken: String? = null
    override var stepsToken: String? = null
    override var backfillFrom: Instant? = null
    override var backfillCursor: Instant? = null
    override var emptyWeeks: Int = 0
    override var backfillDone: Boolean = false
    override var earliestData: Instant? = null
}

fun resting(id: String, time: Instant): RecordDto = RestingHeartRateDto(id, "test", Times.utc(time), 55)
