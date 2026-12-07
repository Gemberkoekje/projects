package nl.gemberkoekje.gemberfit.ui.figure

import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.int
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File
import kotlin.math.hypot

/** assets/figures.json against the backend's library (D48), and the geometry that poses it. */
class FigureTest {
    private val figures = Figures.parse(File("src/main/assets/figures.json").readText())
    private val library: List<JsonObject> = Json.parseToJsonElement(File("../../backend/GemberFit.core/Planning/exercises.json").readText())
        .jsonObject.getValue("exercises").jsonArray.map { it.jsonObject }

    private fun JsonObject.text(key: String): String = this[key]?.jsonPrimitive?.content ?: ""

    private fun figure(id: String): Figure = requireNotNull(figures[id]) { "No figure for $id" }

    @Test
    fun every_exercise_in_the_library_has_a_figure_and_every_figure_an_exercise() {
        val ids = library.map { it.text("id") }.toSet()

        assertEquals(emptySet<String>(), ids - figures.ids)
        assertEquals(emptySet<String>(), figures.ids - ids)
        assertEquals(32, figures.ids.size)
    }

    @Test
    fun every_figure_is_seen_from_the_side_or_the_front_with_a_box_and_two_ways_to_bend() {
        for (id in figures.ids) {
            val def = figure(id).def
            assertNotEquals(id, FigureView.None, def.view)
            assertEquals(id, 4, def.box.size)
            assertTrue(id, def.box[2] > 0 && def.box[3] > 0)
            for (bend in listOf(def.bend.arms, def.bend.legs)) {
                assertEquals(id, 2, bend.size)
                assertTrue(id, bend.all { it == 1 || it == -1 })
            }
            val band = def.band
            if (band != null) {
                assertEquals(id, 2, band.at.size)
                assertTrue(id, band.hands.isNotEmpty() && band.hands.all { it in 0..1 })
            }
        }
    }

    @Test
    fun the_frames_of_every_figure_start_at_zero_and_rise_below_one() {
        for (id in figures.ids) {
            val at = figure(id).def.frames.map { it.at ?: 0f }
            assertTrue(id, at.isNotEmpty())
            assertEquals(id, 0f, at.first())
            assertTrue(id, at.zipWithNext().all { (a, b) -> b > a })
            assertTrue(id, at.last() < 1f)
        }
    }

    @Test
    fun every_figure_poses_all_through_its_loop() {
        for (id in figures.ids) {
            val figure = figure(id)
            for (step in 0 until 100) {
                val skeleton = figure.skeletonAt(step / 100f)
                val points = listOf(skeleton.hip, skeleton.neck, skeleton.head) + skeleton.legs.flatten() + skeleton.arms.flatten()
                assertTrue(id, points.all { it.x.isFinite() && it.y.isFinite() })
            }
        }
    }

    @Test
    fun a_figure_for_an_exercise_on_time_has_its_own_loop_and_the_others_the_exercise_tempo() {
        for (exercise in library) {
            val id = exercise.text("id")
            val def = figure(id).def
            if (exercise.text("metric") == "seconds") {
                assertTrue("$id is on time: it needs a cycle", def.cycle > 0)
            } else {
                assertTrue("$id has no tempo", def.cycle > 0 || (exercise["secondsPerRep"]?.jsonPrimitive?.int ?: 0) > 0)
            }
        }
    }

    @Test
    fun every_exercise_on_the_bed_says_on_the_mat_as_the_figure_expects() {
        val onBed = figures.ids.filter { figure(it).def.prop == FigureProp.Bed }

        assertTrue(onBed.isNotEmpty())
        for (id in onBed) {
            val exercise = library.single { it.text("id") == id }
            assertEquals(id, ON_THE_MAT, exercise.text("whereOnMat"))
        }
    }

    @Test
    fun on_the_mat_the_figure_lies_lower_and_the_bed_becomes_a_mat() {
        val bed = figure("hinge-bridge")
        val mat = bed.onMat()

        assertEquals(FigureProp.Mat, mat.prop)
        assertEquals(bed.box[1] + Figure.BED_TO_MAT, mat.box[1])
        assertEquals(bed.poseAt(0.3f).hip.y + Figure.BED_TO_MAT, mat.poseAt(0.3f).hip.y, 0.001f)
        assertEquals(bed.poseAt(0.3f).hip.x, mat.poseAt(0.3f).hip.x, 0.001f)
    }

    @Test
    fun a_figure_off_the_bed_stays_as_it_is_on_the_mat() {
        val wall = figure("push-wall")

        assertTrue(wall.onMat() === wall)
    }

    @Test
    fun the_loop_takes_the_figure_cycle_else_the_exercise_tempo() {
        assertEquals(1.2, figure("cardio-march").cycleSeconds(0), 0.0001)
        assertEquals(1.2, figure("cardio-march").cycleSeconds(5), 0.0001)
        assertEquals(3.0, figure("push-wall").cycleSeconds(3), 0.0001)
        assertEquals(4.0, figure("push-wall").cycleSeconds(4), 0.0001)
    }

    @Test
    fun a_limb_in_reach_ends_on_the_target_with_both_parts_their_length() {
        val root = Point(10f, 10f)
        val target = Point(30f, 25f)

        val (joint, end) = ik(root, target, 15f, 14f, 1f)

        assertEquals(target.x, end.x, 0.001f)
        assertEquals(target.y, end.y, 0.001f)
        assertEquals(15f, distance(root, joint), 0.001f)
        assertEquals(14f, distance(joint, end), 0.001f)
    }

    @Test
    fun a_limb_out_of_reach_points_at_the_target() {
        val root = Point(0f, 0f)

        val (_, end) = ik(root, Point(100f, 0f), 15f, 14f, 1f)

        assertEquals(29f, distance(root, end), 0.02f)
        assertEquals(0f, end.y, 0.001f)
    }

    @Test
    fun the_sign_bends_the_joint_to_the_other_side() {
        val (up, _) = ik(Point(0f, 0f), Point(20f, 0f), 15f, 14f, 1f)
        val (down, _) = ik(Point(0f, 0f), Point(20f, 0f), 15f, 14f, -1f)

        assertTrue(up.y * down.y < 0)
        assertEquals(up.x, down.x, 0.001f)
    }

    @Test
    fun angles_count_from_straight_down_towards_the_front() {
        val down = dir(0f)
        val forward = dir(90f)
        val up = dir(180f)

        assertEquals(1f, down.y, 0.0001f)
        assertEquals(1f, forward.x, 0.0001f)
        assertEquals(-1f, up.y, 0.0001f)
    }

    @Test
    fun the_easing_is_slow_at_both_ends_and_half_way_in_the_middle() {
        assertEquals(0f, ease(0f), 0.0001f)
        assertEquals(0.5f, ease(0.5f), 0.0001f)
        assertEquals(1f, ease(1f), 0.0001f)
        assertTrue(ease(0.1f) < 0.1f)
    }

    @Test
    fun at_a_key_pose_the_figure_is_in_that_pose() {
        val figure = figure("push-wall")
        val keys = figure.def.frames.map { Figure.merge(figure.def.base, it) }

        assertEquals(keys[0], figure.poseAt(0f))
        assertEquals(keys[1], figure.poseAt(figure.def.frames[1].at ?: 0f))
    }

    @Test
    fun half_way_between_two_key_poses_the_figure_is_half_way() {
        val figure = figure("push-wall")
        val first = Figure.merge(figure.def.base, figure.def.frames[0])
        val second = Figure.merge(figure.def.base, figure.def.frames[1])
        val middle = (figure.def.frames[1].at ?: 0f) / 2

        val pose = figure.poseAt(middle)

        assertEquals((first.hip.x + second.hip.x) / 2, pose.hip.x, 0.001f)
        assertEquals((first.torso + second.torso) / 2, pose.torso, 0.001f)
    }

    @Test
    fun the_last_key_pose_runs_back_into_the_first() {
        val figure = figure("push-wall")
        val first = Figure.merge(figure.def.base, figure.def.frames[0])

        val pose = figure.poseAt(0.9999f)

        assertEquals(first.hip.x, pose.hip.x, 0.01f)
        assertEquals(first.torso, pose.torso, 0.01f)
    }

    @Test
    fun the_shoulders_neck_and_head_sit_along_the_torso() {
        val figure = figure("push-wall")
        val pose = figure.poseAt(0f)

        val skeleton = figure.skeleton(pose)

        assertEquals(Figure.SHOULDER, distance(pose.hip, skeleton.arms[0][0]), 0.001f)
        assertEquals(Figure.NECK, distance(pose.hip, skeleton.neck), 0.001f)
        assertEquals(Figure.HEAD, distance(skeleton.neck, skeleton.head), 0.001f)
    }

    @Test
    fun seen_from_the_front_the_shoulders_and_hips_are_apart() {
        val figure = figure("cardio-jacks-low")

        val skeleton = figure.skeletonAt(0f)

        assertEquals(2 * Figure.SHOULDER_HALF, skeleton.shoulders[1].x - skeleton.shoulders[0].x, 0.001f)
        assertEquals(2 * Figure.HIP_HALF, skeleton.hips[1].x - skeleton.hips[0].x, 0.001f)
    }

    @Test
    fun a_pose_without_hands_is_an_error_in_the_file() {
        val failure = runCatching { Figure.merge(KeyPose(hip = listOf(1f, 2f), torso = 180f), KeyPose(feet = listOf(listOf(0f, 0f), listOf(0f, 0f)))) }

        assertTrue(failure.isFailure)
    }

    private fun distance(a: Point, b: Point) = hypot(b.x - a.x, b.y - a.y)
}
