package nl.gemberkoekje.gemberfit.health

import android.content.Context
import androidx.health.connect.client.HealthConnectClient
import androidx.health.connect.client.HealthConnectFeatures
import androidx.health.connect.client.permission.HealthPermission
import androidx.health.connect.client.records.StepsRecord

/** The Health Connect permissions GemberFit asks for, and whether they are given. */
object HealthAccess {
    /** Reading the six kinds of records (PLAN.md D13). */
    val READ: Set<String> =
        (HealthConnectSource.RECORD_TYPES + StepsRecord::class).map { HealthPermission.getReadPermission(it) }.toSet()

    /** Reading with the app closed, for the hourly sync. */
    const val BACKGROUND = HealthPermission.PERMISSION_READ_HEALTH_DATA_IN_BACKGROUND

    /** Reading further back than 30 days before access was first given, for the backfill. */
    const val HISTORY = HealthPermission.PERMISSION_READ_HEALTH_DATA_HISTORY

    val ALL: Set<String> = READ + BACKGROUND + HISTORY

    /** Health Connect on this phone, or null when it isn't there (or needs an update first). */
    fun client(context: Context): HealthConnectClient? =
        if (HealthConnectClient.getSdkStatus(context) == HealthConnectClient.SDK_AVAILABLE) {
            HealthConnectClient.getOrCreate(context)
        } else {
            null
        }

    /** What has been given; the sync needs [READ], and [BACKGROUND] for the hourly run. */
    data class Granted(val read: Boolean, val background: Boolean, val history: Boolean) {
        val all: Boolean get() = read && background && history
    }

    suspend fun granted(client: HealthConnectClient): Granted {
        val granted = client.permissionController.getGrantedPermissions()
        return Granted(
            read = granted.containsAll(READ),
            background = BACKGROUND in granted,
            history = HISTORY in granted,
        )
    }

    /** False on an Android 14 phone whose Health Connect can't read in the background yet. */
    fun backgroundAvailable(client: HealthConnectClient): Boolean =
        client.features.getFeatureStatus(HealthConnectFeatures.FEATURE_READ_HEALTH_DATA_IN_BACKGROUND) ==
            HealthConnectFeatures.FEATURE_STATUS_AVAILABLE
}
