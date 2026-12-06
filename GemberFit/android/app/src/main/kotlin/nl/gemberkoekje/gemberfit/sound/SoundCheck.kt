package nl.gemberkoekje.gemberfit.sound

import android.content.Context
import android.media.AudioManager
import android.media.ToneGenerator
import android.speech.tts.TextToSpeech
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import nl.gemberkoekje.gemberfit.settings.CueMode
import java.util.Locale

enum class Voice { Checking, Found, Missing }

/** Signalen in Instellingen: is there a Dutch voice, and how do the cues sound. */
class SoundCheck(context: Context) {
    private val dutch: Locale = Locale.forLanguageTag("nl-NL")
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main)
    private val voice = MutableStateFlow(Voice.Checking)
    private val speech = TextToSpeech(context.applicationContext, ::onReady)

    /** Whether a Dutch text-to-speech voice is installed. */
    val dutchVoice: StateFlow<Voice> = voice.asStateFlow()

    // Called later on the main thread, once the speech engine has started.
    private fun onReady(status: Int) {
        val found = status == TextToSpeech.SUCCESS && speech.isLanguageAvailable(dutch) >= TextToSpeech.LANG_AVAILABLE
        if (found) speech.language = dutch
        voice.value = if (found) Voice.Found else Voice.Missing
    }

    /** The cue for "jog" in [mode]: three short beeps and a long one, then the voice. */
    fun test(mode: CueMode) {
        scope.launch {
            if (mode != CueMode.Voice) beeps()
            if (mode != CueMode.Beeps && voice.value == Voice.Found) {
                speech.speak("Joggen. Zo klinkt GemberFit tijdens een training.", TextToSpeech.QUEUE_FLUSH, null, "test")
            }
        }
    }

    private suspend fun beeps() {
        val tone = ToneGenerator(AudioManager.STREAM_MUSIC, VOLUME)
        try {
            repeat(3) {
                tone.startTone(ToneGenerator.TONE_DTMF_9, SHORT_MS)
                delay(SHORT_MS + GAP_MS.toLong())
            }
            tone.startTone(ToneGenerator.TONE_DTMF_9, LONG_MS)
            delay(LONG_MS + GAP_MS.toLong())
        } finally {
            tone.release()
        }
    }

    fun close() {
        speech.shutdown()
        scope.cancel()
    }

    private companion object {
        const val VOLUME = 90
        const val SHORT_MS = 150
        const val LONG_MS = 700
        const val GAP_MS = 200
    }
}
