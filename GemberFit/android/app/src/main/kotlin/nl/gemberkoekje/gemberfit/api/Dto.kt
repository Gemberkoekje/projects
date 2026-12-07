package nl.gemberkoekje.gemberfit.api

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Instant

// The backend's JSON contract (PLAN.md D17; example in backend/samples/ingest.json). Times are
// strings made by Times.iso, so each keeps its own offset.

/** The JSON settings both sides agree on: `type` names the kind of record. */
val ApiJson = Json {
    classDiscriminator = "type"
    encodeDefaults = true
    ignoreUnknownKeys = true
}

/** A Health Connect record on the wire, keyed by Health Connect's id. */
@Serializable
sealed class RecordDto {
    abstract val id: String
    abstract val origin: String

    /** When the record starts, for "Gegevens vanaf". */
    abstract fun startInstant(): Instant
}

@Serializable
@SerialName("heartRate")
data class HeartRateDto(
    override val id: String,
    override val origin: String,
    val start: String,
    val end: String,
    val samples: List<HeartRateSampleDto>,
) : RecordDto() {
    override fun startInstant(): Instant = Times.parse(start)
}

@Serializable
data class HeartRateSampleDto(val time: String, val bpm: Int)

@Serializable
@SerialName("restingHeartRate")
data class RestingHeartRateDto(
    override val id: String,
    override val origin: String,
    val time: String,
    val bpm: Int,
) : RecordDto() {
    override fun startInstant(): Instant = Times.parse(time)
}

@Serializable
@SerialName("heartRateVariability")
data class HeartRateVariabilityDto(
    override val id: String,
    override val origin: String,
    val time: String,
    val rmssdMillis: Double,
) : RecordDto() {
    override fun startInstant(): Instant = Times.parse(time)
}

@Serializable
@SerialName("sleep")
data class SleepDto(
    override val id: String,
    override val origin: String,
    val start: String,
    val end: String,
    val stages: List<SleepStageDto>,
) : RecordDto() {
    override fun startInstant(): Instant = Times.parse(start)
}

@Serializable
data class SleepStageDto(val start: String, val end: String, val stage: Int)

@Serializable
@SerialName("exercise")
data class ExerciseDto(
    override val id: String,
    override val origin: String,
    val start: String,
    val end: String,
    val exerciseType: Int,
    val title: String,
) : RecordDto() {
    override fun startInstant(): Instant = Times.parse(start)
}

/** One whole UTC hour of steps: its start and the steps in each of its 60 minutes (PLAN.md D13). */
@Serializable
data class StepsHourDto(val start: String, val minutes: List<Int>)

/** The body of `POST /api/ingest`. */
@Serializable
data class IngestRequest(
    val records: List<RecordDto> = emptyList(),
    val stepHours: List<StepsHourDto> = emptyList(),
    val deleted: List<String> = emptyList(),
)

/** What the backend stored: the confirmation the app waits for before it moves its change tokens. */
@Serializable
data class IngestReceipt(val records: Int, val stepHours: Int, val deleted: Int)

/**
 * `GET /api/status`: per kind, how many the backend has and the latest moment, and the maximum
 * heart rate the model uses (PLAN.md D30; absent from a backend older than slice 2).
 */
@Serializable
data class SyncStatus(val types: List<TypeStatus>, val maxHeartRate: MaxHeartRateDto = MaxHeartRateDto())

/**
 * The maximum heart rate the backend uses and where it comes from: `default` (no age yet),
 * `estimated`, `entered` or `measured` (higher by the band than the others).
 */
@Serializable
data class MaxHeartRateDto(val value: Int = 0, val source: String = "none") {
    /** The band's measurement, or 0 when the maximum comes from somewhere else. */
    val measured: Int get() = if (source == "measured") value else 0
}

/** The body and answer of `PUT /api/profile` (PLAN.md D30): what Instellingen knows about the user. */
@Serializable
data class ProfileDto(val age: Int, val maxHeartRateOverride: Int, val strengthPerWeek: Int)

/** One kind in [SyncStatus]. With count 0, `latest` is a placeholder (0001-01-01) and means nothing. */
@Serializable
data class TypeStatus(val type: String, val count: Int, val latest: String)
