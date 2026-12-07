package nl.gemberkoekje.gemberfit.plan

import nl.gemberkoekje.gemberfit.api.FeelFineDto
import nl.gemberkoekje.gemberfit.api.SessionLogDto
import nl.gemberkoekje.gemberfit.api.SessionOutcome
import nl.gemberkoekje.gemberfit.api.SessionStopDto
import nl.gemberkoekje.gemberfit.api.StopReason
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.Instant
import java.time.LocalDate

class LocalDayTest {
    private val today = LocalDate.parse("2026-12-07")

    private fun session(id: String, at: String, planDate: String = "2026-12-07", reason: StopReason = StopReason.None, sent: Boolean = false) =
        QueuedEvent(
            id,
            Instant.parse(at),
            sent,
            session = SessionLogDto(
                id = id,
                planDate = planDate,
                outcome = if (reason == StopReason.None) SessionOutcome.Completed else SessionOutcome.Stopped,
                stop = SessionStopDto(reason),
            ),
        )

    private fun feelFine(id: String, at: String) = QueuedEvent(id, Instant.parse(at), false, feelFine = FeelFineDto(id, at))

    @Test
    fun nothing_on_the_phone_is_an_ordinary_day() {
        assertEquals(LocalDay(), LocalDay.of(emptyList(), today))
    }

    @Test
    fun the_last_session_of_today_counts_and_says_whether_it_waits() {
        val day = LocalDay.of(
            listOf(
                session("yesterday", "2026-12-06T18:00:00Z", planDate = "2026-12-06"),
                session("morning", "2026-12-07T08:00:00Z", sent = true),
                session("evening", "2026-12-07T18:00:00Z"),
            ),
            today,
        )

        assertEquals("evening", day.session?.id)
        assertTrue(day.sessionQueued)
    }

    @Test
    fun a_session_of_another_day_does_not_count() {
        val day = LocalDay.of(listOf(session("yesterday", "2026-12-06T18:00:00Z", planDate = "2026-12-06", sent = true)), today)

        assertNull(day.session)
        assertFalse(day.sessionQueued)
    }

    @Test
    fun an_unwell_stop_lasts_until_ik_voel_me_weer_goed() {
        val unwell = session("stop", "2026-12-06T18:00:00Z", planDate = "2026-12-06", reason = StopReason.Unwell, sent = true)

        assertTrue(LocalDay.of(listOf(unwell), today).unwell)

        val day = LocalDay.of(listOf(unwell, feelFine("fine", "2026-12-07T09:00:00Z")), today)
        assertFalse(day.unwell)
        assertTrue(day.feelFineGiven)
    }

    @Test
    fun a_new_unwell_stop_after_ik_voel_me_weer_goed_counts_again() {
        val day = LocalDay.of(
            listOf(
                feelFine("fine", "2026-12-06T09:00:00Z"),
                session("stop", "2026-12-07T08:00:00Z", reason = StopReason.Unwell),
            ),
            today,
        )

        assertTrue(day.unwell)
        assertFalse(day.feelFineGiven)
    }

    @Test
    fun other_stop_reasons_are_not_unwell() {
        val day = LocalDay.of(listOf(session("stop", "2026-12-07T08:00:00Z", reason = StopReason.Joint)), today)

        assertFalse(day.unwell)
        assertEquals(SessionOutcome.Stopped, day.session?.outcome)
    }
}
