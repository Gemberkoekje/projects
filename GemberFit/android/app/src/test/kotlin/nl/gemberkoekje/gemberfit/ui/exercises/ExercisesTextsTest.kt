package nl.gemberkoekje.gemberfit.ui.exercises

import nl.gemberkoekje.gemberfit.api.ApiJson
import nl.gemberkoekje.gemberfit.api.Equipment
import nl.gemberkoekje.gemberfit.api.ExerciseListDto
import nl.gemberkoekje.gemberfit.api.ExercisePattern
import nl.gemberkoekje.gemberfit.api.LibraryExerciseDto
import nl.gemberkoekje.gemberfit.plan.PlanFetch
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

/** Oefeningen's rules on the backend's sample library (only the fitness ring on). */
class ExercisesTextsTest {
    private val sample = ApiJson.decodeFromString(ExerciseListDto.serializer(), File("../../backend/samples/exercises.json").readText())

    @Test
    fun the_ladders_come_in_the_order_of_d50_with_their_dutch_names() {
        val ladders = ExercisesTexts.ladders(sample)

        assertEquals(listOf("Duwen", "Benen", "Trekken", "Heupen", "Romp", "Kuiten", "Cardio", "Afkoelen"), ladders.map { it.title })
        assertEquals(32, ladders.sumOf { it.rungs.size })
    }

    @Test
    fun each_ladder_goes_from_easy_to_hard() {
        val shuffled = ExerciseListDto(sample.exercises.reversed())

        for (ladder in ExercisesTexts.ladders(shuffled)) {
            assertEquals(ladder.title, ladder.rungs.map { it.level }.sorted(), ladder.rungs.map { it.level })
        }
    }

    @Test
    fun no_ladder_has_more_than_one_rung_in_the_training() {
        val ladders = ExercisesTexts.ladders(sample)

        for (ladder in ladders) {
            assertTrue(ladder.title, ladder.rungs.count { it.current } <= 1)
        }
        assertEquals("pull-ring-apart", ladders.single { it.pattern == ExercisePattern.Pull }.rungs.single { it.current }.id)
    }

    @Test
    fun without_a_library_there_are_no_ladders() {
        assertEquals(emptyList<Ladder>(), ExercisesTexts.ladders(null))
        assertEquals(emptyList<Ladder>(), ExercisesTexts.ladders(ExerciseListDto()))
    }

    @Test
    fun a_ladder_this_app_does_not_know_is_left_out() {
        val list = ExerciseListDto(listOf(LibraryExerciseDto(id = "new", pattern = ExercisePattern.None, level = 1)))

        assertEquals(emptyList<Ladder>(), ExercisesTexts.ladders(list))
    }

    @Test
    fun the_rung_says_the_ladder_and_how_high() {
        val ladders = ExercisesTexts.ladders(sample)
        val ring = sample.exercises.single { it.id == "pull-ring-apart" }
        val pull = ladders.single { it.pattern == ExercisePattern.Pull }

        assertEquals("Trekken · trede ${ring.level} van ${pull.rungs.size}", ExercisesTexts.rung(ring, ladders))
    }

    @Test
    fun what_is_needed_names_the_equipment_that_is_off() {
        val nothing = ExercisesUi().gear

        assertEquals("Elastiek nodig", ExercisesTexts.need(Equipment.Band, nothing))
        assertEquals("Elastiek nodig", ExercisesTexts.need(Equipment.BandWithDoorAnchor, nothing))
        assertEquals("Deuranker nodig", ExercisesTexts.need(Equipment.BandWithDoorAnchor, nothing.copy(hasBand = true)))
        assertEquals("Mat nodig", ExercisesTexts.need(Equipment.Mat, nothing))
        assertEquals("Fitnessring nodig", ExercisesTexts.need(Equipment.Ring, nothing))
    }

    @Test
    fun the_sample_greys_out_the_band_and_mat_rungs_only() {
        val off = sample.exercises.filterNot { it.available }.map { it.equipment }.toSet()

        assertEquals(setOf(Equipment.Band, Equipment.BandWithDoorAnchor, Equipment.Mat), off)
    }

    @Test
    fun a_server_without_the_list_is_told_apart_from_other_refusals() {
        assertTrue(ExercisesTexts.noLibrary(PlanFetch.Refused(404)).contains("Werk de server bij"))
        assertTrue(ExercisesTexts.noLibrary(PlanFetch.Refused(500)).contains("(500)"))
        assertTrue(ExercisesTexts.noLibrary(PlanFetch.NotConnected).contains("Instellingen"))
    }

    @Test
    fun the_explanation_gets_the_texts_and_tempo_of_the_library() {
        val ring = sample.exercises.single { it.id == "pull-ring-apart" }

        val explained = ExercisesTexts.explained(ring)

        assertEquals(ring.id, explained.id)
        assertEquals(ring.where, explained.where)
        assertEquals(ring.steps, explained.steps)
        assertEquals(ring.watch, explained.watch)
        assertEquals(ring.secondsPerRep, explained.secondsPerRep)
    }
}
