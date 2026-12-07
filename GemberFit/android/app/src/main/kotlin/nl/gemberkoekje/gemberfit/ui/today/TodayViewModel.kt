package nl.gemberkoekje.gemberfit.ui.today

import android.app.Application
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.SharingStarted
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.flatMapLatest
import kotlinx.coroutines.flow.stateIn
import kotlinx.coroutines.launch
import nl.gemberkoekje.gemberfit.GemberFitApp
import nl.gemberkoekje.gemberfit.plan.DayChoice
import nl.gemberkoekje.gemberfit.plan.LocalDay
import java.time.Duration
import java.time.LocalDate
import java.time.LocalDateTime

class TodayViewModel(app: Application) : AndroidViewModel(app) {
    private val graph = (app as GemberFitApp).graph
    private val today = MutableStateFlow(LocalDate.now())

    @OptIn(ExperimentalCoroutinesApi::class)
    val ui: StateFlow<TodayUi> = today
        .flatMapLatest { date ->
            combine(graph.plans.plan(date), graph.plans.choice(date), graph.planFetchState, graph.events.all) { plan, choice, fetch, events ->
                TodayUi(date, plan, choice, fetch, LocalDay.of(events, date))
            }
        }
        .stateIn(viewModelScope, SharingStarted.WhileSubscribed(STOP_AFTER_MILLIS), TodayUi(LocalDate.now()))

    init {
        // Past midnight Vandaag is about the new day, and the backend has made its plan.
        viewModelScope.launch {
            while (true) {
                val now = LocalDateTime.now()
                delay(Duration.between(now, now.toLocalDate().plusDays(1).atStartOfDay()).toMillis() + AFTER_MIDNIGHT_MILLIS)
                refresh()
            }
        }
    }

    /** Each time Vandaag shows, and with "Opnieuw proberen" (D40). */
    fun refresh() {
        today.value = LocalDate.now()
        viewModelScope.launch { graph.refreshPlan() }
    }

    /** "Lichter maken", "Rustdag", or back to the proposal: only on the phone (D40). */
    fun choose(choice: DayChoice) {
        val date = today.value
        viewModelScope.launch { graph.plans.choose(date, choice) }
    }

    /** "Ik voel me weer goed" after an unwell stop (D41): queued and sent like a session. */
    fun feelFine() = graph.feelFine()

    private companion object {
        const val STOP_AFTER_MILLIS = 5_000L

        /** The backend's midnight model run takes a moment: ask a minute later. */
        const val AFTER_MIDNIGHT_MILLIS = 60_000L
    }
}
