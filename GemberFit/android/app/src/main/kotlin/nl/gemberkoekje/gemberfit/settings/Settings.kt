package nl.gemberkoekje.gemberfit.settings

import android.content.Context
import android.content.SharedPreferences
import androidx.core.content.edit
import nl.gemberkoekje.gemberfit.api.ApiJson
import nl.gemberkoekje.gemberfit.api.ProfileDto
import nl.gemberkoekje.gemberfit.api.SyncStatus
import nl.gemberkoekje.gemberfit.sync.SyncState
import java.time.Instant

/** How a training gives its cues (Signalen). */
enum class CueMode { Voice, Beeps, Both }

/**
 * Everything the app remembers apart from the device token (which lives in [DeviceTokenVault]).
 * Plain SharedPreferences: nothing here is secret, and backups are off (`allowBackup="false"`).
 */
class Settings(context: Context) : SyncState {
    val prefs: SharedPreferences = context.getSharedPreferences("gemberfit", Context.MODE_PRIVATE)

    var serverUrl: String
        get() = prefs.getString("serverUrl", null) ?: DEFAULT_SERVER
        set(value) = prefs.edit { putString("serverUrl", value) }

    /** Verbinden succeeded with the current address and key. */
    var connected: Boolean
        get() = prefs.getBoolean("connected", false)
        set(value) = prefs.edit { putBoolean("connected", value) }

    /** Age in years; 0 until filled in. */
    var age: Int
        get() = prefs.getInt("age", 0)
        set(value) = prefs.edit { putInt("age", value) }

    /** A maximum heart rate filled in by hand; 0 means: work it out from [age]. */
    var maxHrOverride: Int
        get() = prefs.getInt("maxHrOverride", 0)
        set(value) = prefs.edit { putInt("maxHrOverride", value) }

    var strengthPerWeek: Int
        get() = prefs.getInt("strengthPerWeek", DEFAULT_STRENGTH_PER_WEEK)
        set(value) = prefs.edit { putInt("strengthPerWeek", value.coerceIn(0, MAX_STRENGTH_PER_WEEK)) }

    // The equipment under Materiaal (D46): off until switched on.

    var hasBand: Boolean
        get() = prefs.getBoolean("hasBand", false)
        set(value) = prefs.edit { putBoolean("hasBand", value) }

    var hasDoorAnchor: Boolean
        get() = prefs.getBoolean("hasDoorAnchor", false)
        set(value) = prefs.edit { putBoolean("hasDoorAnchor", value) }

    var hasRing: Boolean
        get() = prefs.getBoolean("hasRing", false)
        set(value) = prefs.edit { putBoolean("hasRing", value) }

    var hasMat: Boolean
        get() = prefs.getBoolean("hasMat", false)
        set(value) = prefs.edit { putBoolean("hasMat", value) }

    /** Age, maximum, strength sessions and equipment as the backend wants them (PLAN.md D30, D46). */
    fun profile() = ProfileDto(
        age = age,
        maxHeartRateOverride = maxHrOverride,
        strengthPerWeek = strengthPerWeek,
        hasBand = hasBand,
        hasDoorAnchor = hasDoorAnchor,
        hasRing = hasRing,
        hasMat = hasMat,
    )

    /** The profile the backend last accepted; a different [profile] still has to be sent. */
    var sentProfile: ProfileDto?
        get() = prefs.getString("sentProfile", null)?.let { runCatching { ApiJson.decodeFromString(ProfileDto.serializer(), it) }.getOrNull() }
        set(value) = prefs.edit { putString("sentProfile", value?.let { ApiJson.encodeToString(ProfileDto.serializer(), it) }) }

    var cueMode: CueMode
        get() = prefs.getString("cueMode", null)?.let { runCatching { CueMode.valueOf(it) }.getOrNull() } ?: CueMode.Both
        set(value) = prefs.edit { putString("cueMode", value.name) }

    /** When the last sync finished without a failure. */
    var lastSyncAt: Instant?
        get() = instant("lastSyncAt")
        set(value) = putInstant("lastSyncAt", value)

    /** Why the last sync failed, as a [SyncFailure] code; empty when it didn't. */
    var lastFailure: String
        get() = prefs.getString("lastFailure", null).orEmpty()
        set(value) = prefs.edit { putString("lastFailure", value) }

    /** What the backend last said it has, from `GET /api/status`. */
    var status: SyncStatus?
        get() = prefs.getString("status", null)?.let { runCatching { ApiJson.decodeFromString(SyncStatus.serializer(), it) }.getOrNull() }
        set(value) = prefs.edit { putString("status", value?.let { ApiJson.encodeToString(SyncStatus.serializer(), it) }) }

    override var recordsToken: String?
        get() = prefs.getString("recordsToken", null)
        set(value) = prefs.edit { putString("recordsToken", value) }

    override var stepsToken: String?
        get() = prefs.getString("stepsToken", null)
        set(value) = prefs.edit { putString("stepsToken", value) }

    override var backfillFrom: Instant?
        get() = instant("backfillFrom")
        set(value) = putInstant("backfillFrom", value)

    override var backfillCursor: Instant?
        get() = instant("backfillCursor")
        set(value) = putInstant("backfillCursor", value)

    override var emptyWeeks: Int
        get() = prefs.getInt("emptyWeeks", 0)
        set(value) = prefs.edit { putInt("emptyWeeks", value) }

    override var backfillDone: Boolean
        get() = prefs.getBoolean("backfillDone", false)
        set(value) = prefs.edit { putBoolean("backfillDone", value) }

    override var earliestData: Instant?
        get() = instant("earliestData")
        set(value) = putInstant("earliestData", value)

    /**
     * Forgets the change tokens and the backfill, so the next start reads everything again. For a
     * new server: the backend's upserts make sending data it already has harmless.
     */
    fun resetSync() = prefs.edit {
        remove("recordsToken")
        remove("stepsToken")
        remove("backfillFrom")
        remove("backfillCursor")
        remove("emptyWeeks")
        remove("backfillDone")
        remove("earliestData")
        remove("lastSyncAt")
        remove("lastFailure")
        remove("status")
        remove("sentProfile")
    }

    private fun instant(key: String): Instant? =
        if (prefs.contains(key)) Instant.ofEpochMilli(prefs.getLong(key, 0)) else null

    private fun putInstant(key: String, value: Instant?) = prefs.edit {
        if (value == null) remove(key) else putLong(key, value.toEpochMilli())
    }

    companion object {
        const val DEFAULT_SERVER = "https://gemberfit.lan.gemberkoekje.nl"
        const val DEFAULT_STRENGTH_PER_WEEK = 3
        const val MAX_STRENGTH_PER_WEEK = 7
    }
}

/** Why a sync failed, as kept in [Settings.lastFailure]. */
object SyncFailure {
    const val UNAUTHORIZED = "unauthorized"
    const val UNREACHABLE = "unreachable"
    const val REFUSED = "refused"
    const val HEALTH_CONNECT = "healthConnect"
}
