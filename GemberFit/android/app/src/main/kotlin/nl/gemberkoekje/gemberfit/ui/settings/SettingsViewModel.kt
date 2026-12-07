package nl.gemberkoekje.gemberfit.ui.settings

import android.app.Application
import android.content.SharedPreferences
import android.os.PowerManager
import androidx.health.connect.client.HealthConnectClient
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import nl.gemberkoekje.gemberfit.GemberFitApp
import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.GemberFitApi
import nl.gemberkoekje.gemberfit.api.SyncStatus
import nl.gemberkoekje.gemberfit.health.HealthAccess
import nl.gemberkoekje.gemberfit.settings.CueMode
import nl.gemberkoekje.gemberfit.sound.SoundCheck
import nl.gemberkoekje.gemberfit.sound.Voice
import nl.gemberkoekje.gemberfit.sync.SyncEngine
import nl.gemberkoekje.gemberfit.sync.SyncScheduler
import java.time.Instant

/** Health Connect as Instellingen sees it. */
sealed interface HealthState {
    data object Checking : HealthState
    data object Missing : HealthState
    data object UpdateNeeded : HealthState
    data class Access(val granted: HealthAccess.Granted, val backgroundAvailable: Boolean) : HealthState
}

data class SettingsUi(
    val connected: Boolean = false,
    /** "Adres of sleutel wijzigen" is open. */
    val editing: Boolean = false,
    val serverUrl: String = "",
    val hasToken: Boolean = false,
    val connecting: Boolean = false,
    val connectError: String = "",
    val health: HealthState = HealthState.Checking,
    val ignoringBattery: Boolean = true,
    val syncing: Boolean = false,
    val backfill: SyncEngine.Progress? = null,
    val backfillDone: Boolean = false,
    val lastSyncAt: Instant? = null,
    val lastFailure: String = "",
    val earliest: Instant? = null,
    val status: SyncStatus? = null,
    val age: Int = 0,
    val maxHrOverride: Int = 0,
    val strengthPerWeek: Int = 3,
    val hasBand: Boolean = false,
    val hasDoorAnchor: Boolean = false,
    val hasRing: Boolean = false,
    val hasMat: Boolean = false,
    val cueMode: CueMode = CueMode.Both,
    val voice: Voice = Voice.Checking,
)

class SettingsViewModel(app: Application) : AndroidViewModel(app) {
    private val graph = (app as GemberFitApp).graph
    private val settings = graph.settings
    private val sound = SoundCheck(app)
    private val state = MutableStateFlow(SettingsUi())
    private val listener = SharedPreferences.OnSharedPreferenceChangeListener { _, _ -> reload() }

    val ui: StateFlow<SettingsUi> = state.asStateFlow()

    init {
        reload()
        // Read once: a Keystore decryption is too much for every preference change.
        state.update { it.copy(hasToken = graph.vault.read() != null) }
        settings.prefs.registerOnSharedPreferenceChangeListener(listener)
        viewModelScope.launch { graph.syncsRunning.collect { n -> state.update { it.copy(syncing = n > 0) } } }
        viewModelScope.launch { graph.backfillProgress.collect { p -> state.update { it.copy(backfill = p) } } }
        viewModelScope.launch { sound.dutchVoice.collect { v -> state.update { it.copy(voice = v) } } }
    }

    private fun reload() {
        state.update {
            it.copy(
                connected = settings.connected,
                serverUrl = settings.serverUrl,
                backfillDone = settings.backfillDone,
                lastSyncAt = settings.lastSyncAt,
                lastFailure = settings.lastFailure,
                earliest = settings.earliestData,
                status = settings.status,
                age = settings.age,
                maxHrOverride = settings.maxHrOverride,
                strengthPerWeek = settings.strengthPerWeek,
                hasBand = settings.hasBand,
                hasDoorAnchor = settings.hasDoorAnchor,
                hasRing = settings.hasRing,
                hasMat = settings.hasMat,
                cueMode = settings.cueMode,
            )
        }
    }

    /** Each time the screen shows: access and battery may have changed in the system settings. */
    fun refresh() {
        val power = getApplication<Application>().getSystemService(PowerManager::class.java)
        state.update { it.copy(ignoringBattery = power.isIgnoringBatteryOptimizations(getApplication<Application>().packageName)) }
        viewModelScope.launch {
            checkHealth()
            if (settings.connected) graph.refreshStatus()
        }
    }

    private suspend fun checkHealth(): HealthState {
        val app = getApplication<Application>()
        val health = when (HealthConnectClient.getSdkStatus(app)) {
            HealthConnectClient.SDK_AVAILABLE -> {
                val client = HealthConnectClient.getOrCreate(app)
                HealthState.Access(HealthAccess.granted(client), HealthAccess.backgroundAvailable(client))
            }
            HealthConnectClient.SDK_UNAVAILABLE_PROVIDER_UPDATE_REQUIRED -> HealthState.UpdateNeeded
            else -> HealthState.Missing
        }
        state.update { it.copy(health = health) }
        return health
    }

    /** Back from Health Connect's permission screen. */
    fun onAccessResult() {
        viewModelScope.launch {
            val before = (state.value.health as? HealthState.Access)?.granted
            val after = (checkHealth() as? HealthState.Access)?.granted ?: return@launch
            // History given after the backfill stopped: go back over it, now further than 30 days.
            if (after.history && before?.history == false && settings.backfillDone) {
                settings.backfillCursor = settings.backfillFrom
                settings.emptyWeeks = 0
                settings.backfillDone = false
            }
            if (after.read) graph.kick()
        }
    }

    fun editConnection(editing: Boolean) = state.update { it.copy(editing = editing, connectError = "") }

    /** Verbinden: checks the address and key with `GET /api/status` before keeping them. */
    fun connect(url: String, key: String) {
        val base = GemberFitApi.parseBaseUrl(url)
        val token = key.trim().ifEmpty { graph.vault.read().orEmpty() }
        val error = when {
            base == null -> "Dit is geen geldig adres. Het begint met https://"
            token.length < MIN_TOKEN_LENGTH -> "Deze sleutel is te kort. Kopieer hem opnieuw uit 1Password."
            else -> ""
        }
        if (base == null || error.isNotEmpty()) {
            state.update { it.copy(connectError = error) }
            return
        }
        state.update { it.copy(connecting = true, connectError = "") }
        viewModelScope.launch {
            val result = GemberFitApi(base, token).status()
            val failure = when (result) {
                is ApiResult.Ok -> ""
                ApiResult.Unauthorized -> "De server kent deze sleutel niet. Kopieer hem opnieuw uit 1Password."
                is ApiResult.Unreachable -> "Server niet bereikbaar. Ben je thuis, of staat Tailscale aan?"
                is ApiResult.Refused -> "Onverwacht antwoord van de server (${result.code}). Klopt het adres?"
            }
            if (result is ApiResult.Ok) {
                val address = base.toString().trimEnd('/')
                // Another server has none of the data: send it all again.
                if (settings.connected && address != settings.serverUrl.trimEnd('/')) settings.resetSync()
                graph.vault.write(token)
                settings.serverUrl = address
                settings.status = result.value
                settings.lastFailure = ""
                settings.connected = true
                SyncScheduler.schedule(getApplication())
                graph.kick()
            }
            state.update {
                it.copy(
                    connecting = false,
                    connectError = failure,
                    editing = it.editing && failure.isNotEmpty(),
                    hasToken = it.hasToken || failure.isEmpty(),
                )
            }
        }
    }

    fun syncNow() = graph.syncNow()

    fun setAge(age: Int) {
        settings.age = age
        graph.profileChanged()
    }

    fun setMaxHrOverride(value: Int) {
        settings.maxHrOverride = value
        graph.profileChanged()
    }

    fun setStrengthPerWeek(value: Int) {
        settings.strengthPerWeek = value
        graph.profileChanged()
    }

    fun setHasBand(on: Boolean) {
        settings.hasBand = on
        graph.profileChanged()
    }

    fun setHasDoorAnchor(on: Boolean) {
        settings.hasDoorAnchor = on
        graph.profileChanged()
    }

    fun setHasRing(on: Boolean) {
        settings.hasRing = on
        graph.profileChanged()
    }

    fun setHasMat(on: Boolean) {
        settings.hasMat = on
        graph.profileChanged()
    }

    fun setCueMode(mode: CueMode) {
        settings.cueMode = mode
    }

    fun testSound() = sound.test(state.value.cueMode)

    override fun onCleared() {
        settings.prefs.unregisterOnSharedPreferenceChangeListener(listener)
        sound.close()
    }

    private companion object {
        /** The backend refuses a shorter device token at startup (slice 1a). */
        const val MIN_TOKEN_LENGTH = 32
    }
}
