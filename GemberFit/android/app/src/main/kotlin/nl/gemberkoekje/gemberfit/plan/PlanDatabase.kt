package nl.gemberkoekje.gemberfit.plan

import android.content.Context
import androidx.room.AutoMigration
import androidx.room.Dao
import androidx.room.Database
import androidx.room.Entity
import androidx.room.Insert
import androidx.room.OnConflictStrategy
import androidx.room.PrimaryKey
import androidx.room.Query
import androidx.room.Room
import androidx.room.RoomDatabase
import androidx.room.Upsert
import kotlinx.coroutines.flow.Flow

/** The latest plan the backend sent for one local day (PLAN.md D43). */
@Entity(tableName = "plan")
data class PlanRow(
    /** yyyy-MM-dd. */
    @PrimaryKey val date: String,
    val version: Int,
    /** The plan as [nl.gemberkoekje.gemberfit.api.PlanDto] JSON. */
    val json: String,
    /** Epoch milliseconds. */
    val fetchedAt: Long,
)

/** "Lichter maken" or "Rustdag" for one day, kept apart so a newer plan doesn't undo it. */
@Entity(tableName = "day_choice")
data class DayChoiceRow(
    @PrimaryKey val date: String,
    /** A [DayChoice] name. */
    val choice: String,
)

/**
 * An event for the backend (D43): a session log or "Ik voel me weer goed". It stays a week after it
 * was sent, so Vandaag knows what was played today even before the plan says so.
 */
@Entity(tableName = "event_queue")
data class EventRow(
    /** Made on the phone; a resend overwrites the backend's copy. */
    @PrimaryKey val id: String,
    /** [EventKind] name. */
    val kind: String,
    /** The JSON of a [nl.gemberkoekje.gemberfit.api.SessionLogDto] or [nl.gemberkoekje.gemberfit.api.FeelFineDto]. */
    val json: String,
    /** Epoch milliseconds. */
    val createdAt: Long,
    /** Epoch milliseconds of the backend's 200; 0 while it waits in the queue. */
    val sentAt: Long,
)

/** The exercise library the backend last sent (D51), one row, so Oefeningen works offline. */
@Entity(tableName = "library")
data class LibraryRow(
    /** Always [LibraryRow.ONLY]. */
    @PrimaryKey val id: Int,
    /** The list as [nl.gemberkoekje.gemberfit.api.ExerciseListDto] JSON. */
    val json: String,
    /** Epoch milliseconds. */
    val fetchedAt: Long,
) {
    companion object {
        const val ONLY = 1
    }
}

@Dao
interface LibraryDao {
    @Query("SELECT * FROM library WHERE id = 1")
    fun library(): Flow<LibraryRow?>

    @Upsert
    suspend fun save(row: LibraryRow)
}

@Dao
interface EventDao {
    @Insert(onConflict = OnConflictStrategy.REPLACE)
    suspend fun add(row: EventRow)

    @Query("SELECT * FROM event_queue WHERE sentAt = 0 ORDER BY createdAt")
    suspend fun queued(): List<EventRow>

    @Query("UPDATE event_queue SET sentAt = :at WHERE id IN (:ids)")
    suspend fun markSent(ids: List<String>, at: Long)

    @Query("DELETE FROM event_queue WHERE sentAt > 0 AND createdAt < :before")
    suspend fun forgetSentBefore(before: Long)

    /** An event the backend refuses on its own: it would hold up the queue for good. */
    @Query("DELETE FROM event_queue WHERE id = :id")
    suspend fun forget(id: String)

    /** Every event still on the phone: a week at most, so a handful of rows. */
    @Query("SELECT * FROM event_queue ORDER BY createdAt")
    fun all(): Flow<List<EventRow>>
}

@Dao
interface PlanDao {
    @Query("SELECT * FROM `plan` WHERE date = :date")
    fun plan(date: String): Flow<PlanRow?>

    @Upsert
    suspend fun save(row: PlanRow)

    @Query("DELETE FROM `plan` WHERE date < :date")
    suspend fun forgetPlansBefore(date: String)

    @Query("SELECT * FROM day_choice WHERE date = :date")
    fun choice(date: String): Flow<DayChoiceRow?>

    @Upsert
    suspend fun choose(row: DayChoiceRow)

    @Query("DELETE FROM day_choice WHERE date < :date")
    suspend fun forgetChoicesBefore(date: String)
}

/**
 * The app's Room database (D43). Version 1 held the cached plan; version 2 adds the event queue, and
 * version 3 the exercise library (D51). Each version's schema is in `app/schemas/`, and a new one
 * migrates from the last: never destructively, because the queue may hold sessions the backend
 * hasn't got yet.
 */
@Database(
    entities = [PlanRow::class, DayChoiceRow::class, EventRow::class, LibraryRow::class],
    version = 3,
    autoMigrations = [AutoMigration(from = 1, to = 2), AutoMigration(from = 2, to = 3)],
)
abstract class GemberFitDatabase : RoomDatabase() {
    abstract fun plans(): PlanDao

    abstract fun events(): EventDao

    abstract fun library(): LibraryDao

    companion object {
        fun open(context: Context): GemberFitDatabase =
            Room.databaseBuilder(context, GemberFitDatabase::class.java, "gemberfit.db").build()
    }
}
