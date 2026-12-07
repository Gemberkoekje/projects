package nl.gemberkoekje.gemberfit.sound

import android.content.Context
import android.media.AudioManager
import android.media.ToneGenerator
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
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
    private val queue = Channel<Queued>(Channel.UNLIMITED)
    private val voiceFound = CompletableDeferred<Boolean>()
    private val speech = TextToSpeech(context.applicationContext, ::onReady)
    private val tone = ToneGenerator(AudioManager.STREAM_MUSIC, VOLUME)

    /**
     * Raised by a new step and by [silence]: cues queued before it are skipped. Only touched on the
     * main thread, like everything here.
     */
    private var generation = 0

    /** What to call when an explanation being spoken ends, by utterance id. */
    private val speaking = HashMap<String, () -> Unit>()

    private class Queued(val generation: Int, val cue: Cue, val spoken: (Int) -> Unit)

    init {
        speech.setOnUtteranceProgressListener(Listener())
        scope.launch {
            for (queued in queue) if (queued.generation == generation) play(queued) else release(queued)
        }
    }

    // Called later on the main thread, once the speech engine has started.
    private fun onReady(status: Int) {
        val found = status == TextToSpeech.SUCCESS && speech.isLanguageAvailable(dutch) >= TextToSpeech.LANG_AVAILABLE
        if (found) speech.language = dutch
        voiceFound.complete(found)
    }

    /**
     * A new step's words cut off what is still being said for the step before, like an explanation.
     * [spoken] gets the number of a held explanation once it is said, cut off, or played as a beep.
     */
    fun play(cues: List<Cue>, spoken: (Int) -> Unit) {
        if (cues.any { it is Cue.Say && it.flush }) cutOff()
        for (cue in cues) queue.trySend(Queued(generation, cue, spoken))
    }

    private suspend fun play(queued: Queued) {
        when (val cue = queued.cue) {
            // The first words of a session come while the engine starts: they wait for it a moment.
            is Cue.Say -> if (withTimeoutOrNull(START_WAIT_MS) { voiceFound.await() } == true) {
                say(queued, cue)
            } else {
                beep(SHORT_MS)
                release(queued)
            }
            Cue.Beep -> beep(SHORT_MS)
            Cue.LongBeep -> beep(LONG_MS)
        }
    }

    private fun say(queued: Queued, cue: Cue.Say) {
        if (queued.generation != generation) return release(queued)
        if (cue.hold == 0) {
            speech.speak(cue.text, TextToSpeech.QUEUE_ADD, null, cue.text)
            return
        }
        val id = "hold-${cue.hold}"
        speaking[id] = { queued.spoken(cue.hold) }
        if (speech.speak(cue.text, TextToSpeech.QUEUE_ADD, null, id) != TextToSpeech.SUCCESS) speaking.remove(id)?.invoke()
    }

    /** Words that won't be spoken let their step's clock go. */
    private fun release(queued: Queued) {
        val cue = queued.cue
        if (cue is Cue.Say && cue.hold != 0) queued.spoken(cue.hold)
    }

    /** Runs on a thread of the speech engine: hands the end of an utterance to the main thread. */
    private inner class Listener : UtteranceProgressListener() {
        override fun onStart(utteranceId: String?) = Unit

        override fun onDone(utteranceId: String?) = ended(utteranceId)

        override fun onStop(utteranceId: String?, interrupted: Boolean) = ended(utteranceId)

        @Deprecated("Abstract in UtteranceProgressListener; onError(String, Int) calls it.")
        override fun onError(utteranceId: String?) = ended(utteranceId)

        private fun ended(utteranceId: String?) {
            val id = utteranceId ?: return
            scope.launch { speaking.remove(id)?.invoke() }
        }
    }

    private suspend fun beep(ms: Int) {
        tone.startTone(ToneGenerator.TONE_DTMF_9, ms)
        delay((ms + GAP_MS).toLong())
    }

    /** Stops what is still to come, for the stop button or the mute button. */
    fun silence() = cutOff()

    private fun cutOff() {
        generation++
        // Before the engine is up there is nothing to stop, and stop() only logs a warning.
        if (voiceFound.isCompleted) speech.stop()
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
