package nl.gemberkoekje.gemberfit.ui.player

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import nl.gemberkoekje.gemberfit.api.PlanStepKind
import nl.gemberkoekje.gemberfit.api.StopReason
import nl.gemberkoekje.gemberfit.player.Bar
import nl.gemberkoekje.gemberfit.player.Phase
import nl.gemberkoekje.gemberfit.player.PlayerView
import nl.gemberkoekje.gemberfit.player.StopTexts
import nl.gemberkoekje.gemberfit.player.SummaryRow
import nl.gemberkoekje.gemberfit.ui.PrimaryButton
import nl.gemberkoekje.gemberfit.ui.exercise.Explained
import nl.gemberkoekje.gemberfit.ui.exercise.ExplanationSheet
import nl.gemberkoekje.gemberfit.ui.exercise.FigureWithUitleg
import nl.gemberkoekje.gemberfit.ui.exercise.Steps
import nl.gemberkoekje.gemberfit.ui.exercise.hasFigure
import nl.gemberkoekje.gemberfit.ui.figure.FigureInk
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GfText

// The indoor player as in mock/training.html (states 7-12) and the stop screen as in the design's
// TooMuch.dc.html (with D15). Full screen, without the tabs, while a session runs.

@Composable
fun PlayerScreen(vm: PlayerViewModel) {
    val view by vm.view.collectAsStateWithLifecycle()
    val mute by vm.mute.collectAsStateWithLifecycle()
    val sent by vm.sent.collectAsStateWithLifecycle()
    val ui = view ?: return

    // The explanation over the player (D49): the clock runs on under it; pausing closes it.
    var explained by remember { mutableStateOf<Explained?>(null) }
    LaunchedEffect(ui.phase) {
        if (ui.phase != Phase.Playing) explained = null
    }

    KeepScreenOn()
    // Leaving the app pauses the clock (D42: the screen stays on, no service until slice 4).
    LifecycleEventEffect(Lifecycle.Event.ON_STOP) { vm.pause() }
    BackHandler {
        when (ui.phase) {
            Phase.Playing -> vm.pause()
            Phase.Paused -> vm.resume()
            Phase.Stopping -> vm.cancelStop()
            Phase.Finished -> vm.close()
            Phase.None -> Unit
        }
    }
    // Composed after the one above, so back closes the explanation first.
    BackHandler(enabled = explained != null) { explained = null }

    Box(Modifier.fillMaxSize().background(Gf.Screen).windowInsetsPadding(WindowInsets.safeDrawing)) {
        when (ui.phase) {
            Phase.Stopping -> StopScreen(ui, vm)
            Phase.Finished -> SummaryScreen(ui, sent, vm::close)
            else -> {
                Player(ui, mute, vm) { explained = it }
                val shown = explained
                if (shown != null && ui.phase == Phase.Playing) ExplanationSheet(shown) { explained = null }
                if (ui.phase == Phase.Paused) PausedSheet(vm)
            }
        }
    }
}

@Composable
private fun KeepScreenOn() {
    val view = LocalView.current
    DisposableEffect(view) {
        view.keepScreenOn = true
        onDispose { view.keepScreenOn = false }
    }
}

@Composable
private fun Player(ui: PlayerView, mute: Boolean, vm: PlayerViewModel, explain: (Explained) -> Unit) {
    val paused = ui.phase == Phase.Paused
    // A rest shows what comes next (D49); the "Hierna" card then says what the line below would.
    val upcoming = ui.kind == PlanStepKind.Rest && ui.upcoming.id.isNotEmpty()
    Column(Modifier.fillMaxSize().alpha(if (paused) PAUSED_ALPHA else 1f).padding(20.dp), verticalArrangement = Arrangement.spacedBy(16.dp)) {
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(16.dp)) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
                IconButton(Icons.pause, "Pauze", Gf.Text, vm::pause)
                Text(ui.header, style = GfText.Date)
                IconButton(if (mute) Icons.muted else Icons.voice, if (mute) "Stem uit" else "Stem aan", if (mute) Gf.Muted else Gf.Ok, vm::toggleMute)
            }
            Bars(ui.bars)
            if (ui.kind == PlanStepKind.Rest) RestBar(ui) else Stage(ui, vm, explain)
            if (upcoming) UpcomingCard(ui, explain)
            Buttons(ui, vm)
            if (!upcoming) Text(ui.next, style = GfText.Unit, textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth())
        }
        if (ui.showStop) StopButton(vm::stop)
    }
}

@Composable
private fun IconButton(icon: ImageVector, label: String, tint: Color, onClick: () -> Unit) {
    Box(Modifier.size(44.dp).clip(CircleShape).clickable(role = Role.Button, onClick = onClick), contentAlignment = Alignment.Center) {
        Icon(icon, contentDescription = label, tint = tint, modifier = Modifier.size(22.dp))
    }
}

/** The mock's `.bars`: one per exercise, teal when done, ginger now. */
@Composable
private fun Bars(bars: List<Bar>) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        for (bar in bars) {
            val color = when (bar) {
                Bar.Did -> Gf.Ok
                Bar.Now -> Gf.Ginger
                Bar.Open, Bar.None -> Gf.Track
            }
            Box(Modifier.weight(1f).height(6.dp).clip(RoundedCornerShape(3.dp)).background(color))
        }
    }
}

/**
 * The mock's `.stage`: the moving figure with "Uitleg" (mock/oefeningen.html), where, what, and the
 * big number. Without a figure for the exercise, the `how` text stands in its place.
 */
@Composable
private fun Stage(ui: PlayerView, vm: PlayerViewModel, explain: (Explained) -> Unit) {
    val exercise = ui.exercise
    val figure = hasFigure(exercise)
    Column(
        modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(24.dp)).background(Gf.Card).padding(start = 20.dp, top = 16.dp, end = 20.dp, bottom = 20.dp),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        if (figure) {
            val ink = if (ui.kind == PlanStepKind.CoolDown) FigureInk.Teal else FigureInk.Ginger
            FigureWithUitleg(exercise, ink, 230.dp) { explain(Explained(exercise, ink)) }
        }
        if (exercise.where.isNotEmpty()) Text(exercise.where.uppercase(), style = GfText.Where)
        Text(exercise.name, style = GfText.StageExercise, textAlign = TextAlign.Center, modifier = Modifier.semantics { heading() })
        if (!figure && exercise.how.isNotEmpty()) Text(exercise.how, style = GfText.Instruction, textAlign = TextAlign.Center)
        val bigColor = if (ui.calm) Gf.Ok else Gf.Ginger
        if (ui.adjustable) {
            Row(Modifier.padding(top = 6.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(22.dp)) {
                RoundButton("−", "Eén minder", vm::minus)
                Text(ui.big, style = GfText.Big, color = bigColor, textAlign = TextAlign.Center, modifier = Modifier.widthIn(min = 96.dp))
                RoundButton("+", "Eén meer", vm::plus)
            }
        } else {
            Text(ui.big, style = GfText.Big, color = bigColor, modifier = Modifier.padding(top = 6.dp))
        }
        Text(ui.unit, style = GfText.Unit, textAlign = TextAlign.Center)
        if (ui.was.isNotEmpty()) Text(ui.was, style = GfText.Was)
    }
}

@Composable
private fun RoundButton(text: String, label: String, onClick: () -> Unit) {
    Box(
        modifier = Modifier.size(52.dp).clip(CircleShape).border(1.dp, Gf.Border, CircleShape).clickable(role = Role.Button, onClickLabel = label, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text(text, style = GfText.Round)
    }
}

/** The mock's `.restbar`: a rest is a narrow bar with its clock. */
@Composable
private fun RestBar(ui: PlayerView) {
    Row(
        modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(20.dp)).background(Gf.CalmBox).padding(horizontal = 20.dp, vertical = 14.dp),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(ui.exercise.where.uppercase(), style = GfText.Where, modifier = Modifier.padding(bottom = 4.dp))
            Text(ui.exercise.name, style = GfText.RestTitle, modifier = Modifier.semantics { heading() })
        }
        Text(ui.big, style = GfText.RestClock)
    }
}

/** What comes after the rest: its figure, starting position and steps. "Let op" is under "Uitleg". */
@Composable
private fun UpcomingCard(ui: PlayerView, explain: (Explained) -> Unit) {
    val exercise = ui.upcoming
    val ink = if (ui.upcomingCalm) FigureInk.Teal else FigureInk.Ginger
    Column(
        modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(20.dp)).background(Gf.Card).padding(horizontal = 20.dp, vertical = 16.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        Text(ui.upcomingLabel.uppercase(), style = GfText.Label)
        Text(exercise.name, style = GfText.Subheading)
        if (hasFigure(exercise)) FigureWithUitleg(exercise, ink, 140.dp) { explain(Explained(exercise, ink)) }
        if (exercise.setup.isNotEmpty()) Text(exercise.setup, style = GfText.Paragraph)
        if (exercise.steps.isNotEmpty()) {
            Steps(exercise.steps)
        } else if (exercise.how.isNotEmpty()) {
            Text(exercise.how, style = GfText.Paragraph)
        }
    }
}

/** The mock's `.buttons`: "Makkelijker" and the go button on a set, "Overslaan" otherwise. */
@Composable
private fun Buttons(ui: PlayerView, vm: PlayerViewModel) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        if (ui.kind == PlanStepKind.Set) {
            if (ui.canEasier) PlayerButton(if (ui.easier) "Normale versie" else "Makkelijker", go = false, onClick = vm::toggleEasier)
            if (ui.needsStart) PlayerButton("Start", go = true, onClick = vm::startTimed) else PlayerButton("Klaar, volgende", go = true, onClick = vm::next)
        } else {
            PlayerButton("Overslaan", go = false, onClick = vm::next)
        }
    }
}

@Composable
private fun RowScope.PlayerButton(text: String, go: Boolean, height: Dp = 48.dp, onClick: () -> Unit) {
    val shape = RoundedCornerShape(14.dp)
    Box(
        modifier = Modifier
            .weight(1f)
            .height(height)
            .clip(shape)
            .background(if (go) Gf.Ginger else Color.Transparent)
            .border(1.dp, if (go) Gf.Ginger else Gf.Border, shape)
            .clickable(role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text(
            text,
            style = if (go) GfText.PlayerButton.copy(fontWeight = FontWeight.SemiBold) else GfText.PlayerButton,
            color = if (go) Gf.Screen else Gf.Text,
        )
    }
}

/** The mock's `.stop`: always in reach, apart from the cool-down after a stop. */
@Composable
private fun StopButton(onClick: () -> Unit) {
    Row(
        modifier = Modifier.fillMaxWidth().height(64.dp).clip(RoundedCornerShape(18.dp)).background(Gf.Stop).clickable(role = Role.Button, onClick = onClick),
        horizontalArrangement = Arrangement.spacedBy(10.dp, Alignment.CenterHorizontally),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Icon(Icons.stop, contentDescription = null, tint = Gf.White, modifier = Modifier.size(24.dp))
        Text("Te veel, ik kan niet meer", style = GfText.StopButton)
    }
}

/** The mock's `.dim` and `.sheet`. "Beëindigen" asks no reason; the red button is for "te veel". */
@Composable
private fun PausedSheet(vm: PlayerViewModel) {
    Box(
        modifier = Modifier
            .fillMaxSize()
            .background(Gf.Dim)
            .clickable(interactionSource = remember { MutableInteractionSource() }, indication = null) { }
            .padding(20.dp),
        contentAlignment = Alignment.Center,
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(24.dp)).background(Gf.Card).padding(horizontal = 20.dp, vertical = 24.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            Text("Gepauzeerd", style = GfText.Subheading, modifier = Modifier.semantics { heading() })
            Text("De klok staat stil.", style = GfText.Paragraph)
            PrimaryButton("Verder", onClick = vm::resume)
            Row { OutlineBox("Training beëindigen", 46.dp, RoundedCornerShape(12.dp), GfText.OutlineButton, vm::end) }
            Text("Wat je deed telt mee voor je belasting.", style = GfText.Note)
        }
    }
}

@Composable
private fun RowScope.OutlineBox(text: String, height: Dp, shape: RoundedCornerShape, style: TextStyle, onClick: () -> Unit, enabled: Boolean = true) {
    Box(
        modifier = Modifier
            .weight(1f)
            .height(height)
            .clip(shape)
            .border(1.dp, Gf.Border, shape)
            .clickable(enabled = enabled, role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text(text, style = style, color = if (enabled) Gf.Text else Gf.Muted)
    }
}

/** TooMuch: why, with one tap; then two minutes of cool-down or the end. */
@Composable
private fun StopScreen(ui: PlayerView, vm: PlayerViewModel) {
    Column(Modifier.fillMaxSize().padding(horizontal = 20.dp, vertical = 24.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(ui.stoppedAt, style = GfText.Date)
                Text("Goed dat je stopt. Wat is er?", style = GfText.StopTitle, modifier = Modifier.semantics { heading() })
                Text("Eén tik is genoeg. Je volgende trainingen worden hoe dan ook aangepast.", style = GfText.StopIntro)
            }
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                for (reason in StopTexts.reasons) ReasonButton(reason, ui.stopReason == reason) { vm.choose(reason) }
            }
            when (ui.stopReason) {
                StopReason.Unwell -> SafetyBox()
                StopReason.None -> Unit
                else -> CalmBox(StopTexts.adjust(ui.stopReason, ui.stopExerciseName), GfText.StopBox.copy(color = Gf.CalmText), padding = 16.dp)
            }
        }
        Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
            if (ui.stopReason != StopReason.Unwell) {
                PrimaryButton("2 min rustig lopen om af te koelen", enabled = ui.canCoolDownAfterStop, onClick = vm::coolDownAfterStop)
            }
            Row {
                OutlineBox(
                    "Training beëindigen",
                    48.dp,
                    RoundedCornerShape(14.dp),
                    GfText.PlayerButton.copy(fontWeight = FontWeight.Normal),
                    vm::endAfterStop,
                    enabled = ui.stopReason != StopReason.None,
                )
            }
        }
    }
}

@Composable
private fun ReasonButton(reason: StopReason, chosen: Boolean, onClick: () -> Unit) {
    val shape = RoundedCornerShape(14.dp)
    val (background, border) = when {
        chosen && reason == StopReason.Unwell -> Gf.Safety to Gf.Stop
        chosen -> Gf.Chosen to Gf.Ginger
        else -> Gf.Card to Gf.Card
    }
    Column(
        modifier = Modifier
            .fillMaxWidth()
            .heightIn(min = 60.dp)
            .clip(shape)
            .background(background)
            .border(2.dp, border, shape)
            .clickable(role = Role.RadioButton, onClick = onClick)
            .padding(horizontal = 16.dp, vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(3.dp),
    ) {
        Text(StopTexts.label(reason), style = GfText.ReasonLabel)
        Text(StopTexts.effect(reason), style = GfText.ReasonEffect)
    }
}

@Composable
private fun SafetyBox() {
    val shape = RoundedCornerShape(16.dp)
    Column(
        modifier = Modifier.fillMaxWidth().clip(shape).background(Gf.Safety).border(1.dp, Gf.Stop, shape).padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        Text(StopTexts.SAFETY_TITLE, style = GfText.StopBox.copy(fontWeight = FontWeight.Bold, fontSize = GfText.ReasonLabel.fontSize))
        Text(StopTexts.SAFETY_TEXT, style = GfText.StopBox)
    }
}

@Composable
private fun CalmBox(text: String, style: TextStyle = GfText.CalmBox, padding: Dp = 14.dp) {
    Text(
        text,
        style = style,
        modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(16.dp)).background(Gf.CalmBox).padding(horizontal = 16.dp, vertical = padding),
    )
}

/** State 12: what was done per exercise, under the target in ginger without judgement. */
@Composable
private fun SummaryScreen(ui: PlayerView, sent: Boolean, close: () -> Unit) {
    val summary = ui.summary
    Column(Modifier.fillMaxSize().padding(20.dp), verticalArrangement = Arrangement.spacedBy(18.dp)) {
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(18.dp)) {
            Box(Modifier.size(72.dp).clip(CircleShape).background(Gf.CalmBox).align(Alignment.CenterHorizontally), contentAlignment = Alignment.Center) {
                Text("✓", style = GfText.Tick)
            }
            Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Text(summary.title, style = GfText.Heading, textAlign = TextAlign.Center, modifier = Modifier.semantics { heading() })
                Text(summary.line, style = GfText.Paragraph, textAlign = TextAlign.Center)
            }
            if (summary.rows.isNotEmpty()) SummaryCard { SummaryRows(summary.rows) }
            CalmBox(
                if (sent) {
                    "Opgeslagen en verstuurd."
                } else {
                    "Opgeslagen op je telefoon. Wordt verstuurd zodra de server bereikbaar is."
                },
            )
        }
        PrimaryButton("Naar vandaag", onClick = close)
    }
}

@Composable
private fun SummaryCard(content: @Composable ColumnScope.() -> Unit) {
    Column(
        modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(20.dp)).background(Gf.Card).padding(20.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
        content = content,
    )
}

@Composable
private fun SummaryRows(rows: List<SummaryRow>) {
    for (row in rows) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) {
            Row(Modifier.weight(1f), verticalAlignment = Alignment.CenterVertically) {
                Text(row.name, style = GfText.Line, modifier = Modifier.weight(1f, fill = false))
                if (row.easier) {
                    Spacer(Modifier.size(6.dp))
                    Text(
                        "makkelijker",
                        style = GfText.Tag,
                        modifier = Modifier.border(1.dp, Gf.TagBorder, RoundedCornerShape(8.dp)).padding(horizontal = 6.dp, vertical = 1.dp),
                    )
                }
            }
            Text(row.value, style = GfText.Line, color = if (row.reached) Gf.Ok else Gf.Ginger)
        }
    }
}

private const val PAUSED_ALPHA = 0.5f

/** The mock's 24×24 stroke icons; Icon tints them. */
private object Icons {
    val pause = icon("Pauze", 2.2f, "M9 6v12M15 6v12")
    val voice = icon("Stem", 2f, "M4 9v6h4l5 4V5L8 9z", "M16 9a4 4 0 0 1 0 6M18.5 6.5a8 8 0 0 1 0 11")
    val muted = icon("Stem uit", 2f, "M4 9v6h4l5 4V5L8 9z", "M16 9l5 6M21 9l-5 6")
    val stop = icon("Stop", 2.2f, "M8 6h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2z")

    private fun icon(name: String, width: Float, vararg paths: String): ImageVector {
        val builder = ImageVector.Builder(name = name, defaultWidth = 24.dp, defaultHeight = 24.dp, viewportWidth = 24f, viewportHeight = 24f)
        for (path in paths) {
            builder.addPath(
                PathParser().parsePathString(path).toNodes(),
                stroke = SolidColor(Color.Black),
                strokeLineWidth = width,
                strokeLineCap = StrokeCap.Round,
            )
        }
        return builder.build()
    }
}
