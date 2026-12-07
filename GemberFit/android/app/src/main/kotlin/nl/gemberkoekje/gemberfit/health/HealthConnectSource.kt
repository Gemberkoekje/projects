package nl.gemberkoekje.gemberfit.health

import androidx.health.connect.client.HealthConnectClient
import androidx.health.connect.client.changes.DeletionChange
import androidx.health.connect.client.changes.UpsertionChange
import androidx.health.connect.client.records.ExerciseSessionRecord
import androidx.health.connect.client.records.HeartRateRecord
import androidx.health.connect.client.records.HeartRateVariabilityRmssdRecord
import androidx.health.connect.client.records.Record
import androidx.health.connect.client.records.RestingHeartRateRecord
import androidx.health.connect.client.records.SleepSessionRecord
import androidx.health.connect.client.records.StepsRecord
import androidx.health.connect.client.request.AggregateGroupByDurationRequest
import androidx.health.connect.client.request.ChangesTokenRequest
import androidx.health.connect.client.request.ReadRecordsRequest
import androidx.health.connect.client.time.TimeRangeFilter
import nl.gemberkoekje.gemberfit.api.ExerciseDto
import nl.gemberkoekje.gemberfit.api.HeartRateDto
import nl.gemberkoekje.gemberfit.api.HeartRateSampleDto
import nl.gemberkoekje.gemberfit.api.HeartRateVariabilityDto
import nl.gemberkoekje.gemberfit.api.RecordDto
import nl.gemberkoekje.gemberfit.api.RestingHeartRateDto
import nl.gemberkoekje.gemberfit.api.SleepDto
import nl.gemberkoekje.gemberfit.api.SleepStageDto
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Duration
import java.time.Instant
import java.time.temporal.ChronoUnit
import kotlin.reflect.KClass

/** [HealthSource] on the phone's Health Connect. */
class HealthConnectSource(private val client: HealthConnectClient) : HealthSource {

    override suspend fun recordsChangesToken(): String =
        client.getChangesToken(ChangesTokenRequest(RECORD_TYPES))

    override suspend fun stepsChangesToken(): String =
        client.getChangesToken(ChangesTokenRequest(setOf(StepsRecord::class)))

    override suspend fun recordChanges(token: String): RecordChanges {
        val response = client.getChanges(token)
        if (response.changesTokenExpired) return RecordChanges(emptyList(), token, hasMore = false, expired = true)
        val changes = response.changes.mapNotNull { change ->
            when (change) {
                is UpsertionChange -> toDto(change.record)?.let(RecordChange::Upsert)
                is DeletionChange -> RecordChange.Delete(change.recordId)
                else -> null
            }
        }
        return RecordChanges(changes, response.nextChangesToken, response.hasMore, expired = false)
    }

    override suspend fun stepChanges(token: String): StepChanges {
        val response = client.getChanges(token)
        if (response.changesTokenExpired) {
            return StepChanges(emptyList(), anyDeleted = false, nextToken = token, hasMore = false, expired = true)
        }
        val changed = mutableListOf<TimeSpan>()
        var anyDeleted = false
        for (change in response.changes) {
            when (change) {
                is UpsertionChange -> (change.record as? StepsRecord)?.let { changed += TimeSpan(it.startTime, it.endTime) }
                is DeletionChange -> anyDeleted = true
            }
        }
        return StepChanges(changed, anyDeleted, response.nextChangesToken, response.hasMore, expired = false)
    }

    override suspend fun readRecords(start: Instant, end: Instant): List<RecordDto> {
        // A day earlier than asked, so a record across [start] is read whether Health Connect
        // filters interval records on their start or on being wholly inside. Reading one twice is
        // harmless: the backend keys on Health Connect's id.
        val from = start.minus(OVERLAP)
        return RECORD_TYPES.flatMap { type -> readAll(type, from, end) }.mapNotNull(::toDto)
    }

    override suspend fun stepMinutes(start: Instant, end: Instant): Map<Instant, Long> {
        val minutes = HashMap<Instant, Long>()
        var from = start
        // A day of one-minute buckets per call keeps each answer to 1,440 buckets.
        while (from < end) {
            val until = minOf(from.truncatedTo(ChronoUnit.DAYS).plus(1, ChronoUnit.DAYS), end)
            val groups = client.aggregateGroupByDuration(
                AggregateGroupByDurationRequest(
                    metrics = setOf(StepsRecord.COUNT_TOTAL),
                    timeRangeFilter = TimeRangeFilter.between(from, until),
                    timeRangeSlicer = Duration.ofMinutes(1),
                ),
            )
            for (group in groups) {
                val steps = group.result[StepsRecord.COUNT_TOTAL] ?: continue
                minutes.merge(group.startTime, steps, Long::plus)
            }
            from = until
        }
        return minutes
    }

    private suspend fun <T : Record> readAll(type: KClass<T>, start: Instant, end: Instant): List<T> {
        val records = mutableListOf<T>()
        var pageToken: String? = null
        do {
            val response = client.readRecords(
                ReadRecordsRequest(
                    recordType = type,
                    timeRangeFilter = TimeRangeFilter.between(start, end),
                    pageSize = PAGE_SIZE,
                    pageToken = pageToken,
                ),
            )
            records += response.records
            pageToken = response.pageToken
        } while (pageToken != null)
        return records
    }

    companion object {
        /** The five kinds of records besides steps (PLAN.md D13). */
        val RECORD_TYPES: Set<KClass<out Record>> = setOf(
            HeartRateRecord::class,
            RestingHeartRateRecord::class,
            HeartRateVariabilityRmssdRecord::class,
            SleepSessionRecord::class,
            ExerciseSessionRecord::class,
        )

        private const val PAGE_SIZE = 1000
        private val OVERLAP: Duration = Duration.ofDays(1)

        /**
         * [record] as the backend takes it, with its own origin and zone offsets (PLAN.md D17).
         * Heart rate samples have no offset of their own: they take the record's start offset.
         */
        fun toDto(record: Record): RecordDto? {
            val id = record.metadata.id
            val origin = record.metadata.dataOrigin.packageName
            return when (record) {
                is HeartRateRecord -> HeartRateDto(
                    id = id,
                    origin = origin,
                    start = Times.iso(record.startTime, record.startZoneOffset),
                    end = Times.iso(record.endTime, record.endZoneOffset),
                    samples = record.samples.map {
                        HeartRateSampleDto(Times.iso(it.time, record.startZoneOffset), it.beatsPerMinute.toInt())
                    },
                )
                is RestingHeartRateRecord -> RestingHeartRateDto(
                    id = id,
                    origin = origin,
                    time = Times.iso(record.time, record.zoneOffset),
                    bpm = record.beatsPerMinute.toInt(),
                )
                is HeartRateVariabilityRmssdRecord -> HeartRateVariabilityDto(
                    id = id,
                    origin = origin,
                    time = Times.iso(record.time, record.zoneOffset),
                    rmssdMillis = record.heartRateVariabilityMillis,
                )
                is SleepSessionRecord -> SleepDto(
                    id = id,
                    origin = origin,
                    start = Times.iso(record.startTime, record.startZoneOffset),
                    end = Times.iso(record.endTime, record.endZoneOffset),
                    stages = record.stages.map {
                        SleepStageDto(
                            start = Times.iso(it.startTime, record.startZoneOffset),
                            end = Times.iso(it.endTime, record.endZoneOffset),
                            stage = it.stage,
                        )
                    },
                )
                is ExerciseSessionRecord -> ExerciseDto(
                    id = id,
                    origin = origin,
                    start = Times.iso(record.startTime, record.startZoneOffset),
                    end = Times.iso(record.endTime, record.endZoneOffset),
                    exerciseType = record.exerciseType,
                    title = record.title.orEmpty(),
                )
                else -> null
            }
        }
    }
}
