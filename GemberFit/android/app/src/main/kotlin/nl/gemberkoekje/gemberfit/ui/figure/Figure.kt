package nl.gemberkoekje.gemberfit.ui.figure

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import kotlin.math.PI
import kotlin.math.abs
import kotlin.math.cos
import kotlin.math.hypot
import kotlin.math.max
import kotlin.math.sin
import kotlin.math.sqrt

// The moving line figure of an exercise (PLAN.md D48), as assets/figures.json describes it. The
// geometry lives here, free of Android types, so it is tested on the JVM; FigureCanvas.kt draws it.
// mock/figuren.html draws the same file in a browser: keep the two in step.

/** exercises.json's `whereOnMat` for every exercise done on the bed; FigureTest checks it. */
const val ON_THE_MAT = "Op de mat"

/** A point of the 160 × 120 drawing; y grows downwards and the floor is at y 112. */
data class Point(val x: Float, val y: Float) {
    operator fun plus(other: Point) = Point(x + other.x, y + other.y)

    operator fun times(factor: Float) = Point(x * factor, y * factor)

    companion object {
        fun of(pair: List<Float>): Point {
            require(pair.size == 2) { "A point has an x and a y, not $pair" }
            return Point(pair[0], pair[1])
        }
    }
}

/** Seen from the side (the default), or from the front for a movement that goes sideways. */
@Serializable
enum class FigureView {
    @SerialName("none") None,
    @SerialName("side") Side,
    @SerialName("front") Front,
}

/** The furniture behind the figure; `none` is the bare floor. */
@Serializable
enum class FigureProp {
    @SerialName("none") None,
    @SerialName("wall") Wall,
    @SerialName("door") Door,
    @SerialName("chair") Chair,
    @SerialName("bed") Bed,
    @SerialName("counter") Counter,
    @SerialName("counterBeside") CounterBeside,
    @SerialName("table") Table,
    @SerialName("mat") Mat,
    @SerialName("ring") Ring,
}

/** figures.json: a figure per exercise id. */
@Serializable
data class FigureFile(val comment: String = "", val figures: Map<String, FigureDef> = emptyMap())

@Serializable
data class FigureDef(
    val view: FigureView = FigureView.None,
    val prop: FigureProp = FigureProp.None,
    /** Seconds per loop; 0 takes the exercise's secondsPerRep. */
    val cycle: Double = 0.0,
    /** The part of the drawing shown: x, y, width, height. */
    val box: List<Float> = emptyList(),
    /** Which way the elbows and knees bend, +1 or −1, near limb first. */
    val bend: Bend = Bend(),
    /** An elastic band from a fixed point to one or both hands. */
    val band: Band? = null,
    /** What every frame has in common. */
    val base: KeyPose = KeyPose(),
    /** The key poses of one loop, by [KeyPose.at]. */
    val frames: List<KeyPose> = emptyList(),
)

@Serializable
data class Bend(val arms: List<Int> = emptyList(), val legs: List<Int> = emptyList())

@Serializable
data class Band(val at: List<Float> = emptyList(), val hands: List<Int> = emptyList())

/** A key pose as written: what a frame leaves out comes from the figure's base. */
@Serializable
data class KeyPose(
    /** Where in the loop, from 0 up to 1. */
    val at: Float? = null,
    val hip: List<Float>? = null,
    /** Degrees from straight down, positive towards +x: 180 is upright. */
    val torso: Float? = null,
    /** The head's angle on top of the torso's. */
    val tilt: Float? = null,
    val hands: List<List<Float>>? = null,
    val feet: List<List<Float>>? = null,
    /** The angle of each foot; left out, a side view points them forward. */
    val toes: List<Float>? = null,
    /** Shorter arms for a figure seen lying from above. */
    val armScale: Float? = null,
)

/** A whole pose: a key pose merged with its base, or eased between two of them. */
data class Pose(
    val hip: Point,
    val torso: Float,
    val tilt: Float,
    val hands: List<Point>,
    val feet: List<Point>,
    val toes: List<Float>?,
    val armScale: Float,
) {
    fun moved(by: Point) = copy(hip = hip + by, hands = hands.map { it + by }, feet = feet.map { it + by })
}

/** The lines to draw for a pose: limb 0 is the near one. */
data class Skeleton(
    val hip: Point,
    val neck: Point,
    val head: Point,
    val shoulders: List<Point>,
    val hips: List<Point>,
    /** Hip, knee, ankle, toe. */
    val legs: List<List<Point>>,
    /** Shoulder, elbow, hand. */
    val arms: List<List<Point>>,
)

/** One exercise's figure, ready to pose at any point of its loop. */
class Figure(val def: FigureDef, private val shift: Point = Point(0f, 0f)) {
    val view: FigureView get() = def.view
    val prop: FigureProp = if (shift.y != 0f && def.prop == FigureProp.Bed) FigureProp.Mat else def.prop

    /** [FigureDef.box], moved with the figure. */
    val box: List<Float> = if (def.box.size == 4) listOf(def.box[0] + shift.x, def.box[1] + shift.y, def.box[2], def.box[3]) else def.box

    val band: Band? get() = def.band
    val bendArms: List<Int> get() = def.bend.arms
    val bendLegs: List<Int> get() = def.bend.legs

    private val keys: List<Pair<Float, Pose>> = def.frames.map { frame -> (frame.at ?: 0f) to merge(def.base, frame).moved(shift) }

    /** Where the band is tied, moved with the figure. */
    val bandAt: Point? = def.band?.let { Point.of(it.at) + shift }

    /** The same figure on the floor, with a mat for the bed: for an exercise done "Op de mat". */
    fun onMat(): Figure = if (def.prop == FigureProp.Bed) Figure(def, Point(0f, BED_TO_MAT)) else this

    /** Seconds per loop: the figure's own, else the exercise's tempo. */
    fun cycleSeconds(secondsPerRep: Int): Double = when {
        def.cycle > 0 -> def.cycle
        secondsPerRep > 0 -> secondsPerRep.toDouble()
        else -> FALLBACK_CYCLE
    }

    /** The pose at [phase] of the loop, 0 up to 1: eased between key poses, the last back to the first. */
    fun poseAt(phase: Float): Pose {
        var i = 0
        for (k in keys.indices) if (keys[k].first <= phase) i = k
        val (startAt, start) = keys[i]
        val (endAt, end) = if (i + 1 < keys.size) keys[i + 1] else 1f to keys[0].second
        val t = ((phase - startAt) / (endAt - startAt)).coerceIn(0f, 1f)
        return lerp(start, end, ease(t))
    }

    /** Where every line goes at [phase]. */
    fun skeletonAt(phase: Float): Skeleton = skeleton(poseAt(phase))

    fun skeleton(pose: Pose): Skeleton {
        val front = def.view == FigureView.Front
        val torso = dir(pose.torso)
        val shoulder = pose.hip + torso * SHOULDER
        val neck = pose.hip + torso * NECK
        val head = neck + dir(pose.torso + pose.tilt) * HEAD
        val shoulders = if (front) listOf(Point(shoulder.x - SHOULDER_HALF, shoulder.y), Point(shoulder.x + SHOULDER_HALF, shoulder.y)) else listOf(shoulder, shoulder)
        val hips = if (front) listOf(Point(pose.hip.x - HIP_HALF, pose.hip.y), Point(pose.hip.x + HIP_HALF, pose.hip.y)) else listOf(pose.hip, pose.hip)
        val legs = (0..1).map { i ->
            val (knee, ankle) = ik(hips[i], pose.feet[i], THIGH, SHIN, def.bend.legs[i].toFloat())
            val toe = pose.toes?.get(i) ?: if (front) (if (i == 0) -SIDEWAYS else SIDEWAYS) else SIDEWAYS
            listOf(hips[i], knee, ankle, ankle + dir(toe) * (if (front) FOOT_FRONT else FOOT))
        }
        val arms = (0..1).map { i ->
            val (elbow, hand) = ik(shoulders[i], pose.hands[i], UPPER_ARM * pose.armScale, FOREARM * pose.armScale, def.bend.arms[i].toFloat())
            listOf(shoulders[i], elbow, hand)
        }
        return Skeleton(pose.hip, neck, head, shoulders, hips, legs, arms)
    }

    companion object {
        // The body, in drawing units (D48).
        const val SHOULDER = 28f
        const val NECK = 31f
        const val HEAD = 8.5f
        const val HEAD_RADIUS = 6.5f
        const val UPPER_ARM = 15f
        const val FOREARM = 14f
        const val THIGH = 22f
        const val SHIN = 21f
        const val FOOT = 7f
        const val FOOT_FRONT = 4f
        const val SHOULDER_HALF = 7f
        const val HIP_HALF = 4f
        private const val SIDEWAYS = 90f

        /** The bed's top is at y 96, the mat's at 109. */
        const val BED_TO_MAT = 13f

        /** A loop for a figure without a tempo: only for a plan older than the figure. */
        private const val FALLBACK_CYCLE = 3.0

        /** A key pose with its base filled in; a figure that misses a part fails here. */
        fun merge(base: KeyPose, frame: KeyPose): Pose {
            val hip = requireNotNull(frame.hip ?: base.hip) { "A pose needs a hip" }
            val torso = requireNotNull(frame.torso ?: base.torso) { "A pose needs a torso angle" }
            val hands = requireNotNull(frame.hands ?: base.hands) { "A pose needs hands" }
            val feet = requireNotNull(frame.feet ?: base.feet) { "A pose needs feet" }
            val toes = frame.toes ?: base.toes
            require(hands.size == 2 && feet.size == 2 && (toes == null || toes.size == 2)) { "A pose has two hands, two feet and two toes" }
            return Pose(
                hip = Point.of(hip),
                torso = torso,
                tilt = frame.tilt ?: base.tilt ?: 0f,
                hands = hands.map(Point::of),
                feet = feet.map(Point::of),
                toes = toes,
                armScale = frame.armScale ?: base.armScale ?: 1f,
            )
        }
    }
}

/** The figures of every exercise, read once from assets/figures.json. */
class Figures(private val byId: Map<String, Figure>) {
    val ids: Set<String> get() = byId.keys

    operator fun get(id: String): Figure? = byId[id]

    companion object {
        /** Strict: a key or a value this code doesn't know is an error in the file, caught by FigureTest. */
        private val json = Json { ignoreUnknownKeys = false }

        fun parse(text: String): Figures {
            val file = json.decodeFromString(FigureFile.serializer(), text)
            return Figures(file.figures.mapValues { (_, def) -> Figure(def) })
        }
    }
}

/** The direction of an angle in degrees from straight down, positive towards +x. */
internal fun dir(degrees: Float): Point {
    val radians = degrees * PI / 180
    return Point(sin(radians).toFloat(), cos(radians).toFloat())
}

/**
 * The middle joint of a limb from [root] towards [target], and where its end lands: on the target,
 * or pointing at it when out of reach. [sign] picks which way the joint bends.
 */
internal fun ik(root: Point, target: Point, a: Float, b: Float, sign: Float): Pair<Point, Point> {
    var dx = target.x - root.x
    var dy = target.y - root.y
    var d = hypot(dx, dy).takeIf { it > 0f } ?: 0.001f
    val longest = a + b - 0.01f
    val shortest = abs(a - b) + 0.01f
    val k = when {
        d > longest -> longest / d
        d < shortest -> shortest / d
        else -> 1f
    }
    dx *= k
    dy *= k
    d *= k
    val along = (a * a - b * b + d * d) / (2 * d)
    val side = sqrt(max(0f, a * a - along * along))
    val ux = dx / d
    val uy = dy / d
    val joint = Point(root.x + ux * along - uy * side * sign, root.y + uy * along + ux * side * sign)
    return joint to Point(root.x + dx, root.y + dy)
}

/** Slow out of one pose and slow into the next. */
internal fun ease(t: Float): Float = ((1 - cos(PI * t)) / 2).toFloat()

private fun lerp(a: Float, b: Float, e: Float) = a + (b - a) * e

private fun lerp(a: Point, b: Point, e: Float) = Point(lerp(a.x, b.x, e), lerp(a.y, b.y, e))

private fun lerp(a: List<Point>, b: List<Point>, e: Float) = a.zip(b) { p, q -> lerp(p, q, e) }

/** Toes that only one of the two poses sets stay as the first has them, as in the preview page. */
private fun lerp(a: Pose, b: Pose, e: Float) = Pose(
    hip = lerp(a.hip, b.hip, e),
    torso = lerp(a.torso, b.torso, e),
    tilt = lerp(a.tilt, b.tilt, e),
    hands = lerp(a.hands, b.hands, e),
    feet = lerp(a.feet, b.feet, e),
    toes = if (a.toes != null && b.toes != null) a.toes.zip(b.toes) { p, q -> lerp(p, q, e) } else a.toes,
    armScale = lerp(a.armScale, b.armScale, e),
)
