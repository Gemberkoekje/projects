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
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withTimeoutOrNull
import nl.gemberkoekje.gemberfit.api.ApiResult
import nl.gemberkoekje.gemberfit.api.FeelFineDto
import nl.gemberkoekje.gemberfit.api.GemberFitApi
import nl.gemberkoekje.gemberfit.api.IngestApi
import nl.gemberkoekje.gemberfit.api.SessionLogDto
import nl.gemberkoekje.gemberfit.health.HealthAccess
import nl.gemberkoekje.gemberfit.health.HealthConnectSource
import nl.gemberkoekje.gemberfit.plan.EventQueue
import nl.gemberkoekje.gemberfit.plan.GemberFitDatabase
import nl.gemberkoekje.gemberfit.plan.LibraryCache
import nl.gemberkoekje.gemberfit.plan.PlanCache
import nl.gemberkoekje.gemberfit.plan.PlanFetch
import nl.gemberkoekje.gemberfit.settings.DeviceTokenVault
import nl.gemberkoekje.gemberfit.settings.Settings
import nl.gemberkoekje.gemberfit.settings.SyncFailure
import nl.gemberkoekje.gemberfit.sync.SyncEngine
import nl.gemberkoekje.gemberfit.ui.figure.Figures
import nl.gemberkoekje.gemberfit.util.Times
import java.time.Duration
import java.time.Instant
import java.util.UUID
import kotlin.time.Duration.Companion.minutes
import kotlin.time.Duration.Companion.seconds

/** The app's few long-lived objects, made once in [GemberFitApp]. */
class AppGraph(private val context: Context) {
    val settings = Settings(context)
    val vault = DeviceTokenVault(context)
    private val database by lazy { GemberFitDatabase.open(context) }

    /** Today's plan and the day's choice, kept on the phone (D43). */
    val plans by lazy { PlanCache(database.plans()) }

    /** Session logs and "Ik voel me weer goed", on their way to the backend (D43). */
    val events by lazy { EventQueue(database.events()) }

    /** The exercise library for Oefeningen, kept on the phone (D51). */
    val library by lazy { LibraryCache(database.library()) }

    /** The moving figure of every exercise (D48), read from assets/figures.json on first use. */
    val figures: Figures by lazy { Figures.parse(context.assets.open("figures.json").bufferedReader().use { it.readText() }) }

    /** Runs started from the screen outlive it; the backfill is the exception (see [runWhileOpen]). */
    val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)

    private val running = MutableStateFlow(0)
    private val backfill = MutableStateFlow<SyncEngine.Progress?>(null)

    /** How many syncs are running now. */
    val syncsRunning: StateFlow<Int> = running.asStateFlow()

    /** Where the backfill is, while it runs. */
    val backfillProgress: StateFlow<SyncEngine.Progress?> = backfill.asStateFlow()

    private val planFetch = MutableStateFlow<PlanFetch>(PlanFetch.Idle)

    /** How the last fetch of the plan went. */
    val planFetchState: StateFlow<PlanFetch> = planFetch.asStateFlow()

    private val libraryFetch = MutableStateFlow<PlanFetch>(PlanFetch.Idle)

    /** How the last fetch of the library went, for Oefeningen before it has one. */
    val libraryFetchState: StateFlow<PlanFetch> = libraryFetch.asStateFlow()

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
        // An upload that saved something makes the backend run the model, and with it the plan.
        val ingest = IngestApi { request ->
            api.ingest(request).also { result ->
                if (result is ApiResult.Ok && result.value.records + result.value.stepHours + result.value.deleted > 0) modelWillRun()
            }
        }
        return SyncEngine(HealthConnectSource(client), ingest, settings)
    }

    /** The hourly sync, and Nu synchroniseren. Null when there is nothing to sync with yet. */
    suspend fun syncChanges(): SyncEngine.Outcome? {
        pushProfile()
        sendEvents()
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
            sendEvents()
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
            // A new profile, such as equipment switched on, makes the plan again.
            modelWillRun()
        }
    }

    private val eventLock = Mutex()

    /** A session ended: keep its log and send it (D43). Outlives the player screen. */
    fun sessionEnded(log: SessionLogDto) {
        scope.launch {
            events.add(log, Instant.now())
            sendEvents()
        }
    }

    /** "Ik voel me weer goed" (D41): the backend proposes training again once it has this. */
    fun feelFine() {
        scope.launch {
            val now = Instant.now()
            events.add(FeelFineDto(UUID.randomUUID().toString(), Times.iso(now, null)), now)
            sendEvents()
        }
    }

    /**
     * Sends the queue: after a session, with every sync and when the app opens (D43). Events leave
     * the queue only after the 200. The backend makes today's plan again before it answers, so the
     * plan is fetched at once.
     */
    suspend fun sendEvents() {
        eventLock.withLock {
            if (!settings.connected) return
            val api = api() ?: return
            if (events.send(api::postEvents, Instant::now) > 0) refreshPlan()
        }
    }

    private val planLock = Mutex()

    @Volatile private var modelRequestedAt: Instant = Instant.EPOCH

    @Volatile private var planFetchedAt: Instant = Instant.EPOCH

    private var planJob: Job? = null

    /** Fetches today's plan and keeps it (D40): when Vandaag opens, and with "Opnieuw proberen". */
    suspend fun refreshPlan() = planLock.withLock { fetchPlan() }

    /**
     * The backend runs the model 30 seconds after an upload that saved something, or a new profile,
     * and makes the plan again (D31, D40): fetch it once that has happened.
     */
    private fun modelWillRun() {
        modelRequestedAt = Instant.now()
        planJob?.cancel()
        planJob = scope.launch { refreshPlanAfterModel() }
    }

    /**
     * Fetches the plan once the model has had its time after the last upload that saved something.
     * The hourly sync calls it too, so a fetch that the app made just before is not made twice.
     */
    suspend fun refreshPlanAfterModel() {
        val due = modelRequestedAt.plus(AFTER_MODEL)
        val wait = Duration.between(Instant.now(), due)
        if (!wait.isNegative) delay(wait.toMillis())
        planLock.withLock {
            val fetched = planFetchedAt
            if (fetched.isAfter(due) && fetched.isAfter(Instant.now().minus(RECENT_FETCH))) return
            fetchPlan()
        }
    }

    private suspend fun fetchPlan() {
        val api = if (settings.connected) api() else null
        if (api == null) {
            planFetch.value = PlanFetch.NotConnected
            return
        }
        planFetch.value = PlanFetch.Fetching
        planFetch.value = when (val result = api.plan()) {
            is ApiResult.Ok -> {
                planFetchedAt = Instant.now()
                plans.save(result.value, planFetchedAt)
                PlanFetch.Idle
            }
            ApiResult.Unauthorized -> PlanFetch.Unauthorized
            is ApiResult.Unreachable -> PlanFetch.Unreachable
            is ApiResult.Refused -> PlanFetch.Refused(result.code)
        }
        // The library comes with the plan (D51): new equipment changes both.
        if (planFetch.value == PlanFetch.Idle) libraryLock.withLock { fetchLibrary(api) }
    }

    private val libraryLock = Mutex()

    /** Fetches the library and keeps it: when Oefeningen opens, and with "Opnieuw proberen". */
    suspend fun refreshLibrary() = libraryLock.withLock {
        val api = if (settings.connected) api() else null
        if (api == null) {
            libraryFetch.value = PlanFetch.NotConnected
            return@withLock
        }
        fetchLibrary(api)
    }

    private suspend fun fetchLibrary(api: GemberFitApi) {
        libraryFetch.value = PlanFetch.Fetching
        libraryFetch.value = when (val result = api.exercises()) {
            is ApiResult.Ok -> {
                library.save(result.value, Instant.now())
                PlanFetch.Idle
            }
            ApiResult.Unauthorized -> PlanFetch.Unauthorized
            is ApiResult.Unreachable -> PlanFetch.Unreachable
            is ApiResult.Refused -> PlanFetch.Refused(result.code)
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

        /** The backend's 30 seconds before the model runs (D31), and a little for the run itself. */
        val AFTER_MODEL: Duration = Duration.ofSeconds(35)

        /** A plan fetched this recently, after the model ran, isn't fetched again. */
        val RECENT_FETCH: Duration = Duration.ofMinutes(1)
    }
}
