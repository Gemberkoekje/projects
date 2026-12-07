package nl.gemberkoekje.gemberfit.ui.today

import nl.gemberkoekje.gemberfit.api.PlanDto
import nl.gemberkoekje.gemberfit.api.PlanExerciseDto
import nl.gemberkoekje.gemberfit.api.PlanKind
import nl.gemberkoekje.gemberfit.plan.DayChoice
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
    fun an_unwell_stop_comes_before_anything_else() {
        val unwell = indoor.copy(kind = PlanKind.Rest, unwell = true, done = true)

        assertEquals(TodayCard.Unwell, card(unwell, DayChoice.Lighter))
    }

    @Test
    fun a_logged_session_shows_the_day_as_done_whatever_was_chosen() {
        assertEquals(TodayCard.Done, card(indoor.copy(done = true), DayChoice.Rest))
    }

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
