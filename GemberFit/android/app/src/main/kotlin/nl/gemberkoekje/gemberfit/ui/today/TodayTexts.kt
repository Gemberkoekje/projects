package nl.gemberkoekje.gemberfit.ui.today

import nl.gemberkoekje.gemberfit.api.PlanDto
import nl.gemberkoekje.gemberfit.api.PlanExerciseDto
import nl.gemberkoekje.gemberfit.api.PlanKind
import nl.gemberkoekje.gemberfit.plan.DayChoice
import nl.gemberkoekje.gemberfit.plan.LocalDay
import nl.gemberkoekje.gemberfit.plan.PlanFetch
import nl.gemberkoekje.gemberfit.player.SessionPlayer
import nl.gemberkoekje.gemberfit.util.Times
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import java.util.Locale

/** The six cards of Vandaag (mock/training.html), and None before the screen knows anything. */
enum class TodayCard { None, NoPlan, Proposal, Lighter, RestDay, RestChosen, Unwell, Done }

/**
 * What Vandaag shows: today's plan on the phone, the day's choice, how the last fetch went, and what
 * the phone's own events say about today (D43).
 */
data class TodayUi(
    val date: LocalDate,
    val plan: PlanDto? = null,
    val choice: DayChoice = DayChoice.None,
    val fetch: PlanFetch = PlanFetch.Idle,
    val local: LocalDay = LocalDay(),
) {
    val card: TodayCard get() = TodayTexts.card(plan, choice, fetch, local)
}

/** The rules and texts of Vandaag, apart from Compose so they can be tested. */
object TodayTexts {
    private val Dutch: Locale = Locale.forLanguageTag("nl-NL")
    private val DateFormat: DateTimeFormatter = DateTimeFormatter.ofPattern("EEEE d MMMM", Dutch)

    /**
     * An unwell stop comes first, for its safety message, then a logged session; the planner's rest
     * day has no choices; otherwise the user's choice for the day picks the card. The phone's own
     * events count before the backend has them (D43). Until slice 4c shows the walk, an outdoor day
     * shows its indoor session, or the rest day's card when the indoor week cap left none.
     */
    fun card(plan: PlanDto?, choice: DayChoice, fetch: PlanFetch, local: LocalDay = LocalDay()): TodayCard = when {
        plan == null || plan.kind == PlanKind.None -> TodayCard.NoPlan
        plan.unwell || local.unwell -> TodayCard.Unwell
        plan.done || local.session != null -> TodayCard.Done
        plan.kind == PlanKind.Rest -> TodayCard.RestDay
        plan.kind == PlanKind.Outdoor && plan.session.minutes == 0 -> TodayCard.RestDay
        choice == DayChoice.Lighter -> TodayCard.Lighter
        choice == DayChoice.Rest -> TodayCard.RestChosen
        else -> TodayCard.Proposal
    }

    /** "Maandag 7 december". */
    fun date(day: LocalDate): String = DateFormat.format(day).replaceFirstChar { it.titlecase(Dutch) }

    /** A place in the list, as the mock writes it: "Op bed" becomes "op bed". */
    fun place(where: String): String = where.replaceFirstChar { it.lowercase(Dutch) }

    fun warmUp(exercise: PlanExerciseDto): String = "Opwarmen: ${place(exercise.name)}"

    fun coolDown(exercise: PlanExerciseDto): String = "Afkoelen: ${place(exercise.name)}"

    /** A warm-up's or cool-down's seconds as "2 min". */
    fun minutes(seconds: Int): String = "${(seconds + 30) / 60} min"

    /** After the ✓ on the done card: "Hele lichaam, 10 min", with the minutes the session counts for. */
    fun done(local: LocalDay): String {
        val session = local.session ?: return "Hele lichaam"
        val minutes = try {
            SessionPlayer.minutesDone(session.outcome, session.plannedMinutes, Times.parse(session.startedAt), Times.parse(session.endedAt))
        } catch (e: DateTimeParseException) {
            return "Hele lichaam"
        }
        return "Hele lichaam, $minutes min"
    }

    /** Why there is no plan, under "Nog geen voorstel voor vandaag". */
    fun noPlan(fetch: PlanFetch): String = when (fetch) {
        PlanFetch.Fetching -> "Het voorstel wordt opgehaald."
        PlanFetch.NotConnected -> "Verbind eerst met de server, onder Instellingen."
        PlanFetch.Unauthorized -> "De server kent de sleutel van deze telefoon niet. Verbind opnieuw onder Instellingen."
        is PlanFetch.Refused -> "Onverwacht antwoord van de server (${fetch.code}). Probeer het later opnieuw."
        PlanFetch.Unreachable -> "De server is niet bereikbaar. Thuis, of onderweg met Tailscale aan, haalt de app het voorstel op."
        PlanFetch.Idle -> "De server heeft nog geen voorstel voor vandaag. Het uurlijkse synchroniseren haalt het op."
    }
}
