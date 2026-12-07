package nl.gemberkoekje.gemberfit.ui.player

import android.app.Application
import android.os.SystemClock
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.flatMapLatest
import kotlinx.coroutines.flow.flowOf
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import nl.gemberkoekje.gemberfit.GemberFitApp
import nl.gemberkoekje.gemberfit.api.PlanDto
import nl.gemberkoekje.gemberfit.api.SessionVariant
import nl.gemberkoekje.gemberfit.api.StopReason
import nl.gemberkoekje.gemberfit.player.Cue
import nl.gemberkoekje.gemberfit.player.Cues
import nl.gemberkoekje.gemberfit.player.Phase
import nl.gemberkoekje.gemberfit.player.PlayerView
import nl.gemberkoekje.gemberfit.player.SessionPlayer
import nl.gemberkoekje.gemberfit.sound.CuePlayer
import java.time.Instant

/**
 * The session on screen (D42), kept by the activity so it survives Vandaag and a rotation. The
 * [SessionPlayer] does the work; this ticks it, plays its cues and queues its log when it ends.
 */
class PlayerViewModel(app: Application) : AndroidViewModel(app) {
    private val graph = (app as GemberFitApp).graph
    private var cuePlayer: CuePlayer? = null
    private var player: SessionPlayer? = null
    private var ticker: Job? = null
    private val state = MutableStateFlow<PlayerView?>(null)
    private val muted = MutableStateFlow(false)
    private val logId = MutableStateFlow("")

    /** What the player shows; null when no session runs. */
    val view: StateFlow<PlayerView?> = state.asStateFlow()

    /** The voice button in the top bar: all cues off for this session. */
    val mute: StateFlow<Boolean> = muted.asStateFlow()

    /** Whether the backend has the finished session's log (the summary's box). */
    @OptIn(ExperimentalCoroutinesApi::class)
    val sent: StateFlow<Boolean> = logId
        .flatMapLatest { id -> if (id.isEmpty()) flowOf(false) else graph.events.all.map { events -> events.any { it.id == id && it.sent } } }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(STOP_AFTER_MILLIS), false)

    /** "Start training" or "Toch N minuten rustig bewegen" on Vandaag. */
    fun start(plan: PlanDto, variant: SessionVariant) {
        if (player != null) return
        val session = SessionPlayer(plan, variant, clock = Instant::now)
        player = session
        cuePlayer = CuePlayer(getApplication())
        muted.value = false
        logId.value = ""
        play(session.begin())
        ticker = viewModelScope.launch {
            var last = SystemClock.elapsedRealtime()
            while (isActive) {
                delay(TICK_MILLIS)
                val now = SystemClock.elapsedRealtime()
                play(session.tick(now - last))
                last = now
            }
        }
    }

    fun next() = act { it.next() }

    fun startTimed() = act { it.startTimed() }

    fun minus() = act { it.minus(); emptyList() }

    fun plus() = act { it.plus(); emptyList() }

    fun toggleEasier() = act { it.toggleEasier() }

    fun pause() = act { it.pause(); emptyList() }

    fun resume() = act { it.resume(); emptyList() }

    fun end() = act { it.end() }

    fun stop() = act {
        it.stop()
        cuePlayer?.silence()
        emptyList()
    }

    fun cancelStop() = act { it.cancelStop(); emptyList() }

    fun choose(reason: StopReason) = act { it.choose(reason); emptyList() }

    fun coolDownAfterStop() = act { it.coolDownAfterStop() }

    fun endAfterStop() = act { it.endAfterStop() }

    fun toggleMute() {
        muted.value = !muted.value
        if (muted.value) cuePlayer?.silence()
    }

    /** "Naar vandaag" on the summary. */
    fun close() {
        ticker?.cancel()
        ticker = null
        player = null
        state.value = null
        logId.value = ""
        cuePlayer?.close()
        cuePlayer = null
    }

    private fun act(action: (SessionPlayer) -> List<Cue>) {
        val session = player ?: return
        play(action(session))
    }

    private fun play(cues: List<Cue>) {
        val session = player ?: return
        val voice = cuePlayer
        val heard = if (muted.value || voice == null) emptyList() else Cues.forMode(cues, graph.settings.cueMode)
        voice?.play(heard) { hold -> player?.spoken(hold) }
        // An explanation that won't be spoken (beeps only, or muted) doesn't hold up the clock.
        for (cue in cues) if (cue is Cue.Say && cue.hold != 0 && cue !in heard) session.spoken(cue.hold)
        if (session.phase == Phase.Finished && logId.value.isEmpty()) {
            ticker?.cancel()
            logId.value = session.log.id
            graph.sessionEnded(session.log)
        }
        state.value = session.view()
    }

    override fun onCleared() {
        cuePlayer?.close()
    }

    private companion object {
        /** Four times a second, so the clock turns over close to each whole second. */
        const val TICK_MILLIS = 250L
        const val STOP_AFTER_MILLIS = 5_000L
    }
}
