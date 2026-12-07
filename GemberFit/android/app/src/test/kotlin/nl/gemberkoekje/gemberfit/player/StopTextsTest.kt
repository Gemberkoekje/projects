package nl.gemberkoekje.gemberfit.player

import nl.gemberkoekje.gemberfit.api.StopReason
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test

class StopTextsTest {
    @Test
    fun the_four_reasons_are_on_screen_in_the_designs_order() {
        assertEquals(listOf("Buiten adem", "Spieren zijn op", "Er doet iets pijn", "Duizelig, pijn op de borst of onwel"), StopTexts.reasons.map(StopTexts::label))
    }

    @Test
    fun er_doet_iets_pijn_promises_no_question_d15() {
        assertEquals("Oefening gaat op pauze", StopTexts.effect(StopReason.Joint))
    }

    @Test
    fun the_adjust_text_names_the_exercise() {
        assertEquals(
            "Duidelijk. Bruggetje gaat volgende keer een stapje terug. Vandaag telt gewoon mee voor je belasting.",
            StopTexts.adjust(StopReason.Muscle, "Bruggetje"),
        )
        assertTrue(StopTexts.adjust(StopReason.Joint, "Bruggetje").startsWith("Duidelijk. Bruggetje staat op pauze"))
        assertEquals("", StopTexts.adjust(StopReason.Unwell, "Bruggetje"))
    }
}
