package nl.gemberkoekje.gemberfit.player

import nl.gemberkoekje.gemberfit.settings.CueMode

/** Which cues play in the cue mode from Instellingen (D42). */
object Cues {
    /** Stem speaks and doesn't beep; Piepjes beeps where the voice would speak; Beide does both. */
    fun forMode(cues: List<Cue>, mode: CueMode): List<Cue> = when (mode) {
        CueMode.Voice -> cues.filterIsInstance<Cue.Say>()
        CueMode.Beeps -> cues.map { if (it is Cue.Say) Cue.Beep else it }
        CueMode.Both -> cues
    }
}
