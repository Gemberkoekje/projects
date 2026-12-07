package nl.gemberkoekje.gemberfit

import android.content.Context
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull
import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.GemberFitApi
import nl.gemberkoekje.gemberfit.health.HealthAccess
import nl.gemberkoekje.gemberfit.health.HealthConnectSource
import nl.gemberkoekje.gemberfit.settings.DeviceTokenVault
import nl.gemberkoekje.gemberfit.settings.Settings
import nl.gemberkoekje.gemberfit.settings.SyncFailure
import nl.gemberkoekje.gemberfit.sync.SyncEngine
import java.time.Instant
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

/** The app's few long-lived objects, made once in [GemberFitApp]. */
class AppGraph(private val context: Context) {
    val settings = Settings(context)
    val vault = DeviceTokenVault(context)

    /** Runs started from the screen outlive it; the backfill is the exception (see [runWhileOpen]). */
    val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)

    private val running = MutableStateFlow(0)
    private val backfill = MutableStateFlow<SyncEngine.Progress?>(null)

    /** How many syncs are running now. */
    val syncsRunning: StateFlow<Int> = running.asStateFlow()

    /** Where the backfill is, while it runs. */
    val backfillProgress: StateFlow<SyncEngine.Progress?> = backfill.asStateFlow()

    /** The backend with the stored address and key, or null before Verbinden. */
    fun api(): GemberFitApi? {
        val url = GemberFitApi.parseBaseUrl(settings.serverUrl) ?: return null
        val token = vault.read() ?: return null
        return GemberFitApi(url, token)
    }

    /** A sync engine, or null until connected and given access to the six kinds of records. */
    private suspend fun engine(): SyncEngine? {
        if (!settings.connected) return null
        val client = HealthAccess.client(context) ?: return null
        if (!HealthAccess.granted(client).read) return null
        val api = api() ?: return null
        return SyncEngine(HealthConnectSource(client), api, settings)
    }

    /** The hourly sync, and Nu synchroniseren. Null when there is nothing to sync with yet. */
    suspend fun syncChanges(): SyncEngine.Outcome? {
        pushProfile()
        val engine = engine() ?: return null
        return counted {
            val outcome = engine.syncChanges()
            remember(outcome)
            outcome
        }
    }

    fun syncNow() {
        scope.launch { syncChanges() }
    }

    private val kicks = Channel<Unit>(Channel.CONFLATED)

    /** Something changed (connected, access given): [whileOpen] runs again. */
    fun kick() {
        kicks.trySend(Unit)
    }

    /**
     * Runs for as long as the app is in view: [runWhileOpen] now, after every [kick], and every 15
     * minutes, so a backfill that Health Connect's rate limit stopped goes on. The activity cancels
     * it when the app leaves the screen.
     */
    suspend fun whileOpen() {
        while (true) {
            pushProfile()
            runWhileOpen()
            withTimeoutOrNull(AGAIN_WHILE_OPEN) { kicks.receive() }
        }
    }

    /**
     * Takes the change tokens on the first run, catches up on changes, then goes on with the
     * backfill (D14). Cancelled when the app leaves the screen, the backfill keeps its place.
     */
    private suspend fun runWhileOpen() {
        val engine = engine() ?: return
        val started = engine.start()
        if (started is SyncEngine.Outcome.Failed) {
            remember(started)
            return
        }
        syncChanges()
        if (settings.backfillDone) return
        val cursor = settings.backfillCursor ?: Instant.now()
        backfill.value = SyncEngine.Progress(0, cursor)
        try {
            val outcome = engine.backfill { backfill.value = it }
            remember(outcome)
        } finally {
            backfill.value = null
        }
    }

    /** Asks the backend what it has, for the Synchroniseren card. */
    suspend fun refreshStatus() {
        val result = api()?.status()
        if (result is ApiResult.Ok) settings.status = result.value
    }

    private var profileJob: Job? = null

    /** Instellingen changed the profile: send it once the typing has stopped for a moment. */
    fun profileChanged() {
        profileJob?.cancel()
        profileJob = scope.launch {
            delay(PROFILE_DELAY)
            pushProfile()
        }
    }

    /**
     * Sends the profile when it differs from what the backend last accepted (D30): on every run of
     * [whileOpen], every hourly sync and after a change, so a failed send is retried.
     */
    private suspend fun pushProfile() {
        if (!settings.connected) return
        val api = api() ?: return
        val profile = settings.profile()
        if (profile == settings.sentProfile) return
        if (api.putProfile(profile) is ApiResult.Ok) {
            settings.sentProfile = profile
            refreshStatus()
        }
    }

    private suspend fun <T> counted(block: suspend () -> T): T {
        running.update { it + 1 }
        try {
            return block()
        } finally {
            running.update { it - 1 }
        }
    }

    private suspend fun remember(outcome: SyncEngine.Outcome) {
        when (outcome) {
            SyncEngine.Outcome.Done -> {
                settings.lastSyncAt = Instant.now()
                settings.lastFailure = ""
                refreshStatus()
            }
            SyncEngine.Outcome.NotStarted -> Unit
            is SyncEngine.Outcome.Failed -> settings.lastFailure = when (val failure = outcome.failure) {
                SyncEngine.Failure.Unauthorized -> SyncFailure.UNAUTHORIZED
                is SyncEngine.Failure.Unreachable -> SyncFailure.UNREACHABLE
                is SyncEngine.Failure.Refused -> "${SyncFailure.REFUSED}:${failure.code}"
                is SyncEngine.Failure.HealthConnect -> SyncFailure.HEALTH_CONNECT
            }
        }
    }

    private companion object {
        val AGAIN_WHILE_OPEN = 15.minutes

        /** Typing 40 passes 4 on the way: wait for the whole number. */
        val PROFILE_DELAY = 2.seconds
    }
}
