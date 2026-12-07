package nl.gemberkoekje.gemberfit.ui.today

import nl.gemberkoekje.gemberfit.api.PlanDto
import nl.gemberkoekje.gemberfit.api.PlanExerciseDto
import nl.gemberkoekje.gemberfit.api.PlanKind
import nl.gemberkoekje.gemberfit.api.PlannedSessionDto
import nl.gemberkoekje.gemberfit.api.SessionLogDto
import nl.gemberkoekje.gemberfit.api.SessionOutcome
import nl.gemberkoekje.gemberfit.api.SessionVariant
import nl.gemberkoekje.gemberfit.plan.DayChoice
import nl.gemberkoekje.gemberfit.plan.LocalDay
import nl.gemberkoekje.gemberfit.plan.PlanFetch
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.LocalDate

class TodayTextsTest {
    private val indoor = PlanDto(id = "2026-12-07", date = "2026-12-07", version = 1, kind = PlanKind.Indoor, readiness = 68)

    private fun card(plan: PlanDto?, choice: DayChoice = DayChoice.None) = TodayTexts.card(plan, choice, PlanFetch.Idle)

    @Test
    fun without_a_plan_on_the_phone_vandaag_says_there_is_none() {
        assertEquals(TodayCard.NoPlan, card(null))
        assertEquals(TodayCard.NoPlan, card(PlanDto()))
    }

    @Test
    fun an_indoor_plan_shows_the_proposal_until_the_user_chooses() {
        assertEquals(TodayCard.Proposal, card(indoor))
        assertEquals(TodayCard.Lighter, card(indoor, DayChoice.Lighter))
        assertEquals(TodayCard.RestChosen, card(indoor, DayChoice.Rest))
    }

    @Test
    fun the_planners_rest_day_has_no_choices() {
        val rest = indoor.copy(kind = PlanKind.Rest, readiness = 21)

        assertEquals(TodayCard.RestDay, card(rest))
        assertEquals(TodayCard.RestDay, card(rest, DayChoice.Lighter))
    }

    @Test
    fun until_4c_an_outdoor_day_shows_its_indoor_session_or_the_rest_day() {
        val outdoor = indoor.copy(kind = PlanKind.Outdoor, session = PlannedSessionDto(variant = SessionVariant.Proposal, minutes = 10))

        assertEquals(TodayCard.Proposal, card(outdoor))
        assertEquals(TodayCard.Lighter, card(outdoor, DayChoice.Lighter))
        assertEquals(TodayCard.RestDay, card(outdoor.copy(session = PlannedSessionDto())))
    }

    @Test
    fun an_unwell_stop_comes_before_anything_else() {
        val unwell = indoor.copy(kind = PlanKind.Rest, unwell = true, done = true)

        assertEquals(TodayCard.Unwell, card(unwell, DayChoice.Lighter))
    }

    @Test
    fun a_logged_session_shows_the_day_as_done_whatever_was_chosen() {
        assertEquals(TodayCard.Done, card(indoor.copy(done = true), DayChoice.Rest))
    }

    @Test
    fun a_session_on_the_phone_shows_the_day_as_done_before_the_backend_has_it() {
        val local = LocalDay(session = played(SessionOutcome.Completed, "2026-12-07T18:10:24+01:00"), sessionQueued = true)

        assertEquals(TodayCard.Done, TodayTexts.card(indoor, DayChoice.None, PlanFetch.Unreachable, local))
        assertEquals("Hele lichaam, 10 min", TodayTexts.done(local))
    }

    @Test
    fun a_stopped_session_counts_the_minutes_it_lasted() {
        val local = LocalDay(session = played(SessionOutcome.Stopped, "2026-12-07T18:04:10+01:00"))

        assertEquals("Hele lichaam, 4 min", TodayTexts.done(local))
        assertEquals("Hele lichaam", TodayTexts.done(LocalDay()))
    }

    @Test
    fun an_unwell_stop_on_the_phone_shows_the_unwell_card_at_once() {
        assertEquals(TodayCard.Unwell, TodayTexts.card(indoor, DayChoice.None, PlanFetch.Idle, LocalDay(unwell = true)))
    }

    private fun played(outcome: SessionOutcome, endedAt: String) = SessionLogDto(
        id = "s",
        planDate = "2026-12-07",
        startedAt = "2026-12-07T18:00:00+01:00",
        endedAt = endedAt,
        plannedMinutes = 10,
        outcome = outcome,
    )

    @Test
    fun the_date_is_dutch_with_a_capital() {
        assertEquals("Maandag 7 december", TodayTexts.date(LocalDate.parse("2026-12-07")))
        assertEquals("Zondag 13 december", TodayTexts.date(LocalDate.parse("2026-12-13")))
    }

    @Test
    fun the_list_reads_as_in_the_mock() {
        assertEquals("op bed", TodayTexts.place("Op bed"))
        assertEquals("staand · fitnessring", TodayTexts.place("Staand · fitnessring"))
        assertEquals("Opwarmen: marcheren op de plaats", TodayTexts.warmUp(PlanExerciseDto(name = "Marcheren op de plaats")))
        assertEquals("Afkoelen: rustig marcheren", TodayTexts.coolDown(PlanExerciseDto(name = "Rustig marcheren")))
        assertEquals("2 min", TodayTexts.minutes(120))
        assertEquals("1 min", TodayTexts.minutes(60))
    }

    @Test
    fun without_a_plan_the_card_says_why() {
        assertTrue(TodayTexts.noPlan(PlanFetch.Unreachable).contains("Tailscale"))
        assertTrue(TodayTexts.noPlan(PlanFetch.Refused(500)).contains("(500)"))
        assertTrue(TodayTexts.noPlan(PlanFetch.NotConnected).contains("Instellingen"))
    }
}
