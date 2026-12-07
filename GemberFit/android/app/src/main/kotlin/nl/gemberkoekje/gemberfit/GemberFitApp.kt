package nl.gemberkoekje.gemberfit

import android.app.Application
import nl.gemberkoekje.gemberfit.sync.SyncScheduler

class GemberFitApp : Application() {
    lateinit var graph: AppGraph
        private set

    override fun onCreate() {
        super.onCreate()
        graph = AppGraph(this)
        if (graph.settings.connected) SyncScheduler.schedule(this)
    }
}
