package nl.gemberkoekje.gemberfit.ui.exercises

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.LifecycleStartEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import nl.gemberkoekje.gemberfit.api.ExercisePattern
import nl.gemberkoekje.gemberfit.api.LibraryExerciseDto
import nl.gemberkoekje.gemberfit.plan.PlanFetch
import nl.gemberkoekje.gemberfit.ui.Note
import nl.gemberkoekje.gemberfit.ui.exercise.Explained
import nl.gemberkoekje.gemberfit.ui.exercise.ExplanationScreen
import nl.gemberkoekje.gemberfit.ui.figure.FigureInk
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GfText

// Oefeningen as in mock/oefeningen.html states 6 and 7 (D50): the library by ladder, read-only, from
// the copy on the phone. A tap opens the explanation with its rung.

@Composable
fun ExercisesScreen(vm: ExercisesViewModel = viewModel()) {
    val ui by vm.ui.collectAsStateWithLifecycle()
    LifecycleStartEffect(Unit) {
        vm.refresh()
        onStopOrDispose { }
    }

    // Kept out here, so back from an explanation returns to the same place in the list.
    val scroll = rememberScrollState()
    var opened by remember { mutableStateOf<LibraryExerciseDto?>(null) }
    val shown = opened
    if (shown != null) {
        BackHandler { opened = null }
        val ink = if (shown.pattern == ExercisePattern.CoolDown) FigureInk.Teal else FigureInk.Ginger
        ExplanationScreen(Explained(ExercisesTexts.explained(shown), ink), back = "Oefeningen", onBack = { opened = null }) {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                Note(ExercisesTexts.rung(shown, ui.ladders))
                ExerciseChip(shown, ui)
            }
        }
        return
    }

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(scroll).padding(start = 20.dp, top = 20.dp, end = 20.dp, bottom = 16.dp),
        verticalArrangement = Arrangement.spacedBy(6.dp),
    ) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
            Text("Oefeningen", style = GfText.Heading, modifier = Modifier.semantics { heading() })
            Text("GemberFit", style = GfText.Brand)
        }
        val ladders = ui.ladders
        if (ladders.isEmpty()) {
            NoLibraryCard(ui.fetch, vm::refresh)
            return@Column
        }
        Box(Modifier.padding(bottom = 4.dp)) { Note("Per ladder kiest je training de trede die bij je past.") }
        for (ladder in ladders) {
            Text(ladder.title, style = GfText.Group, modifier = Modifier.padding(top = 4.dp).semantics { heading() })
            Column {
                for (exercise in ladder.rungs) LibraryRow(exercise, ui) { opened = exercise }
            }
        }
    }
}

/** The mock's `.lib`: the rung's number, name and place, a chip, and ›. Grey without its equipment. */
@Composable
private fun LibraryRow(exercise: LibraryExerciseDto, ui: ExercisesUi, onClick: () -> Unit) {
    val dim = if (exercise.available) 1f else OFF_ALPHA
    Column(Modifier.fillMaxWidth().clickable(role = Role.Button, onClickLabel = "uitleg openen", onClick = onClick)) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(vertical = 9.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Box(Modifier.size(24.dp).alpha(dim).clip(CircleShape).border(1.dp, Gf.Border, CircleShape), contentAlignment = Alignment.Center) {
                Text(exercise.level.toString(), style = GfText.Chip, color = Gf.Muted)
            }
            Column(Modifier.weight(1f).alpha(dim)) {
                Text(exercise.name, style = GfText.LibraryName)
                if (exercise.where.isNotEmpty()) Text(exercise.where, style = GfText.LibraryWhere)
            }
            ExerciseChip(exercise, ui)
            Text("›", style = GfText.Line, color = Gf.Chevron)
        }
        Box(Modifier.fillMaxWidth().height(1.dp).background(Gf.NavBorder))
    }
}

/** "In je training" in teal, or what is needed in grey; nothing for the other rungs. */
@Composable
private fun ExerciseChip(exercise: LibraryExerciseDto, ui: ExercisesUi) {
    when {
        !exercise.available -> Chip(ExercisesTexts.need(exercise.equipment, ui.gear), inTraining = false)
        exercise.current -> Chip("In je training", inTraining = true)
    }
}

/** The mock's `.chip`. */
@Composable
private fun Chip(text: String, inTraining: Boolean) {
    val shape = RoundedCornerShape(8.dp)
    Text(
        text,
        style = GfText.Chip,
        color = if (inTraining) Gf.Ok else Gf.Muted,
        maxLines = 1,
        modifier = Modifier.border(1.dp, if (inTraining) Gf.ChipIn else Gf.Border, shape).padding(horizontal = 8.dp, vertical = 2.dp),
    )
}

/** Before the first list: why there is none, as Vandaag's "Nog geen voorstel". */
@Composable
private fun NoLibraryCard(fetch: PlanFetch, retry: () -> Unit) {
    val shape = RoundedCornerShape(20.dp)
    Column(
        modifier = Modifier.padding(top = 8.dp).fillMaxWidth().clip(shape).background(Gf.Card).padding(20.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Text("Nog geen oefeningen", style = GfText.Subheading)
        Text(ExercisesTexts.noLibrary(fetch), style = GfText.Paragraph)
        if (fetch != PlanFetch.NotConnected) {
            val enabled = fetch != PlanFetch.Fetching
            val button = RoundedCornerShape(12.dp)
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(46.dp)
                    .clip(button)
                    .border(1.dp, Gf.Border, button)
                    .clickable(enabled = enabled, role = Role.Button, onClick = retry),
                contentAlignment = Alignment.Center,
            ) {
                Text("Opnieuw proberen", style = GfText.OutlineButton, color = if (enabled) Gf.Text else Gf.Muted)
            }
        }
    }
}

private const val OFF_ALPHA = 0.45f
