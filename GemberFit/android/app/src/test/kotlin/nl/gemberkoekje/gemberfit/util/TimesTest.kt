package nl.gemberkoekje.gemberfit.util

import org.junit.Assert.assertEquals
import org.junit.Test
import java.time.Instant
import java.time.ZoneId
import java.time.ZoneOffset

class TimesTest {
    private val amsterdam = ZoneId.of("Europe/Amsterdam")

    @Test
    fun a_time_keeps_the_offset_health_connect_gave_it() {
        val text = Times.iso(Instant.parse("2026-12-05T08:00:00Z"), ZoneOffset.ofHours(-5), amsterdam)

        assertEquals("2026-12-05T03:00:00.000-05:00", text)
    }

    @Test
    fun without_an_offset_a_time_takes_the_phones_offset_at_that_moment() {
        assertEquals("2026-12-05T09:00:00.000+01:00", Times.iso(Instant.parse("2026-12-05T08:00:00Z"), null, amsterdam))
        assertEquals("2026-07-05T10:00:00.000+02:00", Times.iso(Instant.parse("2026-07-05T08:00:00Z"), null, amsterdam))
    }

    @Test
    fun utc_times_end_in_z() {
        assertEquals("2026-12-05T08:00:00.000Z", Times.utc(Instant.parse("2026-12-05T08:00:00Z")))
    }

    @Test
    fun a_written_time_reads_back_as_the_same_moment() {
        val moment = Instant.parse("2026-12-05T08:00:01.250Z")

        assertEquals(moment, Times.parse(Times.iso(moment, ZoneOffset.ofHours(1))))
    }
}
