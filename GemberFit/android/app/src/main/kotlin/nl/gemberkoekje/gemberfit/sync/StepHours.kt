package nl.gemberkoekje.gemberfit.sync

import nl.gemberkoekje.gemberfit.api.StepsHourDto
import nl.gemberkoekje.gemberfit.health.TimeSpan
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Instant
import java.time.temporal.ChronoUnit

/** Hours of steps as the backend keeps them: whole UTC hours of 60 minute totals (PLAN.md D13). */
object StepHours {
    const val MINUTES_PER_HOUR = 60

    fun hourStart(instant: Instant): Instant = instant.truncatedTo(ChronoUnit.HOURS)

    fun dayStart(instant: Instant): Instant = instant.truncatedTo(ChronoUnit.DAYS)

    /** Every whole UTC hour that [span] touches; a span of no length still touches its hour. */
    fun hoursTouched(span: TimeSpan): List<Instant> {
        val first = hourStart(span.start)
        val hours = mutableListOf(first)
        var hour = first.plus(1, ChronoUnit.HOURS)
        while (hour < span.end) {
            hours += hour
            hour = hour.plus(1, ChronoUnit.HOURS)
        }
        return hours
    }

    /** Every whole UTC hour from [start] up to [end]. */
    fun hoursBetween(start: Instant, end: Instant): List<Instant> =
        if (end <= start) emptyList() else hoursTouched(TimeSpan(start, end))

    /** The hours of [minutes] that have any steps. */
    fun withSteps(minutes: Map<Instant, Long>): List<Instant> =
        minutes.filterValues { it > 0 }.keys.map(::hourStart).distinct().sorted()

    /**
     * Each of [hours] with its 60 minute totals from [minutes] (minute start → steps). Hours without
     * steps come out as 60 zeros, which is how a deletion reaches the backend.
     */
    fun build(hours: Collection<Instant>, minutes: Map<Instant, Long>): List<StepsHourDto> {
        val perMinute = HashMap<Instant, Long>()
        for ((minute, steps) in minutes) {
            perMinute.merge(minute.truncatedTo(ChronoUnit.MINUTES), steps, Long::plus)
        }
        return hours.distinct().sorted().map { hour ->
            val counts = (0 until MINUTES_PER_HOUR).map { m ->
                (perMinute[hour.plus(m.toLong(), ChronoUnit.MINUTES)] ?: 0L).toInt()
            }
            StepsHourDto(Times.utc(hour), counts)
        }
    }
}
