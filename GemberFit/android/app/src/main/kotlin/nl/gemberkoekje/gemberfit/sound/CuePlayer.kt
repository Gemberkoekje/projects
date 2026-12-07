package nl.gemberkoekje.gemberfit.sound

import android.content.Context
import android.media.AudioManager
import android.media.ToneGenerator
import android.speech.tts.TextToSpeech
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull
import nl.gemberkoekje.gemberfit.player.Cue
import java.util.Locale

/**
 * Plays the player's cues during a session (D42): the Dutch voice and the beeps of
 * [SoundCheck], one after the other. Without a Dutch voice, words become a beep. One per session:
 * made at the start, closed at the end.
 */
class CuePlayer(context: Context) {
    private val dutch: Locale = Locale.forLanguageTag("nl-NL")
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val queue = Channel<Cue>(Channel.UNLIMITED)
    private val voiceFound = CompletableDeferred<Boolean>()
    private val speech = TextToSpeech(context.applicationContext, ::onReady)
    private val tone = ToneGenerator(AudioManager.STREAM_MUSIC, VOLUME)

    init {
        scope.launch {
            for (cue in queue) play(cue)
        }
    }

    // Called later on the main thread, once the speech engine has started.
    private fun onReady(status: Int) {
        val found = status == TextToSpeech.SUCCESS && speech.isLanguageAvailable(dutch) >= TextToSpeech.LANG_AVAILABLE
        if (found) speech.language = dutch
        voiceFound.complete(found)
    }

    fun play(cues: List<Cue>) {
        for (cue in cues) queue.trySend(cue)
    }

    private suspend fun play(cue: Cue) {
        when (cue) {
            // The first words of a session come while the engine starts: they wait for it a moment.
            is Cue.Say -> if (withTimeoutOrNull(START_WAIT_MS) { voiceFound.await() } == true) {
                speech.speak(cue.text, TextToSpeech.QUEUE_ADD, null, cue.text)
            } else {
                beep(SHORT_MS)
            }
            Cue.Beep -> beep(SHORT_MS)
            Cue.LongBeep -> beep(LONG_MS)
        }
    }

    private suspend fun beep(ms: Int) {
        tone.startTone(ToneGenerator.TONE_DTMF_9, ms)
        delay((ms + GAP_MS).toLong())
    }

    /** Stops what is still to come, for the end of a session or the mute button. */
    fun silence() {
        while (queue.tryReceive().isSuccess) Unit
        speech.stop()
        tone.stopTone()
    }

    fun close() {
        scope.cancel()
        queue.close()
        speech.shutdown()
        tone.release()
    }

    private companion object {
        const val VOLUME = 90
        const val SHORT_MS = 150
        const val LONG_MS = 700
        const val GAP_MS = 200
        const val START_WAIT_MS = 3_000L
    }
}
