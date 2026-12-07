package nl.gemberkoekje.gemberfit.player

import nl.gemberkoekje.gemberfit.api.ApiJson
import nl.gemberkoekje.gemberfit.api.PlanDto
import nl.gemberkoekje.gemberfit.api.PlanStepKind
import nl.gemberkoekje.gemberfit.api.SessionOutcome
import nl.gemberkoekje.gemberfit.api.SessionStopDto
import nl.gemberkoekje.gemberfit.api.SessionVariant
import nl.gemberkoekje.gemberfit.api.SetLogDto
import nl.gemberkoekje.gemberfit.api.StopReason
import nl.gemberkoekje.gemberfit.settings.CueMode
import nl.gemberkoekje.gemberfit.util.Times
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File
import java.time.Duration
import java.time.Instant

/**
 * The indoor player on the backend's sample plan: warm-up 2:00, push-ups (2 sets), sit-to-stand,
 * ring pull-apart (easier: prone Y), bridge, wall plank (20 s, easier 12 s), cool-down 2:00.
 */
class SessionPlayerTest {
    private val plan = ApiJson.decodeFromString(PlanDto.serializer(), File("../../backend/samples/plan.json").readText())
    private var now = Instant.parse("2026-12-07T17:00:00Z")

    private fun player(variant: SessionVariant = SessionVariant.Proposal): SessionPlayer =
        SessionPlayer(plan, variant, clock = { now }, newId = { "log-1" }).also { it.hear(it.begin()) }

    /** How [exerciseId] is done, as the sample plan explains it. */
    private fun how(exerciseId: String): String = plan.session.items.first { it.exercise.id == exerciseId }.exercise.how

    /** As a voice that says everything at once: an explanation's clock starts straight away. */
    private fun SessionPlayer.hear(cues: List<Cue>): List<Cue> {
        for (cue in cues) if (cue is Cue.Say) spoken(cue.hold)
        return cues
    }

    /** Lets [ms] pass on the wall clock and on screen, a second at a time; returns the cues. */
    private fun SessionPlayer.wait(ms: Long): List<Cue> {
        val cues = mutableListOf<Cue>()
        var left = ms
        while (left > 0) {
            val step = minOf(left, 1000L)
            now = now.plusMillis(step)
            cues += hear(tick(step))
            left -= step
        }
        return cues
    }

    /** Plays everything as planned to the end. */
    private fun SessionPlayer.playToTheEnd() {
        while (phase == Phase.Playing) {
            val view = view()
            when {
                view.needsStart -> {
                    startTimed()
                    wait(view.exercise.target * 1000L)
                }
                view.kind == PlanStepKind.Set -> hear(next())
                else -> wait(1000)
            }
        }
    }

    /** "Overslaan" and "Klaar, volgende" until [exerciseId] is on screen. */
    private fun SessionPlayer.skipTo(exerciseId: String) {
        while (view().exercise.id != exerciseId) {
            if (view().needsStart) startTimed()
            next()
        }
    }

    @Test
    fun a_session_played_as_planned_is_logged_as_completed() {
        val player = player()

        player.playToTheEnd()

        assertEquals(Phase.Finished, player.phase)
        val log = player.log
        assertEquals("log-1", log.id)
        assertEquals("2026-12-07", log.planDate)
        assertEquals(plan.version, log.planVersion)
        assertEquals(SessionVariant.Proposal, log.variant)
        assertEquals(SessionOutcome.Completed, log.outcome)
        assertEquals(10, log.plannedMinutes)
        assertEquals(Instant.parse("2026-12-07T17:00:00Z"), Times.parse(log.startedAt))
        assertEquals(listOf("push-wall", "legs-sit-stand-hands", "pull-ring-apart", "hinge-bridge", "core-wall-plank"), log.exercises.map { it.exerciseId })
        assertEquals(listOf(SetLogDto("push-wall", 8, 8), SetLogDto("push-wall", 8, 8)), log.exercises[0].sets)
        assertEquals(listOf(SetLogDto("core-wall-plank", 20, 20)), log.exercises[4].sets)
        assertEquals(SessionStopDto(), log.stop)
        val summary = player.view().summary
        assertEquals("Goed gedaan", summary.title)
        assertEquals("10 minuten · 5 oefeningen · 2 rondes", summary.line)
        assertEquals("8 · 8 ✓", summary.rows[0].value)
        assertEquals("0:20 ✓", summary.rows[4].value)
    }

    @Test
    fun the_lighter_session_plays_the_lighter_plan() {
        val player = player(SessionVariant.Lighter)

        player.playToTheEnd()

        assertEquals(SessionVariant.Lighter, player.log.variant)
        assertEquals(plan.lighter.items.map { it.exercise.id }, player.log.exercises.map { it.exerciseId })
    }

    @Test
    fun fewer_repetitions_are_kept_and_the_target_shown() {
        val player = player()
        player.skipTo("push-wall")

        player.minus()
        player.minus()

        assertEquals("6", player.view().big)
        assertEquals("Doel was 8", player.view().was)
        player.next()
        player.pause()
        player.end()
        assertEquals(listOf(SetLogDto("push-wall", 8, 6)), player.log.exercises[0].sets)
        assertEquals("6 van 8", player.view().summary.rows.single().value)
    }

    @Test
    fun a_timed_set_waits_for_start_and_keeps_the_seconds_held() {
        val player = player()
        player.skipTo("core-wall-plank")

        assertTrue(player.view().needsStart)
        assertEquals("0:20", player.view().big)
        assertEquals(emptyList<Cue>(), player.next())
        assertEquals(listOf<Cue>(Cue.Say("Start.", flush = true)), player.startTimed())
        player.wait(12_000)
        assertEquals("0:08", player.view().big)
        player.next()

        assertEquals(PlanStepKind.Rest, player.view().kind)
        player.pause()
        player.end()
        assertEquals(listOf(SetLogDto("core-wall-plank", 20, 12)), player.log.exercises[4].sets)
    }

    @Test
    fun a_timed_set_beeps_three_times_and_moves_on_by_itself() {
        val player = player()
        player.skipTo("core-wall-plank")
        player.startTimed()

        val cues = player.wait(20_000)

        assertEquals(listOf(Cue.Beep, Cue.Beep, Cue.Beep, Cue.LongBeep), cues.take(4))
        assertTrue(cues[4] is Cue.Say)
        assertEquals(PlanStepKind.Rest, player.view().kind)
        assertEquals("1:00", player.view().big)
    }

    @Test
    fun the_warm_up_speaks_halfway_and_five_seconds_before_the_end() {
        val player = player()

        val cues = player.wait(120_000)

        assertEquals(
            listOf(
                Cue.Say("Halverwege."),
                Cue.Say("Nog vijf seconden."),
                Cue.LongBeep,
                Cue.Say("Push-ups tegen de muur. 8 herhalingen. ${how("push-wall")}", flush = true),
            ),
            cues,
        )
    }

    @Test
    fun a_rest_beeps_before_its_end() {
        val player = player()
        player.skipTo("push-wall")
        player.next()

        val cues = player.wait(30_000)

        assertEquals(
            listOf(Cue.Beep, Cue.Beep, Cue.Beep, Cue.LongBeep, Cue.Say("Opstaan uit stoel met handen. 8 herhalingen. ${how("legs-sit-stand-hands")}", flush = true)),
            cues,
        )
    }

    @Test
    fun a_rest_shows_the_next_exercise_and_where_it_is_done() {
        val player = player()
        player.skipTo("push-wall")
        player.next()

        val view = player.view()

        assertEquals(PlanStepKind.Rest, view.kind)
        assertEquals("legs-sit-stand-hands", view.upcoming.id)
        assertEquals("Hierna · Stoel", view.upcomingLabel)
        assertFalse(view.upcomingCalm)
        assertTrue(view.upcoming.steps.isNotEmpty())
    }

    @Test
    fun a_rest_before_a_second_set_says_which_set() {
        val player = player()
        player.skipTo("core-wall-plank")
        player.startTimed()
        player.next()

        val view = player.view()

        assertEquals("push-wall", view.upcoming.id)
        assertEquals("Hierna · Staand · set 2 van 2", view.upcomingLabel)
    }

    @Test
    fun outside_a_rest_nothing_is_upcoming() {
        val player = player()

        val view = player.view()

        assertEquals(PlanStepKind.WarmUp, view.kind)
        assertEquals("", view.upcoming.id)
        assertEquals("", view.upcomingLabel)
    }

    @Test
    fun the_voice_explains_each_exercise_the_first_time_only() {
        val player = SessionPlayer(plan, SessionVariant.Proposal, clock = { now })

        assertEquals(listOf<Cue>(Cue.Say("Opwarmen. Marcheren op de plaats. ${plan.session.warmUp.how}", flush = true, hold = 1)), player.begin())
        assertEquals(listOf<Cue>(Cue.Say("Push-ups tegen de muur. 8 herhalingen. ${how("push-wall")}", flush = true)), player.next())
        player.skipTo("core-wall-plank")
        player.startTimed()
        player.next()

        assertEquals(listOf<Cue>(Cue.Say("Push-ups tegen de muur. 8 herhalingen.", flush = true)), player.next())
    }

    @Test
    fun a_timed_set_explains_before_the_cue_to_start() {
        val player = player()
        player.skipTo("hinge-bridge")
        player.next()

        val cues = player.next()

        assertEquals(listOf<Cue>(Cue.Say("Plank tegen de muur. 20 seconden. ${how("core-wall-plank")} Tik op start.", flush = true)), cues)
    }

    @Test
    fun makkelijker_explains_the_rung_below_once() {
        val player = player()
        player.skipTo("pull-ring-apart")
        val proneY = plan.session.items[2].easier

        assertEquals(listOf<Cue>(Cue.Say("${proneY.name}. 8 herhalingen. ${proneY.how}", flush = true)), player.toggleEasier())
        assertEquals(listOf<Cue>(Cue.Say("Fitnessring uit elkaar trekken. 8 herhalingen.", flush = true)), player.toggleEasier())
        assertEquals(listOf<Cue>(Cue.Say("${proneY.name}. 8 herhalingen.", flush = true)), player.toggleEasier())
    }

    @Test
    fun the_cool_down_is_explained_too() {
        val player = player()
        player.skipTo("core-wall-plank")
        player.startTimed()
        player.next()
        player.next()

        val cues = player.next()

        assertEquals(listOf<Cue>(Cue.Say("Afkoelen. Rustig marcheren. ${plan.session.coolDown.how}", flush = true, hold = 2)), cues)
    }

    @Test
    fun the_warm_up_clock_waits_until_its_explanation_is_spoken() {
        val player = SessionPlayer(plan, SessionVariant.Proposal, clock = { now })
        val hold = (player.begin().single() as Cue.Say).hold

        player.wait(10_000)
        assertEquals("2:00", player.view().big)
        player.spoken(hold)
        player.wait(10_000)

        assertEquals("1:50", player.view().big)
    }

    @Test
    fun a_clock_waits_for_words_at_most_thirty_seconds() {
        val player = SessionPlayer(plan, SessionVariant.Proposal, clock = { now })
        player.begin()

        player.wait(SessionPlayer.MAX_HOLD_MS)
        assertEquals("2:00", player.view().big)
        player.wait(10_000)

        assertEquals("1:50", player.view().big)
    }

    @Test
    fun the_end_of_an_earlier_explanation_does_not_start_a_later_clock() {
        val player = SessionPlayer(plan, SessionVariant.Proposal, clock = { now })
        player.begin()
        player.skipTo("core-wall-plank")
        player.startTimed()
        player.next()
        player.next()
        player.next()

        player.spoken(1)
        player.wait(10_000)

        assertEquals(PlanStepKind.CoolDown, player.view().kind)
        assertEquals("2:00", player.view().big)
    }

    @Test
    fun steps_without_an_explanation_hold_nothing() {
        val player = player()
        player.skipTo("push-wall")

        val rest = player.next().single() as Cue.Say

        assertEquals(0, rest.hold)
        player.wait(10_000)
        assertEquals(SessionPlayer.clock(plan.session.steps[2].seconds - 10), player.view().big)
    }

    @Test
    fun makkelijker_plays_the_rung_below_and_back() {
        val player = player()
        player.skipTo("pull-ring-apart")

        player.toggleEasier()
        assertEquals("pull-prone-y", player.view().exercise.id)
        assertTrue(player.view().easier)
        player.toggleEasier()
        assertEquals("pull-ring-apart", player.view().exercise.id)
        player.toggleEasier()
        player.next()

        player.pause()
        player.end()
        assertEquals(listOf(SetLogDto("pull-prone-y", 8, 8)), player.log.exercises[2].sets)
        assertTrue(player.view().summary.rows.last().easier)
    }

    @Test
    fun makkelijker_at_the_bottom_of_a_ladder_lowers_the_target() {
        val player = player()
        player.skipTo("push-wall")

        player.toggleEasier()

        assertEquals("push-wall", player.view().exercise.id)
        assertEquals("5", player.view().big)
        assertEquals("", player.view().was)
    }

    @Test
    fun the_clock_stands_still_while_paused() {
        val player = player()
        player.wait(10_000)
        assertEquals("1:50", player.view().big)

        player.pause()
        player.wait(30_000)
        assertEquals("1:50", player.view().big)
        player.resume()
        player.wait(1000)

        assertEquals("1:49", player.view().big)
    }

    @Test
    fun ending_from_the_pause_sheet_asks_no_reason() {
        val player = player()
        player.pause()

        player.end()

        assertEquals(SessionOutcome.Ended, player.log.outcome)
        assertEquals(SessionStopDto(), player.log.stop)
        assertEquals("Training beëindigd", player.view().summary.title)
    }

    @Test
    fun a_stop_keeps_the_second_and_the_exercise_and_waits_for_a_reason() {
        val player = player()
        player.wait(120_000)
        player.wait(20_000)

        player.stop()

        assertEquals(Phase.Stopping, player.phase)
        assertEquals("Gestopt op 2:20 van 10:00", player.view().stoppedAt)
        assertEquals("Push-ups tegen de muur", player.view().stopExerciseName)
        assertEquals(emptyList<Cue>(), player.endAfterStop())
        assertEquals(emptyList<Cue>(), player.coolDownAfterStop())
        assertEquals(Phase.Stopping, player.phase)
        player.wait(5000)
        assertEquals("Gestopt op 2:20 van 10:00", player.view().stoppedAt)
    }

    @Test
    fun after_a_stop_the_cool_down_takes_two_minutes_without_the_stop_button() {
        val player = player()
        player.wait(140_000)
        player.stop()
        player.choose(StopReason.Muscle)

        player.hear(player.coolDownAfterStop())

        assertEquals(Phase.Playing, player.phase)
        assertEquals(PlanStepKind.CoolDown, player.view().kind)
        assertFalse(player.view().showStop)
        assertEquals("Afkoelen · nog 2:00", player.view().header)
        assertEquals("Hierna: klaar", player.view().next)
        player.wait(120_000)
        assertEquals(Phase.Finished, player.phase)
        assertEquals(SessionOutcome.Stopped, player.log.outcome)
        assertEquals(SessionStopDto(StopReason.Muscle, 140, "push-wall"), player.log.stop)
        assertEquals("Training gestopt", player.view().summary.title)
    }

    @Test
    fun back_from_the_stop_screen_is_the_pause_sheet() {
        val player = player()
        player.stop()
        player.choose(StopReason.Breath)

        player.cancelStop()

        assertEquals(Phase.Paused, player.phase)
        assertEquals(StopReason.None, player.stopReason)
    }

    @Test
    fun an_unwell_stop_offers_no_cool_down() {
        val player = player()
        player.stop()
        player.choose(StopReason.Unwell)

        assertFalse(player.view().canCoolDownAfterStop)
        assertEquals(emptyList<Cue>(), player.coolDownAfterStop())
        player.endAfterStop()

        assertEquals(SessionOutcome.Stopped, player.log.outcome)
        assertEquals(StopReason.Unwell, player.log.stop.reason)
        assertEquals("cardio-march", player.log.stop.exerciseId)
    }

    @Test
    fun a_stop_during_a_rest_names_the_exercise_just_done() {
        val player = player()
        player.skipTo("legs-sit-stand-hands")
        player.next()

        player.stop()
        player.choose(StopReason.Joint)
        player.endAfterStop()

        assertEquals("legs-sit-stand-hands", player.log.stop.exerciseId)
    }

    @Test
    fun the_header_and_bars_follow_the_session() {
        val player = player()
        assertEquals("Opwarmen · nog 10:20", player.view().header)
        assertEquals(List(5) { Bar.Open }, player.view().bars)
        assertEquals("Hierna: Push-ups tegen de muur · set 1 van 2", player.view().next)

        player.next()
        assertEquals("Oefening 1 van 5 · nog 8:20", player.view().header)
        assertEquals("herhalingen · set 1 van 2", player.view().unit)
        player.next()
        assertEquals("Oefening 1 van 5 · nog 7:46", player.view().header)
        assertEquals(listOf(Bar.Now, Bar.Open, Bar.Open, Bar.Open, Bar.Open), player.view().bars)
        assertEquals("Hierna: Opstaan uit stoel met handen", player.view().next)

        player.skipTo("core-wall-plank")
        assertEquals("Hierna: Push-ups tegen de muur · set 2 van 2", player.view().next)
        player.startTimed()
        player.next()
        player.next()
        assertEquals(listOf(Bar.Now, Bar.Did, Bar.Did, Bar.Did, Bar.Did), player.view().bars)
        assertEquals("herhalingen · set 2 van 2", player.view().unit)
        assertEquals("Hierna: afkoelen, dan klaar", player.view().next)
        player.next()
        assertEquals("Afkoelen · nog 2:00", player.view().header)
        assertEquals(List(5) { Bar.Did }, player.view().bars)
        assertEquals("Hierna: klaar", player.view().next)
    }

    @Test
    fun an_ended_session_counts_the_minutes_it_lasted() {
        val player = player()
        player.wait(240_000)
        now = now.plus(Duration.ofSeconds(50))
        player.next()

        player.pause()
        player.end()

        assertEquals("5 minuten · 1 oefening · 1 ronde", player.view().summary.line)
        assertEquals(5, SessionPlayer.minutesDone(SessionOutcome.Ended, 10, player.startedAt, Times.parse(player.log.endedAt)))
        assertEquals(10, SessionPlayer.minutesDone(SessionOutcome.Ended, 10, player.startedAt, player.startedAt.plusSeconds(3600)))
    }

    @Test
    fun a_plan_without_steps_finishes_at_once() {
        val player = SessionPlayer(PlanDto(), SessionVariant.RestOption, clock = { now })

        player.begin()

        assertEquals(Phase.Finished, player.phase)
        assertEquals("", player.view().exercise.id)
    }

    @Test
    fun the_cue_mode_picks_voice_beeps_or_both() {
        val cues = listOf(Cue.Say("Start."), Cue.Beep, Cue.LongBeep)

        assertEquals(listOf<Cue>(Cue.Say("Start.")), Cues.forMode(cues, CueMode.Voice))
        assertEquals(listOf<Cue>(Cue.Beep, Cue.Beep, Cue.LongBeep), Cues.forMode(cues, CueMode.Beeps))
        assertEquals(cues, Cues.forMode(cues, CueMode.Both))
    }
}
