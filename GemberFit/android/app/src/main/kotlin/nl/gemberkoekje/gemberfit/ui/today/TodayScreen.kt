package nl.gemberkoekje.gemberfit.ui.today

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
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
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.geometry.Size
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.LifecycleStartEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import nl.gemberkoekje.gemberfit.api.PlanDto
import nl.gemberkoekje.gemberfit.api.PlannedSessionDto
import nl.gemberkoekje.gemberfit.api.ReasonTone
import nl.gemberkoekje.gemberfit.api.SessionVariant
import nl.gemberkoekje.gemberfit.plan.DayChoice
import nl.gemberkoekje.gemberfit.plan.LocalDay
import nl.gemberkoekje.gemberfit.plan.PlanFetch
import nl.gemberkoekje.gemberfit.ui.Link
import nl.gemberkoekje.gemberfit.ui.Note
import nl.gemberkoekje.gemberfit.ui.PrimaryButton
import nl.gemberkoekje.gemberfit.ui.exercise.Explained
import nl.gemberkoekje.gemberfit.ui.exercise.ExplanationScreen
import nl.gemberkoekje.gemberfit.ui.figure.FigureInk
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GfText

// Vandaag as in mock/training.html, one composable per state. "Start training" and "Toch 10 minuten
// rustig bewegen" start the player through [onStart] (slice 3c).

@Composable
fun TodayScreen(onStart: (PlanDto, SessionVariant) -> Unit, vm: TodayViewModel = viewModel()) {
    val ui by vm.ui.collectAsStateWithLifecycle()
    LifecycleStartEffect(Unit) {
        vm.refresh()
        onStopOrDispose { }
    }

    // A row of the proposal opens its explanation as a screen with back (D49).
    var explained by remember { mutableStateOf<Explained?>(null) }
    val shown = explained
    if (shown != null) {
        BackHandler { explained = null }
        ExplanationScreen(shown, back = "Vandaag", onBack = { explained = null })
        return
    }
    val open: (Explained) -> Unit = { explained = it }

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(start = 20.dp, top = 20.dp, end = 20.dp, bottom = 16.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween, verticalAlignment = Alignment.CenterVertically) {
            Text(TodayTexts.date(ui.date), style = GfText.Date)
            Text("GemberFit", style = GfText.Brand)
        }
        val plan = ui.plan
        if (plan == null || ui.card == TodayCard.NoPlan) {
            NoPlanCard(ui.fetch, vm::refresh)
            return@Column
        }
        ReadinessCard(plan)
        when (ui.card) {
            TodayCard.Proposal -> ProposalCard(plan, vm::choose, onStart, open)
            TodayCard.Lighter -> LighterCard(plan, vm::choose, onStart, open)
            TodayCard.RestDay -> RestDayCard(plan, onStart)
            TodayCard.RestChosen -> RestChosenCard(vm::choose)
            TodayCard.Unwell -> UnwellCard(ui.local.feelFineGiven, vm::feelFine)
            TodayCard.Done -> DoneCard(ui.local)
            TodayCard.None, TodayCard.NoPlan -> Unit
        }
    }
}

@Composable
private fun ReadinessCard(plan: PlanDto) {
    PlanCard {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(16.dp)) {
            ReadinessRing(plan.readiness)
            Column {
                Label("Belastbaarheid")
                Text(plan.headline, style = GfText.Heading)
            }
        }
        if (plan.reasons.isNotEmpty()) {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                for (reason in plan.reasons) {
                    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
                        val dot = when (reason.tone) {
                            ReasonTone.Lowers -> Gf.Ginger
                            ReasonTone.Normal -> Gf.Ok
                            ReasonTone.Note, ReasonTone.None -> Gf.Muted
                        }
                        Text("●", style = GfText.Reason, color = dot)
                        Text(reason.text, style = GfText.Reason)
                    }
                }
            }
        }
    }
}

/** The mock's `.ring`: readiness as a teal share of a 64 dp circle, the number inside. */
@Composable
private fun ReadinessRing(value: Int) {
    Box(Modifier.size(64.dp), contentAlignment = Alignment.Center) {
        Canvas(Modifier.size(64.dp)) {
            val width = 6.dp.toPx()
            val topLeft = Offset(width / 2, width / 2)
            val arc = Size(size.width - width, size.height - width)
            drawArc(Gf.Track, 0f, 360f, useCenter = false, topLeft = topLeft, size = arc, style = Stroke(width))
            drawArc(Gf.Ok, -90f, 3.6f * value.coerceIn(0, 100), useCenter = false, topLeft = topLeft, size = arc, style = Stroke(width))
        }
        Text(value.toString(), style = GfText.Number)
    }
}

@Composable
private fun ProposalCard(plan: PlanDto, choose: (DayChoice) -> Unit, onStart: (PlanDto, SessionVariant) -> Unit, open: (Explained) -> Unit) {
    PlanCard {
        Label("Voorstel · Binnen · ${plan.session.minutes} min")
        Text("Hele lichaam", style = GfText.Subheading)
        SessionList(plan.session, open)
        PrimaryButton("Start training") { onStart(plan, SessionVariant.Proposal) }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            PairButton("Lichter maken") { choose(DayChoice.Lighter) }
            PairButton("Rustdag") { choose(DayChoice.Rest) }
        }
    }
}

@Composable
private fun LighterCard(plan: PlanDto, choose: (DayChoice) -> Unit, onStart: (PlanDto, SessionVariant) -> Unit, open: (Explained) -> Unit) {
    PlanCard {
        Label("Lichter · Binnen · ${plan.lighter.minutes} min")
        Text("Makkelijke versies", style = GfText.Subheading)
        SessionList(plan.lighter, open)
        PrimaryButton("Start training") { onStart(plan, SessionVariant.Lighter) }
        Link("Terug naar het voorstel (${plan.session.minutes} min)") { choose(DayChoice.None) }
    }
}

/** Warm-up, the exercises with where they're done, and cool-down; each opens its explanation. */
@Composable
private fun SessionList(session: PlannedSessionDto, open: (Explained) -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
        ListLine(TodayTexts.warmUp(session.warmUp), TodayTexts.minutes(session.warmUp.target), soft = true) {
            open(Explained(session.warmUp, FigureInk.Ginger))
        }
        for (item in session.items) {
            ListLine(item.exercise.name, TodayTexts.place(item.exercise.where), soft = false) {
                open(Explained(item.exercise, FigureInk.Ginger))
            }
        }
        ListLine(TodayTexts.coolDown(session.coolDown), TodayTexts.minutes(session.coolDown.target), soft = true) {
            open(Explained(session.coolDown, FigureInk.Teal))
        }
    }
}

/** The mock's `.list div`, with its `.chev`. */
@Composable
private fun ListLine(name: String, trailing: String, soft: Boolean, onClick: () -> Unit) {
    Row(
        modifier = Modifier.fillMaxWidth().heightIn(min = 30.dp).clickable(role = Role.Button, onClickLabel = "uitleg openen", onClick = onClick),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(name, style = GfText.Line, color = if (soft) Gf.Muted else Gf.Text, modifier = Modifier.weight(1f))
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(trailing, style = GfText.Line, color = Gf.Muted)
            Text("›", style = GfText.Line, color = Gf.Chevron)
        }
    }
}

@Composable
private fun RestDayCard(plan: PlanDto, onStart: (PlanDto, SessionVariant) -> Unit) {
    PlanCard {
        Label("Voorstel · Rust")
        Text("Vandaag rust je", style = GfText.Subheading)
        Text(REST_TEXT, style = GfText.Paragraph)
        // Every rest day carries the lighter session; only the unwell rest has none (D41).
        if (plan.lighter.minutes > 0) {
            Row { PairButton("Toch ${plan.lighter.minutes} minuten rustig bewegen") { onStart(plan, SessionVariant.RestOption) } }
        }
    }
}

@Composable
private fun RestChosenCard(choose: (DayChoice) -> Unit) {
    PlanCard {
        Label("Rust")
        Text("Rustdag gekozen", style = GfText.Subheading)
        Text(REST_TEXT, style = GfText.Paragraph)
        Row { PairButton("Toch het voorstel") { choose(DayChoice.None) } }
    }
}

@Composable
private fun UnwellCard(feelFineGiven: Boolean, feelFine: () -> Unit) {
    PlanCard(alert = true) {
        Label("Voorstel · Rust")
        Text("Eerst weer goed voelen", style = GfText.Subheading)
        Text("Tot je zegt dat het weer gaat, stel ik alleen rust voor.", style = GfText.Paragraph)
        val shape = RoundedCornerShape(14.dp)
        Column(
            modifier = Modifier.fillMaxWidth().clip(shape).background(Gf.Safety).border(1.dp, Gf.Stop, shape).padding(14.dp),
            verticalArrangement = Arrangement.spacedBy(6.dp),
        ) {
            Text("Nog pijn op de borst, of duizelig?", style = GfText.Paragraph.copy(color = Gf.Text, fontWeight = FontWeight.Bold))
            Text("Bel 112. Overleg met je huisarts voordat je weer gaat trainen.", style = GfText.Paragraph.copy(color = Gf.Text))
        }
        // Until the backend has it, the plan stays the unwell rest; the note says it's on its way.
        if (feelFineGiven) {
            Note("Doorgegeven. Zodra de server bereikbaar is, komt er een nieuw voorstel.")
        } else {
            Row { PairButton("Ik voel me weer goed", onClick = feelFine) }
        }
    }
}

@Composable
private fun DoneCard(local: LocalDay) {
    PlanCard {
        Label("Vandaag gedaan")
        Text(
            buildAnnotatedString {
                withStyle(SpanStyle(color = Gf.Ok)) { append("✓") }
                append(" ${TodayTexts.done(local)}")
            },
            style = GfText.Subheading,
        )
        Text("Morgen staat hier een nieuw voorstel.", style = GfText.Paragraph)
        if (local.sessionQueued) Note("Nog niet verstuurd. Gaat vanzelf zodra de server bereikbaar is.")
    }
}

@Composable
private fun NoPlanCard(fetch: PlanFetch, retry: () -> Unit) {
    PlanCard {
        Label("Voorstel")
        Text("Nog geen voorstel voor vandaag", style = GfText.Subheading)
        Text(TodayTexts.noPlan(fetch), style = GfText.Paragraph)
        if (fetch != PlanFetch.NotConnected) {
            Row { PairButton("Opnieuw proberen", enabled = fetch != PlanFetch.Fetching, onClick = retry) }
        }
    }
}

private const val REST_TEXT = "Rust hoort erbij: zo bouwt je lichaam de buffer op. Rustig bewegen mag altijd."

/** The mock's `.card` on Vandaag: more room than Instellingen' cards, and red after an unwell stop. */
@Composable
private fun PlanCard(alert: Boolean = false, content: @Composable ColumnScope.() -> Unit) {
    val shape = RoundedCornerShape(20.dp)
    val box = Modifier.fillMaxWidth().clip(shape).background(if (alert) Gf.AlertCard else Gf.Card)
    Column(
        modifier = (if (alert) box.border(1.dp, Gf.Stop, shape) else box).padding(20.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
        content = content,
    )
}

@Composable
private fun Label(text: String) {
    Text(text.uppercase(), style = GfText.Label)
}

/** The mock's `.outline` in a `.pair`: buttons side by side, sharing the width. */
@Composable
private fun RowScope.PairButton(text: String, enabled: Boolean = true, onClick: () -> Unit) {
    val shape = RoundedCornerShape(12.dp)
    Box(
        modifier = Modifier
            .weight(1f)
            .height(46.dp)
            .clip(shape)
            .border(1.dp, Gf.Border, shape)
            .clickable(enabled = enabled, role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text(text, style = GfText.OutlineButton, color = if (enabled) Gf.Text else Gf.Muted)
    }
}
