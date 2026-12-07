package nl.gemberkoekje.gemberfit.ui.settings

import nl.gemberkoekje.gemberfit.api.SyncStatus
import nl.gemberkoekje.gemberfit.api.TypeStatus
import nl.gemberkoekje.gemberfit.settings.SyncFailure
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import java.time.Instant
import java.time.ZoneId

class SyncTextsTest {
    private val zone = ZoneId.of("Europe/Amsterdam")
    private val now = Instant.parse("2026-12-06T09:45:00Z") // 10:45 in Amsterdam
    private val nothing = "0001-01-01T00:00:00+00:00"

    @Test
    fun a_sync_today_shows_its_time() {
        assertEquals("om 10:42", SyncTexts.moment(Instant.parse("2026-12-06T09:42:00Z"), now, zone))
    }

    @Test
    fun a_sync_yesterday_or_earlier_says_when() {
        assertEquals("gisteren om 22:10", SyncTexts.moment(Instant.parse("2026-12-05T21:10:00Z"), now, zone))
        assertEquals("op 3 december om 08:00", SyncTexts.moment(Instant.parse("2026-12-03T07:00:00Z"), now, zone))
    }

    @Test
    fun the_note_says_where_the_data_starts_and_how_far_it_reaches() {
        val status = SyncStatus(
            listOf(
                TypeStatus("heartRate", 10, "2026-12-06T10:38:00+01:00"),
                TypeStatus("restingHeartRate", 3, "2026-12-06T00:00:00+01:00"),
                TypeStatus("sleep", 2, "2026-12-06T07:10:00+01:00"),
                TypeStatus("steps", 20, "2026-12-06T09:40:00Z"),
            ),
        )

        val note = SyncTexts.dataNote(Instant.parse("2026-09-09T06:00:00Z"), status, now, zone)

        assertEquals("Gegevens vanaf 9 september. Hartslag tot 10:38, stappen tot 10:40, slaap tot vannacht.", note)
    }

    @Test
    fun kinds_without_data_are_left_out() {
        val status = SyncStatus(listOf(TypeStatus("heartRate", 0, nothing), TypeStatus("steps", 4, "2026-12-05T18:00:00Z")))

        assertEquals("Stappen tot gisteren.", SyncTexts.dataNote(null, status, now, zone))
    }

    @Test
    fun a_server_without_data_says_so() {
        val status = SyncStatus(listOf(TypeStatus("heartRate", 0, nothing)))

        assertEquals("Nog geen hartslag, stappen of slaap op de server.", SyncTexts.dataNote(null, status, now, zone))
    }

    @Test
    fun data_from_another_year_names_the_year() {
        assertEquals("Gegevens vanaf 20 december 2025.", SyncTexts.dataNote(Instant.parse("2025-12-20T12:00:00Z"), null, now, zone))
    }

    @Test
    fun failures_read_as_dutch_sentences() {
        assertNull(SyncTexts.failure(""))
        assertEquals("Server niet bereikbaar", SyncTexts.failure(SyncFailure.UNREACHABLE))
        assertEquals("De server weigerde de gegevens (400)", SyncTexts.failure("${SyncFailure.REFUSED}:400"))
    }
}
