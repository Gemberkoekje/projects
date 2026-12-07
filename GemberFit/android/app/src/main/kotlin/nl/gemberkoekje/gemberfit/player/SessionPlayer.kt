package nl.gemberkoekje.gemberfit.player

import nl.gemberkoekje.gemberfit.api.ExerciseLogDto
import nl.gemberkoekje.gemberfit.api.Metric
import nl.gemberkoekje.gemberfit.api.PlanDto
import nl.gemberkoekje.gemberfit.api.PlanExerciseDto
import nl.gemberkoekje.gemberfit.api.PlanItemDto
import nl.gemberkoekje.gemberfit.api.PlanStepDto
import nl.gemberkoekje.gemberfit.api.PlanStepKind
import nl.gemberkoekje.gemberfit.api.PlannedSessionDto
import nl.gemberkoekje.gemberfit.api.SessionLogDto
import nl.gemberkoekje.gemberfit.api.SessionOutcome
import nl.gemberkoekje.gemberfit.api.SessionStopDto
import nl.gemberkoekje.gemberfit.api.SessionVariant
import nl.gemberkoekje.gemberfit.api.SetLogDto
import nl.gemberkoekje.gemberfit.api.StopReason
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Duration
import java.time.Instant
import java.util.UUID
import kotlin.math.roundToLong

/** Something for the ear (D42): spoken text, or a beep. The cue mode in Instellingen picks which play. */
sealed interface Cue {
    /**
     * [flush]: a new step, so what is still being said or waiting is cut off. [hold]: not 0 for a
     * warm-up or cool-down being explained; its clock waits for [SessionPlayer.spoken] with this number.
     */
    data class Say(val text: String, val flush: Boolean = false, val hold: Int = 0) : Cue
    data object Beep : Cue
    data object LongBeep : Cue
}

/** Where the player is: a step, the pause sheet, the stop screen, or the summary. */
enum class Phase { None, Playing, Paused, Stopping, Finished }

/** A set as played, for the session log (D45) and the summary. */
data class PlayedSet(
    /** Index in the session's items. */
    val item: Int,
    val exerciseId: String,
    val target: Int,
    val done: Int,
    val round: Int,
    val metric: Metric,
    /** Played with "Makkelijker". */
    val easier: Boolean,
)

/**
 * Plays one session of a plan (D38, D42): warm-up, sets with repetitions or seconds, rests,
 * cool-down. Free of Android, so it runs in tests; the screen calls [tick] with the time passed and
 * plays the [Cue]s that come back.
 *
 * - A set with repetitions waits for "Klaar, volgende", with − and + for what was done (D45).
 * - A set on time waits for "Start", then counts down; "Klaar" before 0:00 keeps the seconds held.
 * - "Makkelijker" swaps the set for the rung below (D38), and back.
 * - "Te veel" opens the stop screen; after a reason, a 2-minute cool-down or the end.
 */
class SessionPlayer(
    private val plan: PlanDto,
    val variant: SessionVariant,
    private val clock: () -> Instant,
    private val newId: () -> String = { UUID.randomUUID().toString() },
) {
    val session: PlannedSessionDto = if (variant == SessionVariant.Proposal) plan.session else plan.lighter
    private val steps: List<PlanStepDto> = session.steps
    private val items: List<PlanItemDto> = session.items

    /** The cool-down after a stop: two minutes of the session's cool-down, without the stop button. */
    private val afterStopStep = PlanStepDto(kind = PlanStepKind.CoolDown, seconds = STOP_COOL_DOWN_SECONDS, exerciseId = session.coolDown.id)

    val startedAt: Instant = clock()
    private var endedAt: Instant = startedAt

    var phase: Phase = Phase.Playing
        private set

    private var index = 0
    private var afterStop = false
    private var remainingMs = 0L
    private var timedStarted = false
    private var count = 0
    private var easier = false
    private var activeMs = 0L
    private val played = mutableListOf<PlayedSet>()

    /** The exercises whose "how" the voice has read out this session. */
    private val explained = mutableSetOf<String>()

    /** The explanation the step's clock waits for, 0 for none; [holds] numbers them. */
    private var hold = 0
    private var holds = 0
    private var heldMs = 0L

    var stopReason: StopReason = StopReason.None
        private set
    private var stopAtSecond = 0
    private var stopExerciseId = ""

    var outcome: SessionOutcome = SessionOutcome.None
        private set

    /** The log, once [phase] is [Phase.Finished]. */
    var log: SessionLogDto = SessionLogDto()
        private set

    private val step: PlanStepDto get() = if (afterStop) afterStopStep else steps.getOrElse(index) { PlanStepDto() }

    /** The first step's cues; call once, after making the player. */
    fun begin(): List<Cue> = if (steps.isEmpty()) finish(SessionOutcome.Completed) else enter()

    /**
     * [ms] of time passed on screen. The clock stands still while paused, on the stop screen, and
     * while a warm-up or cool-down is explained (at most [MAX_HOLD_MS], should the voice never say so).
     */
    fun tick(ms: Long): List<Cue> {
        if (phase != Phase.Playing || ms <= 0) return emptyList()
        activeMs += ms
        if (hold != 0) {
            heldMs += ms
            if (heldMs >= MAX_HOLD_MS) hold = 0
            return emptyList()
        }
        if (!counting()) return emptyList()
        val before = remainingMs
        remainingMs -= ms
        val cues = crossings(before, remainingMs).toMutableList()
        if (remainingMs <= 0) {
            remainingMs = 0
            if (step.kind == PlanStepKind.Set) record(shown().target)
            cues += Cue.LongBeep
            cues += advance()
        }
        return cues
    }

    /** "Klaar, volgende" or "Overslaan". A set on time needs "Start" first. */
    fun next(): List<Cue> {
        if (phase != Phase.Playing) return emptyList()
        if (step.kind == PlanStepKind.Set) {
            val exercise = shown()
            if (exercise.metric == Metric.Seconds) {
                if (!timedStarted) return emptyList()
                record(((exercise.target * MS - remainingMs) / MS).toInt().coerceIn(0, exercise.target))
            } else {
                record(count)
            }
        }
        return advance()
    }

    /** "Start" on a set on time. */
    fun startTimed(): List<Cue> {
        if (phase != Phase.Playing || step.kind != PlanStepKind.Set || shown().metric != Metric.Seconds || timedStarted) return emptyList()
        timedStarted = true
        // Tapping Start during the explanation means ready: it is cut off.
        return listOf(Cue.Say("Start.", flush = true))
    }

    fun minus() {
        if (adjustable()) count = (count - 1).coerceAtLeast(0)
    }

    fun plus() {
        if (adjustable()) count = (count + 1).coerceAtMost(MAX_COUNT)
    }

    /** "Makkelijker" and "Normale versie": the rung below for this set, or back. */
    fun toggleEasier(): List<Cue> {
        if (phase != Phase.Playing || step.kind != PlanStepKind.Set || !canEasier()) return emptyList()
        easier = !easier
        val exercise = shown()
        timedStarted = false
        count = exercise.target
        remainingMs = exercise.target * MS
        return listOf(Cue.Say(announce(exercise), flush = true))
    }

    /** The voice finished the words with [hold], or won't say them: the step's clock starts. */
    fun spoken(hold: Int) {
        if (hold != 0 && hold == this.hold) this.hold = 0
    }

    fun pause() {
        if (phase == Phase.Playing) phase = Phase.Paused
    }

    fun resume() {
        if (phase == Phase.Paused) phase = Phase.Playing
    }

    /** "Training beëindigen" in the pause sheet: no reason asked. During the cool-down after a stop it stays stopped. */
    fun end(): List<Cue> {
        if (phase != Phase.Paused && phase != Phase.Playing) return emptyList()
        return finish(if (afterStop) SessionOutcome.Stopped else SessionOutcome.Ended)
    }

    /** "Te veel, ik kan niet meer": the clock stops and the stop screen asks why. */
    fun stop() {
        if ((phase != Phase.Playing && phase != Phase.Paused) || afterStop) return
        phase = Phase.Stopping
        stopAtSecond = (activeMs / MS).toInt()
        stopExerciseId = stopExercise().id
    }

    /** Back from the stop screen without a choice: paused, as before. */
    fun cancelStop() {
        if (phase != Phase.Stopping) return
        phase = Phase.Paused
        stopReason = StopReason.None
    }

    fun choose(reason: StopReason) {
        if (phase == Phase.Stopping) stopReason = reason
    }

    /** Whether "2 min rustig lopen om af te koelen" is offered: a reason is chosen, and it isn't unwell. */
    val canCoolDownAfterStop: Boolean get() = stopReason != StopReason.None && stopReason != StopReason.Unwell

    /** "2 min rustig lopen om af te koelen". */
    fun coolDownAfterStop(): List<Cue> {
        if (phase != Phase.Stopping || !canCoolDownAfterStop) return emptyList()
        afterStop = true
        phase = Phase.Playing
        return enter()
    }

    /** "Training beëindigen" on the stop screen. */
    fun endAfterStop(): List<Cue> {
        if (phase != Phase.Stopping || stopReason == StopReason.None) return emptyList()
        return finish(SessionOutcome.Stopped)
    }

    /** What the screen shows now. */
    fun view(): PlayerView {
        val current = step
        val exercise = when (current.kind) {
            PlanStepKind.WarmUp -> session.warmUp
            PlanStepKind.CoolDown -> session.coolDown
            PlanStepKind.Set -> shown()
            PlanStepKind.Rest -> PlanExerciseDto(name = "Even uitblazen", where = "Rust")
            PlanStepKind.None -> PlanExerciseDto()
        }
        val isSet = current.kind == PlanStepKind.Set
        val reps = isSet && exercise.metric != Metric.Seconds
        val following = if (current.kind == PlanStepKind.Rest) following() else null
        return PlayerView(
            phase = phase,
            kind = current.kind,
            exercise = exercise,
            header = header(current),
            bars = bars(current),
            big = when {
                reps -> count.toString()
                isSet && !timedStarted -> clock(exercise.target)
                else -> clock(ceilSeconds(remainingMs))
            },
            calm = current.kind == PlanStepKind.Rest || current.kind == PlanStepKind.CoolDown,
            unit = unit(current, exercise),
            was = if (reps && count != exercise.target) "Doel was ${exercise.target}" else "",
            adjustable = reps,
            needsStart = isSet && !reps && !timedStarted,
            canEasier = isSet && canEasier(),
            easier = easier,
            next = "Hierna: ${nextName()}",
            upcoming = following?.let(::exerciseOf) ?: PlanExerciseDto(),
            upcomingLabel = following?.let(::upcomingLabel) ?: "",
            upcomingCalm = following?.kind == PlanStepKind.CoolDown,
            showStop = !afterStop,
            stopReason = stopReason,
            canCoolDownAfterStop = canCoolDownAfterStop,
            stoppedAt = "Gestopt op ${clock(stopAtSecond)} van ${clock(session.minutes * SECONDS_PER_MINUTE)}",
            stopExerciseName = stopExercise().name,
            summary = if (phase == Phase.Finished) summary() else Summary(),
        )
    }

    /** The exercise the stop screen names: the one on screen, or during a rest the one just done. */
    private fun stopExercise(): PlanExerciseDto = when (step.kind) {
        PlanStepKind.Set -> shown()
        PlanStepKind.Rest -> played.lastOrNull()?.let(::exerciseOf) ?: session.warmUp
        PlanStepKind.WarmUp -> session.warmUp
        PlanStepKind.CoolDown -> session.coolDown
        PlanStepKind.None -> PlanExerciseDto()
    }

    private fun counting(): Boolean = when (step.kind) {
        PlanStepKind.WarmUp, PlanStepKind.Rest, PlanStepKind.CoolDown -> true
        PlanStepKind.Set -> shown().metric == Metric.Seconds && timedStarted
        PlanStepKind.None -> false
    }

    /** Beeps at 3, 2 and 1 seconds; for a warm-up or cool-down, words halfway and at 5 seconds. */
    private fun crossings(beforeMs: Long, afterMs: Long): List<Cue> {
        val before = ceilSeconds(beforeMs)
        val after = ceilSeconds(afterMs)
        val cues = mutableListOf<Cue>()
        if (step.kind == PlanStepKind.WarmUp || step.kind == PlanStepKind.CoolDown) {
            val half = step.seconds / 2
            if (half > HALF_FROM && before > half && after <= half) cues += Cue.Say("Halverwege.")
            if (before > LAST_WORDS && after <= LAST_WORDS && after > 0) cues += Cue.Say("Nog vijf seconden.")
        } else {
            for (second in LAST_BEEPS) if (before > second && after <= second && after > 0) cues += Cue.Beep
        }
        return cues
    }

    private fun advance(): List<Cue> {
        if (afterStop) return finish(SessionOutcome.Stopped)
        index++
        if (index >= steps.size) return finish(SessionOutcome.Completed)
        return enter()
    }

    private fun enter(): List<Cue> {
        easier = false
        timedStarted = false
        hold = 0
        heldMs = 0
        val current = step
        if (current.kind == PlanStepKind.Set) {
            val exercise = shown()
            count = exercise.target
            remainingMs = exercise.target * MS
            return listOf(Cue.Say(announce(exercise), flush = true))
        }
        remainingMs = current.seconds * MS
        return when (current.kind) {
            PlanStepKind.WarmUp -> listOf(clockStep("Opwarmen.", session.warmUp))
            PlanStepKind.CoolDown -> listOf(clockStep("Afkoelen.", session.coolDown))
            PlanStepKind.Rest -> listOf(Cue.Say("Even uitblazen. Hierna: ${nextName().replace(" · ", ", ")}.", flush = true))
            else -> advance()
        }
    }

    private fun finish(how: SessionOutcome): List<Cue> {
        outcome = how
        phase = Phase.Finished
        endedAt = clock()
        log = SessionLogDto(
            id = newId(),
            planDate = plan.date,
            planVersion = plan.version,
            variant = variant,
            startedAt = Times.iso(startedAt, null),
            endedAt = Times.iso(endedAt, null),
            plannedMinutes = session.minutes,
            outcome = how,
            exercises = items.mapIndexed { i, item ->
                ExerciseLogDto(
                    exerciseId = item.exercise.id,
                    target = item.exercise.target,
                    sets = played.filter { it.item == i }.map { SetLogDto(it.exerciseId, it.target, it.done) },
                )
            },
            stop = if (how == SessionOutcome.Stopped) SessionStopDto(stopReason, stopAtSecond, stopExerciseId) else SessionStopDto(),
        )
        return listOf(Cue.Say(if (how == SessionOutcome.Completed) "Klaar. Goed gedaan." else "Klaar.", flush = true))
    }

    private fun record(done: Int) {
        val current = step
        val exercise = shown()
        played += PlayedSet(itemOf(current), exercise.id, exercise.target, done, current.round, exercise.metric, easier)
    }

    private fun itemOf(set: PlanStepDto): Int = items.indexOfFirst { it.exercise.id == set.exerciseId }

    private fun item(): PlanItemDto? = if (step.kind == PlanStepKind.Set) items.getOrNull(itemOf(step)) else null

    /** The exercise of the set on screen: the planned one, or with "Makkelijker" the rung below. */
    private fun shown(): PlanExerciseDto {
        val item = item() ?: return PlanExerciseDto(id = step.exerciseId)
        return if (easier && canEasier()) item.easier else item.exercise
    }

    private fun canEasier(): Boolean {
        val item = item() ?: return false
        return item.easier.id.isNotEmpty() && item.easier != item.exercise
    }

    private fun adjustable(): Boolean = phase == Phase.Playing && step.kind == PlanStepKind.Set && shown().metric != Metric.Seconds

    private fun exerciseOf(set: PlayedSet): PlanExerciseDto {
        val item = items.getOrNull(set.item) ?: return PlanExerciseDto(id = set.exerciseId)
        return if (set.easier) item.easier else item.exercise
    }

    /** The name and the target, how it's done the first time, and for a set on time the cue to tap Start. */
    private fun announce(exercise: PlanExerciseDto): String {
        val side = if (exercise.perSide) " per kant" else ""
        val timed = exercise.metric == Metric.Seconds
        return sentences(
            "${exercise.name}.",
            if (timed) "${exercise.target} seconden$side." else "${exercise.target} herhalingen$side.",
            explain(exercise),
            if (timed) "Tik op start." else "",
        )
    }

    /** How an exercise is done, read out the first time it comes up in the session, so the screen can stay out of sight. */
    private fun explain(exercise: PlanExerciseDto): String = if (exercise.how.isNotBlank() && explained.add(exercise.id)) exercise.how.trim() else ""

    private fun sentences(vararg parts: String): String = parts.filter { it.isNotEmpty() }.joinToString(" ")

    /** A warm-up's or cool-down's words. With an explanation its clock waits until they are spoken. */
    private fun clockStep(what: String, exercise: PlanExerciseDto): Cue {
        val how = explain(exercise)
        if (how.isNotEmpty()) hold = ++holds
        return Cue.Say(sentences(what, "${exercise.name}.", how), flush = true, hold = hold)
    }

    /** The item of the set on screen, or during a rest the set before it; -1 for neither. */
    private fun currentItem(current: PlanStepDto): Int = when (current.kind) {
        PlanStepKind.Set -> itemOf(current)
        PlanStepKind.Rest -> played.lastOrNull()?.item ?: -1
        else -> -1
    }

    private fun header(current: PlanStepDto): String {
        val left = clock(secondsLeft())
        val itemIndex = currentItem(current)
        return when {
            current.kind == PlanStepKind.WarmUp -> "Opwarmen · nog $left"
            current.kind == PlanStepKind.CoolDown -> "Afkoelen · nog $left"
            itemIndex >= 0 -> "Oefening ${itemIndex + 1} van ${items.size} · nog $left"
            else -> "Nog $left"
        }
    }

    /** This step's time left and the planned seconds of the steps after it. */
    private fun secondsLeft(): Int {
        val now = if (counting()) ceilSeconds(remainingMs) else step.seconds
        val later = if (afterStop) 0 else steps.drop(index + 1).sumOf { it.seconds }
        return now + later
    }

    /** Now for the exercise on screen, done for one with a set played, open for the rest. */
    private fun bars(current: PlanStepDto): List<Bar> {
        val itemIndex = currentItem(current)
        return items.indices.map { i ->
            when {
                current.kind == PlanStepKind.CoolDown -> Bar.Did
                i == itemIndex -> Bar.Now
                played.any { it.item == i } -> Bar.Did
                else -> Bar.Open
            }
        }
    }

    private fun unit(current: PlanStepDto, exercise: PlanExerciseDto): String = when (current.kind) {
        PlanStepKind.WarmUp -> "opwarmen · ${minutes(current.seconds)}"
        PlanStepKind.CoolDown -> "afkoelen · ${minutes(current.seconds)}"
        PlanStepKind.Rest -> "seconden"
        PlanStepKind.Set -> {
            val what = if (exercise.metric == Metric.Seconds) "seconden" else "herhalingen"
            "$what${if (exercise.perSide) " per kant" else ""} · set ${current.set} van ${item()?.sets ?: 1}"
        }
        PlanStepKind.None -> ""
    }

    /** The next step that isn't a rest; null at the end, and in the cool-down after a stop. */
    private fun following(): PlanStepDto? =
        if (afterStop) null else steps.drop(index + 1).firstOrNull { it.kind != PlanStepKind.Rest }

    /** The planned exercise of a step to come: "Makkelijker" is chosen once it's on screen. */
    private fun exerciseOf(step: PlanStepDto): PlanExerciseDto = when (step.kind) {
        PlanStepKind.Set -> items.getOrNull(itemOf(step))?.exercise ?: PlanExerciseDto(id = step.exerciseId)
        PlanStepKind.WarmUp -> session.warmUp
        PlanStepKind.CoolDown -> session.coolDown
        PlanStepKind.Rest, PlanStepKind.None -> PlanExerciseDto()
    }

    /** "Hierna · Op bed" over the next exercise during a rest, with the set when it has more. */
    private fun upcomingLabel(step: PlanStepDto): String {
        if (step.kind == PlanStepKind.CoolDown) return "Hierna · afkoelen"
        val exercise = exerciseOf(step)
        val sets = items.getOrNull(itemOf(step))?.sets ?: 1
        return listOfNotNull(
            "Hierna",
            exercise.where.ifEmpty { null },
            if (step.kind == PlanStepKind.Set && sets > 1) "set ${step.set} van $sets" else null,
        ).joinToString(" · ")
    }

    private fun nextName(): String {
        val following = following() ?: return "klaar"
        return when (following.kind) {
            PlanStepKind.CoolDown -> "afkoelen, dan klaar"
            PlanStepKind.Set -> {
                val item = items.getOrNull(itemOf(following))
                val name = item?.exercise?.name ?: following.exerciseId
                val sets = item?.sets ?: 1
                if (sets > 1) "$name · set ${following.set} van $sets" else name
            }
            else -> following.exerciseId
        }
    }

    private fun summary(): Summary {
        val rows = items.mapIndexedNotNull { i, item ->
            val sets = played.filter { it.item == i }
            if (sets.isEmpty()) return@mapIndexedNotNull null
            val values = sets.joinToString(" · ") { format(it.done, it.metric) }
            val reached = sets.all { it.done >= it.target }
            val last = sets.last()
            SummaryRow(
                name = item.exercise.name,
                easier = sets.any { it.easier },
                value = if (reached) "$values ✓" else "$values van ${format(last.target, last.metric)}",
                reached = reached,
            )
        }
        val minutes = minutesDone(outcome, session.minutes, startedAt, endedAt)
        val rounds = played.maxOfOrNull { it.round } ?: 0
        val line = listOf(
            "$minutes ${if (minutes == 1) "minuut" else "minuten"}",
            "${rows.size} ${if (rows.size == 1) "oefening" else "oefeningen"}",
            "$rounds ${if (rounds == 1) "ronde" else "rondes"}",
        ).joinToString(" · ")
        val title = when (outcome) {
            SessionOutcome.Completed -> "Goed gedaan"
            SessionOutcome.Stopped -> "Training gestopt"
            else -> "Training beëindigd"
        }
        return Summary(title = title, line = line, rows = rows)
    }

    companion object {
        private const val MS = 1000L
        private const val MS_PER_MINUTE = 60_000.0
        private const val MAX_COUNT = 999
        private const val STOP_COOL_DOWN_SECONDS = 120
        private const val LAST_WORDS = 5
        private val LAST_BEEPS = listOf(3, 2, 1)

        /** The longest a clock waits for an explanation; the longest in the library is 162 characters. */
        const val MAX_HOLD_MS = 30_000L

        /** No "halverwege" for a warm-up of 20 seconds or less. */
        private const val HALF_FROM = 10
        private const val SECONDS_PER_MINUTE = 60

        fun ceilSeconds(ms: Long): Int = ((ms + MS - 1) / MS).toInt().coerceAtLeast(0)

        /** 102 as "1:42". */
        fun clock(seconds: Int): String = "${seconds / SECONDS_PER_MINUTE}:${(seconds % SECONDS_PER_MINUTE).toString().padStart(2, '0')}"

        fun minutes(seconds: Int): String {
            val minutes = (seconds + SECONDS_PER_MINUTE / 2) / SECONDS_PER_MINUTE
            return if (minutes == 1) "1 minuut" else "$minutes minuten"
        }

        fun format(value: Int, metric: Metric): String = if (metric == Metric.Seconds) clock(value) else value.toString()

        /**
         * The minutes a session counts for, as the backend's `SessionLog.MinutesDone`: the planned
         * ones when completed, else as long as it lasted, at most those.
         */
        fun minutesDone(outcome: SessionOutcome, plannedMinutes: Int, startedAt: Instant, endedAt: Instant): Int {
            if (outcome == SessionOutcome.Completed) return plannedMinutes
            val lasted = (Duration.between(startedAt, endedAt).toMillis() / MS_PER_MINUTE).roundToLong().toInt()
            return lasted.coerceIn(0, plannedMinutes)
        }
    }
}

/** A progress bar per exercise: done, now, or still to come. */
enum class Bar { None, Open, Now, Did }

data class SummaryRow(val name: String, val easier: Boolean, val value: String, val reached: Boolean)

data class Summary(val title: String = "", val line: String = "", val rows: List<SummaryRow> = emptyList())

/** Everything the player screen needs, as text where it can be. */
data class PlayerView(
    val phase: Phase,
    val kind: PlanStepKind,
    val exercise: PlanExerciseDto,
    /** "Oefening 2 van 5 · nog 7:40". */
    val header: String,
    val bars: List<Bar>,
    /** The big number: a clock, or the repetitions. */
    val big: String,
    /** Teal instead of ginger: a rest or the cool-down. */
    val calm: Boolean,
    val unit: String,
    /** "Doel was 8" once − or + changed the repetitions. */
    val was: String,
    val adjustable: Boolean,
    val needsStart: Boolean,
    val canEasier: Boolean,
    val easier: Boolean,
    val next: String,
    /** During a rest, the exercise that comes next, for the "Hierna" card; empty otherwise. */
    val upcoming: PlanExerciseDto,
    /** "Hierna · Op bed", with the set when the exercise has more. */
    val upcomingLabel: String,
    /** The cool-down comes next: its figure is teal. */
    val upcomingCalm: Boolean,
    val showStop: Boolean,
    val stopReason: StopReason,
    val canCoolDownAfterStop: Boolean,
    val stoppedAt: String,
    val stopExerciseName: String,
    val summary: Summary,
)
