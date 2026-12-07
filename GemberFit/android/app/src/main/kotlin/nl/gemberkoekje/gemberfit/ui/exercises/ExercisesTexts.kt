package nl.gemberkoekje.gemberfit.ui.exercises

import nl.gemberkoekje.gemberfit.api.Equipment
import nl.gemberkoekje.gemberfit.api.ExerciseListDto
import nl.gemberkoekje.gemberfit.api.ExercisePattern
import nl.gemberkoekje.gemberfit.api.LibraryExerciseDto
import nl.gemberkoekje.gemberfit.api.PlanExerciseDto
import nl.gemberkoekje.gemberfit.api.ProfileDto
import nl.gemberkoekje.gemberfit.plan.PlanFetch

/** One ladder of Oefeningen: its Dutch name and its rungs from easy to hard. */
data class Ladder(val pattern: ExercisePattern, val title: String, val rungs: List<LibraryExerciseDto>)

/** What Oefeningen shows: the library on the phone, the user's equipment, and how the last fetch went. */
data class ExercisesUi(
    val library: ExerciseListDto? = null,
    val gear: ProfileDto = ProfileDto(age = 0, maxHeartRateOverride = 0, strengthPerWeek = 0),
    val fetch: PlanFetch = PlanFetch.Idle,
) {
    val ladders: List<Ladder> get() = ExercisesTexts.ladders(library)
}

/** The rules and texts of Oefeningen (D50), apart from Compose so they can be tested. */
object ExercisesTexts {
    /** The ladders in the order of D50, each with its Dutch name. */
    private val Titles = listOf(
        ExercisePattern.Push to "Duwen",
        ExercisePattern.Legs to "Benen",
        ExercisePattern.Pull to "Trekken",
        ExercisePattern.Hinge to "Heupen",
        ExercisePattern.Core to "Romp",
        ExercisePattern.Calves to "Kuiten",
        ExercisePattern.Cardio to "Cardio",
        ExercisePattern.CoolDown to "Afkoelen",
    )

    /** The library by ladder, from easy to hard; a ladder this app doesn't know is left out. */
    fun ladders(library: ExerciseListDto?): List<Ladder> {
        val exercises = library?.exercises ?: return emptyList()
        return Titles.mapNotNull { (pattern, title) ->
            val rungs = exercises.filter { it.pattern == pattern }.sortedBy { it.level }
            if (rungs.isEmpty()) null else Ladder(pattern, title, rungs)
        }
    }

    /** "Trekken · trede 2 van 6", over the explanation. */
    fun rung(exercise: LibraryExerciseDto, ladders: List<Ladder>): String {
        val ladder = ladders.firstOrNull { it.pattern == exercise.pattern } ?: return ""
        return "${ladder.title} · trede ${exercise.level} van ${ladder.rungs.size}"
    }

    /**
     * What an exercise whose equipment is off needs: "Elastiek nodig". With the band on but no door
     * anchor, the anchor is what's missing.
     */
    fun need(equipment: Equipment, gear: ProfileDto): String = when (equipment) {
        Equipment.Band -> "Elastiek nodig"
        Equipment.BandWithDoorAnchor -> if (gear.hasBand) "Deuranker nodig" else "Elastiek nodig"
        Equipment.Mat -> "Mat nodig"
        Equipment.Ring -> "Fitnessring nodig"
        Equipment.Nothing, Equipment.Chair, Equipment.Counter, Equipment.Wall, Equipment.Table, Equipment.None -> "Materiaal nodig"
    }

    /** Why there is no list yet, under "Nog geen oefeningen". */
    fun noLibrary(fetch: PlanFetch): String = when (fetch) {
        PlanFetch.Fetching -> "De oefeningen worden opgehaald."
        PlanFetch.NotConnected -> "Verbind eerst met de server, onder Instellingen."
        PlanFetch.Unauthorized -> "De server kent de sleutel van deze telefoon niet. Verbind opnieuw onder Instellingen."
        // A server from before slice 3d1 has no list yet.
        is PlanFetch.Refused -> if (fetch.code == NOT_FOUND) {
            "De server heeft de lijst nog niet. Werk de server bij naar de nieuwste versie."
        } else {
            "Onverwacht antwoord van de server (${fetch.code}). Probeer het later opnieuw."
        }
        PlanFetch.Unreachable -> "De server is niet bereikbaar. Thuis, of onderweg met Tailscale aan, haalt de app de lijst op."
        PlanFetch.Idle -> "Nog niets opgehaald. Probeer het opnieuw."
    }

    /** The library's exercise as the explanation shows it; its figure and texts are the same. */
    fun explained(exercise: LibraryExerciseDto) = PlanExerciseDto(
        id = exercise.id,
        name = exercise.name,
        how = exercise.how,
        setup = exercise.setup,
        steps = exercise.steps,
        watch = exercise.watch,
        where = exercise.where,
        metric = exercise.metric,
        perSide = exercise.perSide,
        secondsPerRep = exercise.secondsPerRep,
    )

    private const val NOT_FOUND = 404
}
