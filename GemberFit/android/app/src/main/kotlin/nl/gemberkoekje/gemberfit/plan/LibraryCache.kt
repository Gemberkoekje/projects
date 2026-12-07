package nl.gemberkoekje.gemberfit.plan

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.map
import kotlinx.serialization.SerializationException
import nl.gemberkoekje.gemberfit.api.ApiJson
import nl.gemberkoekje.gemberfit.api.ExerciseListDto
import java.time.Instant

/** The exercise library on the phone (D51): the last list the backend sent, for Oefeningen. */
class LibraryCache(private val dao: LibraryDao) {

    /** The library, or null before the first fetch (or if what is stored no longer reads). */
    val library: Flow<ExerciseListDto?> = dao.library().map { row -> row?.let { read(it.json) } }

    /** Keeps [list] in place of the one before. */
    suspend fun save(list: ExerciseListDto, fetchedAt: Instant) {
        dao.save(LibraryRow(LibraryRow.ONLY, ApiJson.encodeToString(ExerciseListDto.serializer(), list), fetchedAt.toEpochMilli()))
    }

    private fun read(json: String): ExerciseListDto? = try {
        ApiJson.decodeFromString(ExerciseListDto.serializer(), json)
    } catch (e: SerializationException) {
        null
    } catch (e: IllegalArgumentException) {
        null
    }
}
