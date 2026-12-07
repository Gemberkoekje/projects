package nl.gemberkoekje.gemberfit.plan

import android.content.Context
import androidx.room.Dao
import androidx.room.Database
import androidx.room.Entity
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
 * The app's Room database (D43). Version 1 holds the cached plan; slice 3c adds the event queue as
 * version 2, migrating from the schema in `app/schemas/`.
 */
@Database(entities = [PlanRow::class, DayChoiceRow::class], version = 1)
abstract class GemberFitDatabase : RoomDatabase() {
    abstract fun plans(): PlanDao

    companion object {
        fun open(context: Context): GemberFitDatabase =
            Room.databaseBuilder(context, GemberFitDatabase::class.java, "gemberfit.db").build()
    }
}
