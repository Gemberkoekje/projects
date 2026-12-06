package nl.gemberkoekje.gemberfit.sync

import nl.gemberkoekje.gemberfit.health.TimeSpan
import org.junit.Assert.assertEquals
import org.junit.Test
import java.time.Instant

class StepHoursTest {
    private fun at(text: String): Instant = Instant.parse(text)

    @Test
    fun a_span_of_no_length_still_touches_its_hour() {
        val span = TimeSpan(at("2026-12-06T08:15:00Z"), at("2026-12-06T08:15:00Z"))

        assertEquals(listOf(at("2026-12-06T08:00:00Z")), StepHours.hoursTouched(span))
    }

    @Test
    fun a_span_ending_on_the_hour_does_not_touch_the_next_hour() {
        val span = TimeSpan(at("2026-12-06T08:10:00Z"), at("2026-12-06T09:00:00Z"))

        assertEquals(listOf(at("2026-12-06T08:00:00Z")), StepHours.hoursTouched(span))
    }

    @Test
    fun a_span_across_hours_touches_each_of_them() {
        val span = TimeSpan(at("2026-12-06T08:50:00Z"), at("2026-12-06T10:05:00Z"))

        assertEquals(
            listOf(at("2026-12-06T08:00:00Z"), at("2026-12-06T09:00:00Z"), at("2026-12-06T10:00:00Z")),
            StepHours.hoursTouched(span),
        )
    }

    @Test
    fun hours_between_an_end_before_the_start_is_empty() {
        assertEquals(emptyList<Instant>(), StepHours.hoursBetween(at("2026-12-06T09:00:00Z"), at("2026-12-06T08:00:00Z")))
    }

    @Test
    fun only_hours_with_steps_count_as_having_steps() {
        val minutes = mapOf(
            at("2026-12-06T08:05:00Z") to 0L,
            at("2026-12-06T09:05:00Z") to 12L,
            at("2026-12-06T09:30:00Z") to 3L,
        )

        assertEquals(listOf(at("2026-12-06T09:00:00Z")), StepHours.withSteps(minutes))
    }

    @Test
    fun an_hour_is_built_from_its_sixty_minutes_with_zeros_where_nothing_was_walked() {
        val minutes = mapOf(
            at("2026-12-06T08:00:00Z") to 10L,
            at("2026-12-06T08:59:00Z") to 20L,
            at("2026-12-06T09:00:00Z") to 99L,
        )

        val hour = StepHours.build(listOf(at("2026-12-06T08:00:00Z")), minutes).single()

        assertEquals("2026-12-06T08:00:00.000Z", hour.start)
        assertEquals(60, hour.minutes.size)
        assertEquals(10, hour.minutes.first())
        assertEquals(20, hour.minutes.last())
        assertEquals(30, hour.minutes.sum())
    }

    @Test
    fun an_hour_without_steps_is_sixty_zeros() {
        val hour = StepHours.build(listOf(at("2026-12-06T08:00:00Z")), emptyMap()).single()

        assertEquals(List(60) { 0 }, hour.minutes)
    }

    @Test
    fun hours_come_out_once_and_in_order() {
        val hours = listOf(at("2026-12-06T09:00:00Z"), at("2026-12-06T08:00:00Z"), at("2026-12-06T09:00:00Z"))

        assertEquals(
            listOf("2026-12-06T08:00:00.000Z", "2026-12-06T09:00:00.000Z"),
            StepHours.build(hours, emptyMap()).map { it.start },
        )
    }
}
