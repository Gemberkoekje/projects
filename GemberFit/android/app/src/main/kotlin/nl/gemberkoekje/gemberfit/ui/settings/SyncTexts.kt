package nl.gemberkoekje.gemberfit.ui.settings

import nl.gemberkoekje.gemberfit.api.SyncStatus
import nl.gemberkoekje.gemberfit.settings.SyncFailure
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.ZonedDateTime
import java.time.format.DateTimeFormatter
import java.util.Locale

/** The Dutch sentences of the Synchroniseren card. */
object SyncTexts {
    private val dutch: Locale = Locale.forLanguageTag("nl-NL")
    private val clock = DateTimeFormatter.ofPattern("HH:mm", dutch)
    private val dayMonth = DateTimeFormatter.ofPattern("d MMMM", dutch)
    private val dayMonthYear = DateTimeFormatter.ofPattern("d MMMM yyyy", dutch)

    /** "om 10:42" today, "gisteren om 10:42", otherwise "op 5 december om 10:42". */
    fun moment(at: Instant, now: Instant, zone: ZoneId): String {
        val time = at.atZone(zone)
        val today = now.atZone(zone).toLocalDate()
        return when (time.toLocalDate()) {
            today -> "om ${clock.format(time)}"
            today.minusDays(1) -> "gisteren om ${clock.format(time)}"
            else -> "op ${date(time, today)} om ${clock.format(time)}"
        }
    }

    /** "9 september", with the year when it isn't this year. */
    fun date(at: Instant, now: Instant, zone: ZoneId): String = date(at.atZone(zone), now.atZone(zone).toLocalDate())

    private fun date(time: ZonedDateTime, today: LocalDate): String =
        if (time.year == today.year) dayMonth.format(time) else dayMonthYear.format(time)

    /** How far a kind of data reaches: "10:38" today, "vannacht" for this morning's sleep, "gisteren", "3 december". */
    fun until(at: Instant, now: Instant, zone: ZoneId, sleep: Boolean = false): String {
        val time = at.atZone(zone)
        val today = now.atZone(zone).toLocalDate()
        return when {
            time.toLocalDate() == today && sleep && time.hour < 12 -> "vannacht"
            time.toLocalDate() == today -> clock.format(time)
            time.toLocalDate() == today.minusDays(1) -> "gisteren"
            else -> date(time, today)
        }
    }

    /**
     * "Gegevens vanaf 9 september. Hartslag tot 10:38, stappen tot 10:40, slaap tot vannacht."
     * Each half only when known; empty when neither is.
     */
    fun dataNote(earliest: Instant?, status: SyncStatus?, now: Instant, zone: ZoneId): String {
        val sentences = mutableListOf<String>()
        if (earliest != null) sentences += "Gegevens vanaf ${date(earliest, now, zone)}."
        if (status != null) {
            fun latest(type: String) = status.types.firstOrNull { it.type == type && it.count > 0 }?.let { Times.parse(it.latest) }
            val parts = listOfNotNull(
                latest("heartRate")?.let { "hartslag tot ${until(it, now, zone)}" },
                latest("steps")?.let { "stappen tot ${until(it, now, zone)}" },
                latest("sleep")?.let { "slaap tot ${until(it, now, zone, sleep = true)}" },
            )
            sentences += if (parts.isEmpty()) {
                "Nog geen hartslag, stappen of slaap op de server."
            } else {
                parts.joinToString(", ").replaceFirstChar { it.uppercase(dutch) } + "."
            }
        }
        return sentences.joinToString(" ")
    }

    /** Why the last sync failed, from its [SyncFailure] code; null when it didn't. */
    fun failure(code: String): String? = when {
        code.isEmpty() -> null
        code == SyncFailure.UNAUTHORIZED -> "De server kent de apparaatsleutel niet"
        code == SyncFailure.UNREACHABLE -> "Server niet bereikbaar"
        code.startsWith(SyncFailure.REFUSED) -> "De server weigerde de gegevens (${code.substringAfter(':')})"
        code == SyncFailure.HEALTH_CONNECT -> "Health Connect gaf een fout"
        else -> "Synchroniseren mislukt"
    }

    /** While the backfill runs: "Eerdere gegevens ophalen: nu bij 3 november." */
    fun backfill(reachedBack: Instant, now: Instant, zone: ZoneId): String =
        "Eerdere gegevens ophalen: nu bij ${date(reachedBack, now, zone)}."
}
