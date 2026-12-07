package nl.gemberkoekje.gemberfit.sync

import android.content.Context
import androidx.work.BackoffPolicy
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.NetworkType
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import nl.gemberkoekje.gemberfit.GemberFitApp
import java.util.concurrent.TimeUnit

/** The hourly background sync (D14): changes since the last run, never the backfill. */
class SyncWorker(context: Context, params: WorkerParameters) : CoroutineWorker(context, params) {
    override suspend fun doWork(): Result {
        val graph = (applicationContext as GemberFitApp).graph
        val outcome = graph.syncChanges()
        // Also fetches the plan the backend made since the last hour, such as after midnight.
        graph.refreshPlanAfterModel()
        return when (outcome) {
            null, SyncEngine.Outcome.Done, SyncEngine.Outcome.NotStarted -> Result.success()
            is SyncEngine.Outcome.Failed ->
                // Away from home without Tailscale: try a little later, then wait for the next hour.
                if (outcome.failure is SyncEngine.Failure.Unreachable && runAttemptCount < RETRIES) {
                    Result.retry()
                } else {
                    Result.failure()
                }
        }
    }

    private companion object {
        const val RETRIES = 2
    }
}

object SyncScheduler {
    private const val NAME = "gemberfit-sync"

    /** About once an hour with a network; keeps an existing schedule as it is. */
    fun schedule(context: Context) {
        val request = PeriodicWorkRequestBuilder<SyncWorker>(1, TimeUnit.HOURS)
            .setConstraints(Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
            .setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 15, TimeUnit.MINUTES)
            .build()
        WorkManager.getInstance(context).enqueueUniquePeriodicWork(NAME, ExistingPeriodicWorkPolicy.KEEP, request)
    }

    fun cancel(context: Context) {
        WorkManager.getInstance(context).cancelUniqueWork(NAME)
    }
}
