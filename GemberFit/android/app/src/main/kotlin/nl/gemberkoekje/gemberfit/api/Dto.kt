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

/** Indoor training, rest, or a walk (D56). */
@Serializable
enum class PlanKind {
    @SerialName("none") None,
    @SerialName("indoor") Indoor,
    @SerialName("rest") Rest,
    @SerialName("outdoor") Outdoor,
}

/** The dot before a reason on Vandaag: ginger lowers readiness, teal is normal, grey is a data note. */
@Serializable
enum class ReasonTone {
    @SerialName("none") None,
    @SerialName("lowers") Lowers,
    @SerialName("normal") Normal,
    @SerialName("note") Note,
}

/**
 * Which of the day's sessions this is (D43, D60): the indoor proposal, the lighter one, a rest day's
 * option, the walk, or the lighter walk.
 */
@Serializable
enum class SessionVariant {
    @SerialName("none") None,
    @SerialName("proposal") Proposal,
    @SerialName("lighter") Lighter,
    @SerialName("restOption") RestOption,
    @SerialName("walk") Walk,
    @SerialName("lighterWalk") LighterWalk,
}

/** "Rustig" or "Stevig" (D53). */
@Serializable
enum class WalkPace {
    @SerialName("none") None,
    @SerialName("easy") Easy,
    @SerialName("brisk") Brisk,
}

/** A day in the week row (D58): what was done, or what the week's layout expects (D56). */
@Serializable
enum class WeekDayKind {
    @SerialName("none") None,
    @SerialName("strength") Strength,
    @SerialName("walk") Walk,
    @SerialName("rest") Rest,
}

/** The forecast's sun or drop for a day from today on (D55); none without a forecast. */
@Serializable
enum class DayWeather {
    @SerialName("none") None,
    @SerialName("dry") Dry,
    @SerialName("wet") Wet,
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
    /** The indoor session: the proposal on an indoor day, "Of binnen" on an outdoor one (D57). */
    val session: PlannedSessionDto = PlannedSessionDto(),
    val lighter: PlannedSessionDto = PlannedSessionDto(),
    /** The walk: the proposal on an outdoor day, "Of naar buiten" on an indoor one (D57). */
    val walk: PlannedWalkDto = PlannedWalkDto(),
    val lighterWalk: PlannedWalkDto = PlannedWalkDto(),
    /** "Droog de hele dag · 6°C"; empty without a forecast. */
    val weather: String = "",
    val week: PlanWeekDto = PlanWeekDto(),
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

/** A walk (D53): easy and brisk stretches. Slice 4c plays it. */
@Serializable
data class PlannedWalkDto(
    val variant: SessionVariant = SessionVariant.None,
    val minutes: Int = 0,
    val seconds: Int = 0,
    val stretches: List<WalkStretchDto> = emptyList(),
)

@Serializable
data class WalkStretchDto(val pace: WalkPace = WalkPace.None, val seconds: Int = 0)

/** The week row on Vandaag (D58), Monday to Sunday. */
@Serializable
data class PlanWeekDto(
    /** Strength sessions a week asked for: "kracht 1 van 3". */
    val strengthTarget: Int = 0,
    val strengthDone: Int = 0,
    val days: List<WeekDayDto> = emptyList(),
)

@Serializable
data class WeekDayDto(
    /** yyyy-MM-dd. */
    val date: String = "",
    val kind: WeekDayKind = WeekDayKind.None,
    /** A session was logged that day: a tick. */
    val done: Boolean = false,
    val weather: DayWeather = DayWeather.None,
)

/** One exercise of a session, with the one "Makkelijker" swaps in. */
@Serializable
data class PlanItemDto(
    val exercise: PlanExerciseDto = PlanExerciseDto(),
    val easier: PlanExerciseDto = PlanExerciseDto(),
    val sets: Int = 0,
)

/** An exercise with its texts, so the phone needs no copy of the library (D39, D51). */
@Serializable
data class PlanExerciseDto(
    val id: String = "",
    val name: String = "",
    /** In short: what the voice reads before the exercise. */
    val how: String = "",
    /** The starting position (D47). Empty in a plan stored before slice 3d1. */
    val setup: String = "",
    /** The movement in 2 to 4 steps. */
    val steps: List<String> = emptyList(),
    /** "Let op": 1 or 2 common mistakes. */
    val watch: List<String> = emptyList(),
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

// `GET /api/exercises`: the whole library for Oefeningen (PLAN.md D50, D51; example in
// backend/samples/exercises.json). Slice 3d3 fetches and keeps it.

/** The ladder an exercise is on (D39). */
@Serializable
enum class ExercisePattern {
    @SerialName("none") None,
    @SerialName("push") Push,
    @SerialName("legs") Legs,
    @SerialName("pull") Pull,
    @SerialName("hinge") Hinge,
    @SerialName("core") Core,
    @SerialName("calves") Calves,
    @SerialName("cardio") Cardio,
    @SerialName("coolDown") CoolDown,
}

/** What an exercise needs (D46): furniture is always there, the rest is switched on in Materiaal. */
@Serializable
enum class Equipment {
    @SerialName("none") None,
    @SerialName("nothing") Nothing,
    @SerialName("chair") Chair,
    @SerialName("counter") Counter,
    @SerialName("wall") Wall,
    @SerialName("table") Table,
    @SerialName("band") Band,
    @SerialName("bandWithDoorAnchor") BandWithDoorAnchor,
    @SerialName("mat") Mat,
    @SerialName("ring") Ring,
}

@Serializable
data class ExerciseListDto(
    /** By ladder, from easy to hard. */
    val exercises: List<LibraryExerciseDto> = emptyList(),
)

/** One exercise of the library, with the user's equipment taken into account. */
@Serializable
data class LibraryExerciseDto(
    val id: String = "",
    val name: String = "",
    val how: String = "",
    val setup: String = "",
    val steps: List<String> = emptyList(),
    val watch: List<String> = emptyList(),
    /** On the mat when the user has one. */
    val where: String = "",
    val pattern: ExercisePattern = ExercisePattern.None,
    /** The rung: 1 is the easiest. */
    val level: Int = 0,
    val metric: Metric = Metric.None,
    /** One loop of the figure (D48); 0 for seconds. */
    val secondsPerRep: Int = 0,
    val perSide: Boolean = false,
    val equipment: Equipment = Equipment.None,
    /** False when its equipment is off: grey, with what it needs. */
    val available: Boolean = false,
    /** "In je training": the rung the planner starts from for this ladder. */
    val current: Boolean = false,
)

// `POST /api/events`: session logs and "Ik voel me weer goed" (PLAN.md D43; example in
// backend/samples/events.json). Every event has an id made on the phone, so a resend overwrites it.

/** How a session ended. */
@Serializable
enum class SessionOutcome {
    @SerialName("none") None,

    /** Played to the end. */
    @SerialName("completed") Completed,

    /** "Training beëindigen" in the pause sheet: no reason asked. */
    @SerialName("ended") Ended,

    /** "Te veel, ik kan niet meer", with a reason. */
    @SerialName("stopped") Stopped,
}

/** The reasons on the stop screen (the design's TooMuch screen). */
@Serializable
enum class StopReason {
    @SerialName("none") None,
    @SerialName("breath") Breath,
    @SerialName("muscle") Muscle,
    @SerialName("joint") Joint,
    @SerialName("unwell") Unwell,
}

@Serializable
data class SessionLogDto(
    val id: String = "",
    /** The plan the session came from (D43). */
    val planDate: String = "",
    val planVersion: Int = 0,
    val variant: SessionVariant = SessionVariant.None,
    val startedAt: String = "",
    val endedAt: String = "",
    val plannedMinutes: Int = 0,
    val outcome: SessionOutcome = SessionOutcome.None,
    val exercises: List<ExerciseLogDto> = emptyList(),
    /** A walk's stretches as played (D60); empty indoors. */
    val stretches: List<StretchLogDto> = emptyList(),
    /** The second of a walk at which "Verder rustig" was tapped; 0 when it wasn't. */
    val easyFromSecond: Int = 0,
    val stop: SessionStopDto = SessionStopDto(),
)

/** A stretch of a walk as played: a brisk one after "Verder rustig" is easy. */
@Serializable
data class StretchLogDto(val pace: WalkPace = WalkPace.None, val seconds: Int = 0, val done: Int = 0)

/** One planned exercise: its planned target, and per set what was played and done (D45). */
@Serializable
data class ExerciseLogDto(
    val exerciseId: String = "",
    val target: Int = 0,
    val sets: List<SetLogDto> = emptyList(),
)

/** A set as played: "Makkelijker" plays the rung below, or the same exercise with a lower target. */
@Serializable
data class SetLogDto(val exerciseId: String = "", val target: Int = 0, val done: Int = 0)

/** Why and when a session was stopped; reason none when it wasn't. */
@Serializable
data class SessionStopDto(
    val reason: StopReason = StopReason.None,
    /** Seconds of the session played before the stop, pauses left out. */
    val atSecond: Int = 0,
    val exerciseId: String = "",
)

/** "Ik voel me weer goed" (D41). */
@Serializable
data class FeelFineDto(val id: String = "", val at: String = "")

/** The body of `POST /api/events`: a batch from the queue. */
@Serializable
data class EventsRequest(
    val sessions: List<SessionLogDto> = emptyList(),
    val feelFines: List<FeelFineDto> = emptyList(),
)

/** What the backend stored, and the version of today's plan it made afterwards. */
@Serializable
data class EventsReceipt(val sessions: Int = 0, val feelFines: Int = 0, val planVersion: Int = 0)
