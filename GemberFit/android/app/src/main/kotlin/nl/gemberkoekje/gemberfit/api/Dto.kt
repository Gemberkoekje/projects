package nl.gemberkoekje.gemberfit.api

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Instant

// The backend's JSON contract (PLAN.md D17; example in backend/samples/ingest.json). Times are
// strings made by Times.iso, so each keeps its own offset.

/**
 * The JSON settings both sides agree on: `type` names the kind of record. An enum value this app
 * doesn't know yet reads as the field's default, so a newer backend can't break an older app.
 */
val ApiJson = Json {
    classDiscriminator = "type"
    encodeDefaults = true
    ignoreUnknownKeys = true
    coerceInputValues = true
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

/**
 * The body and answer of `PUT /api/profile` (PLAN.md D30): what Instellingen knows about the user,
 * and the equipment switched on under Materiaal (D46).
 */
@Serializable
data class ProfileDto(
    val age: Int,
    val maxHeartRateOverride: Int,
    val strengthPerWeek: Int,
    val hasBand: Boolean = false,
    val hasDoorAnchor: Boolean = false,
    val hasRing: Boolean = false,
    val hasMat: Boolean = false,
)

/** One kind in [SyncStatus]. With count 0, `latest` is a placeholder (0001-01-01) and means nothing. */
@Serializable
data class TypeStatus(val type: String, val count: Int, val latest: String)

// `GET /api/plan`: today's plan (PLAN.md D40; example in backend/samples/plan.json). Every field has
// a default, so a plan with fields this app doesn't know yet still reads.

/** Indoor training or rest. Slice 4 adds outdoor. */
@Serializable
enum class PlanKind {
    @SerialName("none") None,
    @SerialName("indoor") Indoor,
    @SerialName("rest") Rest,
}

/** The dot before a reason on Vandaag: ginger lowers readiness, teal is normal, grey is a data note. */
@Serializable
enum class ReasonTone {
    @SerialName("none") None,
    @SerialName("lowers") Lowers,
    @SerialName("normal") Normal,
    @SerialName("note") Note,
}

/** Which of the day's sessions this is (D43): the proposal, the lighter one, or a rest day's option. */
@Serializable
enum class SessionVariant {
    @SerialName("none") None,
    @SerialName("proposal") Proposal,
    @SerialName("lighter") Lighter,
    @SerialName("restOption") RestOption,
}

/** Whether an exercise counts repetitions or holds for seconds. */
@Serializable
enum class Metric {
    @SerialName("none") None,
    @SerialName("reps") Reps,
    @SerialName("seconds") Seconds,
}

/** One step of the player (D38). */
@Serializable
enum class PlanStepKind {
    @SerialName("none") None,
    @SerialName("warmUp") WarmUp,
    @SerialName("set") Set,
    @SerialName("rest") Rest,
    @SerialName("coolDown") CoolDown,
}

@Serializable
data class PlanDto(
    /** The local day, yyyy-MM-dd; also [date]. */
    val id: String = "",
    val date: String = "",
    /** Goes up each time the backend changes today's plan. */
    val version: Int = 0,
    val kind: PlanKind = PlanKind.None,
    val readiness: Int = 0,
    val headline: String = "",
    val reasons: List<PlanReasonDto> = emptyList(),
    val targetMinutes: Int = 0,
    val session: PlannedSessionDto = PlannedSessionDto(),
    val lighter: PlannedSessionDto = PlannedSessionDto(),
    /** After an unwell stop: rest until "Ik voel me weer goed" (D41). */
    val unwell: Boolean = false,
    /** A session of today is logged. */
    val done: Boolean = false,
    val plannerVersion: Int = 0,
)

@Serializable
data class PlanReasonDto(val tone: ReasonTone = ReasonTone.None, val text: String = "")

@Serializable
data class PlannedSessionDto(
    val variant: SessionVariant = SessionVariant.None,
    /** The length shown, in whole minutes. */
    val minutes: Int = 0,
    val seconds: Int = 0,
    val rounds: Int = 0,
    val warmUp: PlanExerciseDto = PlanExerciseDto(),
    val coolDown: PlanExerciseDto = PlanExerciseDto(),
    val items: List<PlanItemDto> = emptyList(),
    val steps: List<PlanStepDto> = emptyList(),
)

/** One exercise of a session, with the one "Makkelijker" swaps in. */
@Serializable
data class PlanItemDto(
    val exercise: PlanExerciseDto = PlanExerciseDto(),
    val easier: PlanExerciseDto = PlanExerciseDto(),
    val sets: Int = 0,
)

/** An exercise with its texts, so the phone needs no copy of the library (D39). */
@Serializable
data class PlanExerciseDto(
    val id: String = "",
    val name: String = "",
    val how: String = "",
    /** Where it's done, such as "Staand" or "Op bed". */
    val where: String = "",
    val metric: Metric = Metric.None,
    /** Repetitions or seconds, by [metric]. */
    val target: Int = 0,
    val perSide: Boolean = false,
    val secondsPerRep: Int = 0,
)

@Serializable
data class PlanStepDto(
    val kind: PlanStepKind = PlanStepKind.None,
    val seconds: Int = 0,
    /** Empty for a rest. */
    val exerciseId: String = "",
    val round: Int = 0,
    val set: Int = 0,
)
