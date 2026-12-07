package nl.gemberkoekje.gemberfit.plan

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map
import kotlinx.serialization.SerializationException
import nl.gemberkoekje.gemberfit.api.ApiJson
import nl.gemberkoekje.gemberfit.api.PlanDto
import java.time.Instant
import java.time.LocalDate
import java.time.format.DateTimeParseException

/** What the user chose on Vandaag for the day: nothing (the proposal), lighter, or rest (D40). */
enum class DayChoice { None, Lighter, Rest }

/** The plans and day choices on the phone, so Vandaag works without the server (D43). */
class PlanCache(private val dao: PlanDao) {

    /** The plan for [date], or null when the phone has none. */
    fun plan(date: LocalDate): Flow<PlanDto?> = dao.plan(date.toString()).map { row -> row?.let { read(it.json) } }

    fun choice(date: LocalDate): Flow<DayChoice> = dao.choice(date.toString()).map { row ->
        DayChoice.entries.firstOrNull { it.name == row?.choice } ?: DayChoice.None
    }

    /** Keeps [plan] for its day and forgets what is older than a week. A plan without a day is ignored. */
    suspend fun save(plan: PlanDto, fetchedAt: Instant) {
        val date = try {
            LocalDate.parse(plan.date)
        } catch (e: DateTimeParseException) {
            return
        }
        dao.save(PlanRow(plan.date, plan.version, ApiJson.encodeToString(PlanDto.serializer(), plan), fetchedAt.toEpochMilli()))
        val before = date.minusDays(KEEP_DAYS).toString()
        dao.forgetPlansBefore(before)
        dao.forgetChoicesBefore(before)
    }

    suspend fun choose(date: LocalDate, choice: DayChoice) {
        dao.choose(DayChoiceRow(date.toString(), choice.name))
    }

    private fun read(json: String): PlanDto? = try {
        ApiJson.decodeFromString(PlanDto.serializer(), json)
    } catch (e: SerializationException) {
        null
    } catch (e: IllegalArgumentException) {
        null
    }

    private companion object {
        const val KEEP_DAYS = 7L
    }
}

/** How the last fetch of the plan went, for Vandaag's "Nog geen voorstel" card. */
sealed interface PlanFetch {
    /** Nothing fetched yet, or the last fetch worked. */
    data object Idle : PlanFetch
    data object Fetching : PlanFetch

    /** Instellingen has no server address and key yet. */
    data object NotConnected : PlanFetch
    data object Unreachable : PlanFetch
    data object Unauthorized : PlanFetch
    data class Refused(val code: Int) : PlanFetch
}
