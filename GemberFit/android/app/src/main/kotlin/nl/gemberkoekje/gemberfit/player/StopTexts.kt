package nl.gemberkoekje.gemberfit.player

import nl.gemberkoekje.gemberfit.api.StopReason

/** The words of the stop screen (the design's TooMuch screen, with D15). */
object StopTexts {
    /** The reasons in the order on screen. */
    val reasons: List<StopReason> = listOf(StopReason.Breath, StopReason.Muscle, StopReason.Joint, StopReason.Unwell)

    fun label(reason: StopReason): String = when (reason) {
        StopReason.Breath -> "Buiten adem"
        StopReason.Muscle -> "Spieren zijn op"
        StopReason.Joint -> "Er doet iets pijn"
        StopReason.Unwell -> "Duizelig, pijn op de borst of onwel"
        StopReason.None -> ""
    }

    /** What the reason changes, under its label. D15 drops "volgende keer vraag ik waar". */
    fun effect(reason: StopReason): String = when (reason) {
        StopReason.Breath -> "Kortere blokken, meer rust tussen oefeningen"
        StopReason.Muscle -> "Minder herhalingen of een makkelijkere versie"
        StopReason.Joint -> "Oefening gaat op pauze"
        StopReason.Unwell -> "Stop nu, zie hieronder"
        StopReason.None -> ""
    }

    /**
     * The box under the reasons once one is chosen. The other reasons change the plan from slice 5
     * on (D41); the screen already says what they will do. Unwell gets the safety box instead.
     */
    fun adjust(reason: StopReason, exercise: String): String = when (reason) {
        StopReason.Breath -> "Duidelijk. Je volgende trainingen krijgen kortere blokken en langere pauzes. $COUNTS"
        StopReason.Muscle -> "Duidelijk. $exercise gaat volgende keer een stapje terug. $COUNTS"
        StopReason.Joint -> "Duidelijk. $exercise staat op pauze tot jij zegt dat het weer gaat. Ik zet er iets anders voor in de plaats."
        StopReason.Unwell, StopReason.None -> ""
    }

    const val SAFETY_TITLE = "Stop en ga zitten."
    const val SAFETY_TEXT = "Heb je pijn op de borst, of gaat de duizeligheid niet binnen een paar minuten over? Bel 112. " +
        "Overleg met je huisarts voordat je weer gaat trainen."

    private const val COUNTS = "Vandaag telt gewoon mee voor je belasting."
}
