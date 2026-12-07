package nl.gemberkoekje.gemberfit.ui.figure

import androidx.compose.foundation.Canvas
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.runtime.withFrameNanos
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.DrawScope
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.clipRect
import androidx.compose.ui.graphics.drawscope.withTransform
import androidx.compose.ui.platform.LocalContext
import nl.gemberkoekje.gemberfit.GemberFitApp
import nl.gemberkoekje.gemberfit.api.PlanExerciseDto
import kotlin.math.abs
import kotlin.math.max
import kotlin.math.min

/** The figures, read once by [nl.gemberkoekje.gemberfit.AppGraph]. */
@Composable
fun rememberFigures(): Figures {
    val context = LocalContext.current
    return remember(context) { (context.applicationContext as GemberFitApp).graph.figures }
}

/**
 * The figure of [exercise], or null when the app has none for it (an exercise newer than the app).
 * An exercise on the mat instead of the bed gets the mat: the figure follows the words above it.
 */
@Composable
fun rememberFigure(exercise: PlanExerciseDto): Figure? {
    val figures = rememberFigures()
    return remember(figures, exercise.id, exercise.where) {
        val figure = figures[exercise.id]
        if (figure != null && exercise.where == ON_THE_MAT) figure.onMat() else figure
    }
}

/** Ginger for an exercise, teal for the cool-down (D48), as the player's numbers. */
enum class FigureInk(val near: Color, val far: Color) {
    None(Color.Transparent, Color.Transparent),
    Ginger(Color(0xFFF08A3C), Color(0xFF8C5226)),
    Teal(Color(0xFF4FC3B0), Color(0xFF2B6E64)),
}

/** The exercise's movement on a loop of [cycleSeconds], fitted into the modifier's size. */
@Composable
fun MovingFigure(figure: Figure, cycleSeconds: Double, ink: FigureInk, modifier: Modifier = Modifier) {
    var phase by remember(figure) { mutableFloatStateOf(0f) }
    LaunchedEffect(figure, cycleSeconds) {
        val start = withFrameNanos { it }
        while (true) {
            withFrameNanos { now -> phase = ((now - start) / NANOS / cycleSeconds % 1.0).toFloat() }
        }
    }
    // Only the drawing reads the phase, so a new frame redraws without recomposing.
    Canvas(modifier) { drawFigure(figure, phase, ink) }
}

private const val NANOS = 1e9

private object FigureColours {
    val Prop = Color(0xFF3A4046)
    val Floor = Color(0xFF343A40)
    val Ring = Color(0xFFA3A8AE)
    val RingFill = Color(0x24A3A8AE)
    val Head = Color(0xFF1C1F22)
    val Mat = Color(0xFF2E3A40)
}

private const val LINE = 5f
private const val HEAD_LINE = 4f
private const val RING_LINE = 3f
private const val BAND_LINE = 2f
private const val FLOOR_LINE = 2f
private const val FLOOR_Y = 112f

/** As mock/figuren.html's draw(): props, band, far limbs, body, head, ring, near limbs. */
private fun DrawScope.drawFigure(figure: Figure, phase: Float, ink: FigureInk) {
    val box = figure.box
    if (box.size != 4 || box[2] <= 0f || box[3] <= 0f) return
    val skeleton = figure.skeletonAt(phase)
    val front = figure.view == FigureView.Front
    // Fit the box into the canvas, centred, as an SVG viewBox with "meet".
    val scale = min(size.width / box[2], size.height / box[3])
    val dx = (size.width - box[2] * scale) / 2 - box[0] * scale
    val dy = (size.height - box[3] * scale) / 2 - box[1] * scale
    clipRect {
        withTransform({
            translate(dx, dy)
            scale(scale, scale, pivot = Offset.Zero)
        }) {
            drawProps(figure.prop)
            val band = figure.band
            val anchor = figure.bandAt
            if (band != null && anchor != null) {
                for (hand in band.hands) polyline(listOf(anchor, skeleton.arms[hand][2]), FigureColours.Ring, BAND_LINE)
            }
            if (!front) {
                polyline(skeleton.legs[1], ink.far)
                polyline(skeleton.arms[1], ink.far)
            }
            polyline(listOf(skeleton.hip, skeleton.neck), ink.near)
            if (front) {
                polyline(skeleton.shoulders, ink.near)
                polyline(skeleton.hips, ink.near)
            }
            val head = Offset(skeleton.head.x, skeleton.head.y)
            drawCircle(FigureColours.Head, Figure.HEAD_RADIUS, head)
            drawCircle(ink.near, Figure.HEAD_RADIUS, head, style = Stroke(HEAD_LINE))
            if (figure.prop == FigureProp.Ring) drawRing(skeleton.arms[0][2], skeleton.arms[1][2])
            if (front) {
                polyline(skeleton.legs[1], ink.near)
                polyline(skeleton.arms[1], ink.near)
            }
            polyline(skeleton.legs[0], ink.near)
            polyline(skeleton.arms[0], ink.near)
        }
    }
}

/** The furniture, behind the figure. Keep in step with mock/figuren.html's props(). */
private fun DrawScope.drawProps(prop: FigureProp) {
    drawLine(FigureColours.Floor, Offset(6f, FLOOR_Y), Offset(154f, FLOOR_Y), strokeWidth = FLOOR_LINE)
    when (prop) {
        FigureProp.Wall -> rect(128f, 14f, 8f, 98f)
        FigureProp.Door -> {
            rect(126f, 18f, 12f, 3f)
            rect(128f, 21f, 7f, 91f)
        }
        FigureProp.Chair -> {
            rect(52f, 88f, 27f, 4f)
            rect(52f, 56f, 4f, 56f)
            rect(74f, 92f, 4f, 20f)
        }
        FigureProp.Bed -> {
            rect(14f, 96f, 132f, 8f)
            rect(18f, 104f, 4f, 8f)
            rect(138f, 104f, 4f, 8f)
        }
        FigureProp.Counter -> rect(118f, 64f, 36f, 48f)
        FigureProp.CounterBeside -> rect(56f, 64f, 60f, 48f)
        FigureProp.Table -> {
            rect(112f, 72f, 42f, 4f)
            rect(115f, 76f, 3f, 36f)
            rect(148f, 76f, 3f, 36f)
        }
        FigureProp.Mat -> rect(14f, 109f, 132f, 3f, FigureColours.Mat)
        FigureProp.Ring, FigureProp.None -> Unit
    }
}

private fun DrawScope.rect(x: Float, y: Float, width: Float, height: Float, colour: Color = FigureColours.Prop) {
    drawRoundRect(colour, Offset(x, y), Size(width, height), CornerRadius(RECT_CORNER))
}

private const val RECT_CORNER = 1.5f

private fun DrawScope.polyline(points: List<Point>, colour: Color, width: Float = LINE) {
    val path = Path()
    path.moveTo(points[0].x, points[0].y)
    for (i in 1 until points.size) path.lineTo(points[i].x, points[i].y)
    drawPath(path, colour, style = Stroke(width, cap = StrokeCap.Round, join = StrokeJoin.Round))
}

/** The fitness ring between the hands: wider and flatter as they pull it apart. */
private fun DrawScope.drawRing(first: Point, second: Point) {
    val rx = max(RING_MIN_RX, abs(second.x - first.x) / 2 + 1)
    val ry = min(RING_MAX_RY, max(RING_MIN_RY, RING_MAX_RY - (rx - RING_MAX_RY) * RING_FLATTEN))
    val topLeft = Offset((first.x + second.x) / 2 - rx, (first.y + second.y) / 2 - ry)
    val size = Size(2 * rx, 2 * ry)
    drawOval(FigureColours.RingFill, topLeft, size)
    drawOval(FigureColours.Ring, topLeft, size, style = Stroke(RING_LINE))
}

private const val RING_MIN_RX = 6f
private const val RING_MIN_RY = 4f
private const val RING_MAX_RY = 8f
private const val RING_FLATTEN = 0.4f
