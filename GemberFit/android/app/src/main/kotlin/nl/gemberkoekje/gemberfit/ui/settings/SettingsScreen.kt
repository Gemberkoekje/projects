package nl.gemberkoekje.gemberfit.ui.settings

import android.annotation.SuppressLint
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.provider.Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.input.clearText
import androidx.compose.foundation.text.input.rememberTextFieldState
import androidx.compose.foundation.text.input.setTextAndPlaceCursorAtEnd
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.core.net.toUri
import androidx.health.connect.client.HealthConnectClient
import androidx.health.connect.client.PermissionController
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import nl.gemberkoekje.gemberfit.health.HealthAccess
import nl.gemberkoekje.gemberfit.profile.MaxHeartRate
import nl.gemberkoekje.gemberfit.settings.CueMode
import nl.gemberkoekje.gemberfit.settings.Settings
import nl.gemberkoekje.gemberfit.settings.SyncFailure
import nl.gemberkoekje.gemberfit.sound.Voice
import nl.gemberkoekje.gemberfit.ui.Card
import nl.gemberkoekje.gemberfit.ui.Check
import nl.gemberkoekje.gemberfit.ui.Field
import nl.gemberkoekje.gemberfit.ui.Input
import nl.gemberkoekje.gemberfit.ui.Link
import nl.gemberkoekje.gemberfit.ui.Note
import nl.gemberkoekje.gemberfit.ui.NoteWithLink
import nl.gemberkoekje.gemberfit.ui.OutlineButton
import nl.gemberkoekje.gemberfit.ui.PrimaryButton
import nl.gemberkoekje.gemberfit.ui.SecretInput
import nl.gemberkoekje.gemberfit.ui.Segmented
import nl.gemberkoekje.gemberfit.ui.SettingRow
import nl.gemberkoekje.gemberfit.ui.Status
import nl.gemberkoekje.gemberfit.ui.Stepper
import nl.gemberkoekje.gemberfit.ui.ThreeDigits
import nl.gemberkoekje.gemberfit.ui.ToggleRow
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GfText
import java.time.Instant
import java.time.ZoneId

/** Instellingen, as in mock/instellingen.html: first start until connected, then the everyday cards. */
@Composable
fun SettingsScreen(vm: SettingsViewModel) {
    val ui by vm.ui.collectAsStateWithLifecycle()
    val askAccess = rememberLauncherForActivityResult(PermissionController.createRequestPermissionResultContract()) {
        vm.onAccessResult()
    }
    LifecycleResumeEffect(Unit) {
        vm.refresh()
        onPauseOrDispose { }
    }

    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(start = 20.dp, top = 20.dp, end = 20.dp, bottom = 16.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        Text("Instellingen", style = GfText.Title)
        if (!ui.connected || ui.editing) ConnectionCard(ui, vm) else SyncCard(ui, vm)
        HealthCard(ui) { askAccess.launch(HealthAccess.ALL) }
        if (ui.connected) {
            AboutYouCard(ui, vm)
            TrainingCard(ui, vm)
            EquipmentCard(ui, vm)
            CuesCard(ui, vm)
        }
        PhoneCard(ui)
    }
}

@Composable
private fun ConnectionCard(ui: SettingsUi, vm: SettingsViewModel) {
    val address = rememberTextFieldState(ui.serverUrl.ifEmpty { Settings.DEFAULT_SERVER })
    val key = rememberTextFieldState()
    Card("Verbinding") {
        Field("Serveradres") {
            Input(
                address,
                modifier = Modifier.fillMaxWidth(),
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri, imeAction = ImeAction.Next),
            )
        }
        Field("Apparaatsleutel") {
            SecretInput(key, if (ui.hasToken) "Leeg laten om de sleutel te houden" else "Plak de sleutel uit 1Password")
        }
        PrimaryButton(if (ui.connecting) "Verbinden…" else "Verbinden", enabled = !ui.connecting) {
            vm.connect(address.text.toString(), key.text.toString())
        }
        if (ui.connectError.isNotEmpty()) Note(ui.connectError, color = Gf.Stop)
        Note("Werkt thuis, of onderweg met Tailscale aan.")
        if (ui.editing) Link("Annuleren") { vm.editConnection(false) }
    }
}

@Composable
private fun SyncCard(ui: SettingsUi, vm: SettingsViewModel) {
    val now = Instant.now()
    val zone = ZoneId.systemDefault()
    val failure = SyncTexts.failure(ui.lastFailure)
    val last = ui.lastSyncAt?.let { SyncTexts.moment(it, now, zone) }
    Card("Synchroniseren") {
        when {
            ui.syncing -> Status(Gf.Ok, "Bezig met synchroniseren…")
            failure != null -> Status(
                if (ui.lastFailure == SyncFailure.UNREACHABLE) Gf.Ginger else Gf.Stop,
                listOfNotNull(failure, last?.let { "laatst gelukt $it" }).joinToString(" · "),
            )
            last != null -> Status(Gf.Ok, "Verbonden · laatst $last")
            else -> Status(Gf.Ok, "Verbonden")
        }
        val note = SyncTexts.dataNote(ui.earliest, ui.status, now, zone)
        if (note.isNotEmpty()) Note(note)
        ui.backfill?.let { Note(SyncTexts.backfill(it.reachedBack, now, zone)) }
        if (ui.lastFailure == SyncFailure.UNREACHABLE) Note("Werkt thuis, of onderweg met Tailscale aan.")
        OutlineButton("Nu synchroniseren", enabled = !ui.syncing) { vm.syncNow() }
        Link("Adres of sleutel wijzigen") { vm.editConnection(true) }
    }
}

@Composable
private fun HealthCard(ui: SettingsUi, askAccess: () -> Unit) {
    val context = LocalContext.current
    Card("Health Connect") {
        when (val health = ui.health) {
            HealthState.Checking -> Status(Gf.Muted, "Even kijken…")
            HealthState.Missing -> Status(Gf.Stop, "Health Connect ontbreekt op deze telefoon")
            HealthState.UpdateNeeded -> {
                Status(Gf.Ginger, "Health Connect moet eerst bijgewerkt worden")
                OutlineButton("Bijwerken") { context.open(Intent(Intent.ACTION_VIEW, HEALTH_CONNECT_STORE.toUri())) }
            }
            is HealthState.Access -> if (!health.granted.read) {
                Status(Gf.Muted, "Nog geen toegang")
                Note(
                    "GemberFit leest hartslag, rusthartslag, hartslagvariatie, stappen, slaap en trainingen. " +
                        "Er gaat niets terug naar Health Connect.",
                )
                OutlineButton("Toegang geven", onClick = askAccess)
            } else {
                Check(true, "Toegang tot alle 6 soorten gegevens")
                Check(
                    health.granted.background,
                    if (health.backgroundAvailable) "Lezen op de achtergrond" else "Lezen op de achtergrond (kan deze telefoon nog niet)",
                )
                Check(health.granted.history, "Gegevens ouder dan 30 dagen")
                if (health.granted.all) {
                    OutlineButton("Toegang beheren") { context.manageHealthAccess() }
                } else {
                    OutlineButton("Toegang geven", onClick = askAccess)
                }
            }
        }
    }
}

@Composable
private fun AboutYouCard(ui: SettingsUi, vm: SettingsViewModel) {
    val age = rememberTextFieldState(if (ui.age > 0) ui.age.toString() else "")
    val max = rememberTextFieldState(if (ui.maxHrOverride > 0) ui.maxHrOverride.toString() else "")
    LaunchedEffect(age) {
        snapshotFlow { age.text.toString() }.collect { text ->
            vm.setAge(text.toIntOrNull()?.takeIf { it in MaxHeartRate.MIN_AGE..MaxHeartRate.MAX_AGE } ?: 0)
        }
    }
    LaunchedEffect(max) {
        snapshotFlow { max.text.toString() }.collect { text ->
            vm.setMaxHrOverride(text.toIntOrNull()?.takeIf { it in MIN_MAX_HR..MAX_MAX_HR } ?: 0)
        }
    }
    val numeric = KeyboardOptions(keyboardType = KeyboardType.Number, imeAction = ImeAction.Done)
    val numberStyle = GfText.Number.copy(textAlign = TextAlign.Center)
    val measured = ui.status?.maxHeartRate?.measured ?: 0
    Card("Over jou") {
        SettingRow("Leeftijd") {
            Input(age, modifier = Modifier.width(72.dp), textStyle = numberStyle, keyboardOptions = numeric, inputTransformation = ThreeDigits)
        }
        if (max.text.isNotEmpty()) {
            val shown = MaxHeartRate.shown(ui.age, ui.maxHrOverride, measured)
            SettingRow("Maximale hartslag") {
                Input(max, modifier = Modifier.width(72.dp), textStyle = numberStyle, keyboardOptions = numeric, inputTransformation = ThreeDigits)
            }
            val note = when (shown.source) {
                MaxHeartRate.Source.EnteredButMeasured -> "Zelf ingevuld, maar je bandje mat al ${shown.value}. Die telt."
                else -> "Zelf ingevuld."
            }
            NoteWithLink(note, "Uit leeftijd berekenen") { max.clearText() }
        } else {
            val shown = MaxHeartRate.shown(ui.age, 0, measured)
            SettingRow("Maximale hartslag") {
                Text(if (shown.value > 0) shown.value.toString() else "–", style = GfText.Number)
            }
            val note = when (shown.source) {
                MaxHeartRate.Source.Measured -> "Gemeten door je bandje."
                MaxHeartRate.Source.AgeMissing -> "Vul je leeftijd in."
                else -> "Berekend uit je leeftijd. Gaat vanzelf omhoog als je bandje een hogere hartslag meet."
            }
            NoteWithLink(note, "Zelf invullen") {
                max.setTextAndPlaceCursorAtEnd((if (shown.value > 0) shown.value else DEFAULT_MAX_HR).toString())
            }
        }
    }
}

@Composable
private fun TrainingCard(ui: SettingsUi, vm: SettingsViewModel) {
    Card("Trainingen") {
        SettingRow("Krachttrainingen per week") {
            Stepper(
                value = ui.strengthPerWeek,
                onMinus = { vm.setStrengthPerWeek(ui.strengthPerWeek - 1) },
                onPlus = { vm.setStrengthPerWeek(ui.strengthPerWeek + 1) },
                canMinus = ui.strengthPerWeek > 0,
                canPlus = ui.strengthPerWeek < Settings.MAX_STRENGTH_PER_WEEK,
            )
        }
        Note("Op droge dagen daartussen stel ik wandelen of joggen voor.")
    }
}

/** Materiaal (D46): what's off stays out of the plan. */
@Composable
private fun EquipmentCard(ui: SettingsUi, vm: SettingsViewModel) {
    Card("Materiaal") {
        ToggleRow("Elastiek", ui.hasBand, vm::setHasBand)
        ToggleRow("Deuranker", ui.hasDoorAnchor, vm::setHasDoorAnchor)
        ToggleRow("Fitnessring", ui.hasRing, vm::setHasRing)
        ToggleRow("Matje", ui.hasMat, vm::setHasMat)
        Note(
            "Zet aan wat je in huis hebt. Roeien vraagt elastiek én deuranker; tot dan trek je de fitnessring " +
                "uit elkaar, of train je je rug liggend op bed. Met een matje doe je de liggende oefeningen op de grond.",
        )
    }
}

@Composable
private fun CuesCard(ui: SettingsUi, vm: SettingsViewModel) {
    val context = LocalContext.current
    Card("Signalen") {
        Segmented(
            options = listOf(CueMode.Voice to "Stem", CueMode.Beeps to "Piepjes", CueMode.Both to "Beide"),
            selected = ui.cueMode,
            onSelect = vm::setCueMode,
        )
        Note("Voor binnen en buiten. Tijdens een training zet je de stem uit met het luidsprekertje.")
        when (ui.voice) {
            Voice.Checking -> Status(Gf.Muted, "Stem zoeken…")
            Voice.Found -> Status(Gf.Ok, "Nederlandse stem gevonden")
            Voice.Missing -> {
                Status(Gf.Ginger, "Geen Nederlandse stem gevonden")
                NoteWithLink("Installeer er een bij tekst-naar-spraak.", "Openen") {
                    context.open(Intent(TTS_SETTINGS))
                }
            }
        }
        OutlineButton("Geluid testen", onClick = vm::testSound)
    }
}

@Composable
private fun PhoneCard(ui: SettingsUi) {
    val context = LocalContext.current
    Card("Telefoon") {
        if (ui.ignoringBattery) {
            Status(Gf.Ok, "GemberFit mag op de achtergrond blijven draaien")
        } else {
            Status(Gf.Ginger, "Android kan GemberFit laten slapen")
            Note("Dan stopt het synchroniseren op de achtergrond.")
            OutlineButton("Nooit laten slapen") { context.askNeverSleep() }
        }
    }
}

// Lint warns this breaks Play Store policy; GemberFit is sideloaded (D8), and One UI's sleeping
// apps would stop the hourly sync otherwise (D3).
@SuppressLint("BatteryLife")
private fun Context.askNeverSleep() {
    open(Intent(ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, "package:$packageName".toUri()))
}

/** GemberFit's own page in Health Connect, or Health Connect's settings when that isn't there. */
private fun Context.manageHealthAccess() {
    val own = Intent(MANAGE_HEALTH_PERMISSIONS).putExtra(Intent.EXTRA_PACKAGE_NAME, packageName)
    if (!open(own)) open(Intent(HealthConnectClient.ACTION_HEALTH_CONNECT_SETTINGS))
}

private fun Context.open(intent: Intent): Boolean =
    try {
        startActivity(intent)
        true
    } catch (e: ActivityNotFoundException) {
        false
    }

private const val MANAGE_HEALTH_PERMISSIONS = "android.health.connect.action.MANAGE_HEALTH_PERMISSIONS"
private const val TTS_SETTINGS = "com.android.settings.TTS_SETTINGS"
private const val HEALTH_CONNECT_STORE = "market://details?id=com.google.android.apps.healthdata"
private const val MIN_MAX_HR = 120
private const val MAX_MAX_HR = 230
private const val DEFAULT_MAX_HR = 180
