package nl.gemberkoekje.gemberfit.util

import java.time.Instant
import java.time.OffsetDateTime
import java.time.ZoneId
import java.time.ZoneOffset
import java.time.format.DateTimeFormatter

/** Times as the backend reads them: ISO 8601 with milliseconds and the zone offset. */
object Times {
    private val format: DateTimeFormatter = DateTimeFormatter.ofPattern("yyyy-MM-dd'T'HH:mm:ss.SSSXXX")

    /**
     * [instant] with the record's own [offset], or the phone's offset at that moment when Health
     * Connect has none (PLAN.md D17). `OffsetDateTime.toString()` would drop zero seconds.
     */
    fun iso(instant: Instant, offset: ZoneOffset?, zone: ZoneId = ZoneId.systemDefault()): String =
        OffsetDateTime.ofInstant(instant, offset ?: zone.rules.getOffset(instant)).format(format)

    /** [instant] in UTC, as the start of an hour of steps. */
    fun utc(instant: Instant): String = iso(instant, ZoneOffset.UTC)

    /** The moment an ISO 8601 time with an offset stands for. */
    fun parse(text: String): Instant = OffsetDateTime.parse(text).toInstant()
}
