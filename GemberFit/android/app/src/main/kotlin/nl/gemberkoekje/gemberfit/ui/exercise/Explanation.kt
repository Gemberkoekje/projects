package nl.gemberkoekje.gemberfit.ui.exercise

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import nl.gemberkoekje.gemberfit.api.PlanExerciseDto
import nl.gemberkoekje.gemberfit.ui.figure.FigureInk
import nl.gemberkoekje.gemberfit.ui.figure.MovingFigure
import nl.gemberkoekje.gemberfit.ui.figure.rememberFigure
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GfText

// How an exercise is done (D47, D49), as mock/oefeningen.html: the figure, the starting position,
// the steps and "Let op". The same texts show in the player's sheet, on the rest's "Hierna" card and
// as a screen from Vandaag.

/** An exercise with the colour of its figure: teal for the cool-down. */
data class Explained(val exercise: PlanExerciseDto, val ink: FigureInk)

/** The exercise's moving figure, or nothing when the app has no figure for it. */
@Composable
fun ExerciseFigure(exercise: PlanExerciseDto, ink: FigureInk, modifier: Modifier = Modifier) {
    val figure = rememberFigure(exercise) ?: return
    MovingFigure(figure, figure.cycleSeconds(exercise.secondsPerRep), ink, modifier)
}

/** Whether the app can draw [exercise]: else the player shows its `how` text. */
@Composable
fun hasFigure(exercise: PlanExerciseDto): Boolean = rememberFigure(exercise) != null

/**
 * The mock's `.figbox`: the figure with "Uitleg" in its corner. A tap on either opens the
 * explanation.
 */
@Composable
fun FigureWithUitleg(exercise: PlanExerciseDto, ink: FigureInk, height: Dp, onOpen: () -> Unit) {
    Box(
        modifier = Modifier.fillMaxWidth().height(height).clickable(role = Role.Button, onClickLabel = "uitleg openen", onClick = onOpen),
        contentAlignment = Alignment.TopEnd,
    ) {
        ExerciseFigure(exercise, ink, Modifier.fillMaxSize())
        UitlegChip()
    }
}

/** The mock's `.uitleg`. */
@Composable
private fun UitlegChip() {
    val shape = RoundedCornerShape(10.dp)
    Row(
        modifier = Modifier.clip(shape).background(Gf.Card).border(1.dp, Gf.TagBorder, shape).padding(horizontal = 9.dp, vertical = 4.dp),
        horizontalArrangement = Arrangement.spacedBy(5.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(ExplainIcons.info, contentDescription = null, tint = Gf.Ginger, modifier = Modifier.size(14.dp))
        Text("Uitleg", style = GfText.Uitleg)
    }
}

/**
 * Uitgangshouding, Zo doe je het and Let op. A plan stored before slice 3d1 has none of these: then
 * the short `how` stands under "Zo doe je het".
 */
@Composable
fun ColumnScope.ExplanationTexts(exercise: PlanExerciseDto) {
    if (exercise.setup.isNotEmpty()) {
        Sub("Uitgangshouding")
        Text(exercise.setup, style = GfText.Paragraph)
    }
    if (exercise.steps.isNotEmpty()) {
        Sub("Zo doe je het")
        Steps(exercise.steps)
    } else if (exercise.how.isNotEmpty()) {
        Sub("Zo doe je het")
        Text(exercise.how, style = GfText.Paragraph)
    }
    if (exercise.watch.isNotEmpty()) Watch(exercise.watch)
}

/** The mock's `.sub`. */
@Composable
private fun Sub(text: String) {
    Text(text.uppercase(), style = GfText.Label, modifier = Modifier.padding(top = 4.dp).semantics { heading() })
}

/** The mock's `.steps`: numbered, the numbers in ginger. */
@Composable
fun Steps(steps: List<String>) {
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        steps.forEachIndexed { i, step ->
            Row {
                Text("${i + 1}.", style = GfText.Paragraph.copy(color = Gf.Ginger, fontWeight = FontWeight.SemiBold), modifier = Modifier.width(22.dp))
                Text(step, style = GfText.Paragraph, modifier = Modifier.weight(1f))
            }
        }
    }
}

/** The mock's `.watch`. */
@Composable
private fun Watch(lines: List<String>) {
    val shape = RoundedCornerShape(14.dp)
    Column(
        modifier = Modifier.fillMaxWidth().clip(shape).background(Gf.WatchBox).border(1.dp, Gf.TagBorder, shape).padding(horizontal = 14.dp, vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        Text("Let op", style = GfText.Watch.copy(color = Gf.Ginger, fontWeight = FontWeight.SemiBold))
        for (line in lines) Text(line, style = GfText.Watch)
    }
}

/**
 * The explanation over the player (the mock's state 4): it covers the player, the clock runs on
 * under it. Back or "Sluiten" closes it.
 */
@Composable
fun ExplanationSheet(shown: Explained, onClose: () -> Unit) {
    val exercise = shown.exercise
    BoxWithConstraints(
        modifier = Modifier
            .fillMaxSize()
            .background(Gf.Dim)
            .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null) { },
        contentAlignment = Alignment.BottomCenter,
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .heightIn(max = maxHeight * SHEET_HEIGHT)
                .clip(RoundedCornerShape(topStart = 24.dp, topEnd = 24.dp))
                .background(Gf.Card)
                .verticalScroll(rememberScrollState())
                .padding(start = 20.dp, top = 18.dp, end = 20.dp, bottom = 24.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp),
        ) {
            Box(Modifier.align(Alignment.CenterHorizontally).size(width = 40.dp, height = 4.dp).clip(RoundedCornerShape(2.dp)).background(Gf.Border))
            if (exercise.where.isNotEmpty()) {
                Text(exercise.where.uppercase(), style = GfText.Where, textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth())
            }
            Text(
                exercise.name,
                style = GfText.Subheading,
                textAlign = TextAlign.Center,
                modifier = Modifier.fillMaxWidth().semantics { heading() },
            )
            ExerciseFigure(exercise, shown.ink, Modifier.fillMaxWidth().height(190.dp))
            ExplanationTexts(exercise)
            CloseButton(onClose)
        }
    }
}

private const val SHEET_HEIGHT = 0.92f

/** The mock's `.outline` in a `.pair`, alone. */
@Composable
private fun CloseButton(onClick: () -> Unit) {
    val shape = RoundedCornerShape(12.dp)
    Box(
        modifier = Modifier
            .padding(top = 4.dp)
            .fillMaxWidth()
            .height(46.dp)
            .clip(shape)
            .border(1.dp, Gf.Border, shape)
            .clickable(role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text("Sluiten", style = GfText.OutlineButton)
    }
}

/**
 * The explanation as a screen of its own, with back (the mock's state 7). [details] goes under the
 * name: Oefeningen puts the rung there.
 */
@Composable
fun ExplanationScreen(shown: Explained, back: String, onBack: () -> Unit, details: @Composable () -> Unit = {}) {
    val exercise = shown.exercise
    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(start = 20.dp, top = 20.dp, end = 20.dp, bottom = 16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        Row(
            modifier = Modifier.clickable(role = Role.Button, onClickLabel = "terug", onClick = onBack).padding(vertical = 6.dp),
            horizontalArrangement = Arrangement.spacedBy(6.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Icon(ExplainIcons.back, contentDescription = null, tint = Gf.Muted, modifier = Modifier.size(18.dp))
            Text(back, style = GfText.Back)
        }
        if (exercise.where.isNotEmpty()) Text(exercise.where.uppercase(), style = GfText.Where)
        Text(exercise.name, style = GfText.Heading, modifier = Modifier.semantics { heading() })
        details()
        if (hasFigure(exercise)) {
            Box(Modifier.fillMaxWidth().clip(RoundedCornerShape(20.dp)).background(Gf.Card).padding(12.dp)) {
                ExerciseFigure(exercise, shown.ink, Modifier.fillMaxWidth().height(200.dp))
            }
        }
        ExplanationTexts(exercise)
    }
}

/** The mock's 24×24 stroke icons; Icon tints them. */
private object ExplainIcons {
    val info = icon("Uitleg", "M21 12a9 9 0 1 1-18 0a9 9 0 1 1 18 0", "M12 11v6M12 7.5v.5")
    val back = icon("Terug", "M15 5l-7 7 7 7")

    private fun icon(name: String, vararg paths: String): ImageVector {
        val builder = ImageVector.Builder(name = name, defaultWidth = 24.dp, defaultHeight = 24.dp, viewportWidth = 24f, viewportHeight = 24f)
        for (path in paths) {
            builder.addPath(PathParser().parsePathString(path).toNodes(), stroke = SolidColor(Color.Black), strokeLineWidth = 2.2f, strokeLineCap = StrokeCap.Round)
        }
        return builder.build()
    }
}
