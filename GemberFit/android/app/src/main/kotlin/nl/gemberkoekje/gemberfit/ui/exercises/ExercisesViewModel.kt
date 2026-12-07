package nl.gemberkoekje.gemberfit.ui.exercises

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import nl.gemberkoekje.gemberfit.GemberFitApp

class ExercisesViewModel(app: Application) : AndroidViewModel(app) {
    private val graph = (app as GemberFitApp).graph
    private val gear = MutableStateFlow(graph.settings.profile())

    val ui: StateFlow<ExercisesUi> = combine(graph.library.library, gear, graph.libraryFetchState) { library, gear, fetch ->
        ExercisesUi(library, gear, fetch)
    }.stateIn(viewModelScope, SharingStarted.WhileSubscribed(STOP_AFTER_MILLIS), ExercisesUi())

    /** Each time Oefeningen shows, and with "Opnieuw proberen": the list on the phone shows meanwhile. */
    fun refresh() {
        gear.value = graph.settings.profile()
        viewModelScope.launch { graph.refreshLibrary() }
    }

    private companion object {
        const val STOP_AFTER_MILLIS = 5_000L
    }
}
