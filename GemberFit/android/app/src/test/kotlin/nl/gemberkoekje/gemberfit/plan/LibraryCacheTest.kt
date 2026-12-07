package nl.gemberkoekje.gemberfit.plan

import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.test.runTest
import nl.gemberkoekje.gemberfit.api.ApiJson
import nl.gemberkoekje.gemberfit.api.ExerciseListDto
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import java.io.File
import java.time.Instant

/** The library row in memory, as Room would keep it. */
private class FakeLibraryDao : LibraryDao {
    val row = MutableStateFlow<LibraryRow?>(null)

    override fun library(): Flow<LibraryRow?> = row

    override suspend fun save(row: LibraryRow) {
        this.row.value = row
    }
}

class LibraryCacheTest {
    private val dao = FakeLibraryDao()
    private val cache = LibraryCache(dao)
    private val sample = ApiJson.decodeFromString(ExerciseListDto.serializer(), File("../../backend/samples/exercises.json").readText())

    @Test
    fun before_the_first_fetch_there_is_no_library() = runTest {
        assertNull(cache.library.first())
    }

    @Test
    fun the_library_reads_back_as_it_was_kept() = runTest {
        cache.save(sample, Instant.parse("2026-12-07T18:00:00Z"))

        assertEquals(sample, cache.library.first())
        assertEquals(Instant.parse("2026-12-07T18:00:00Z").toEpochMilli(), dao.row.value?.fetchedAt)
    }

    @Test
    fun a_new_list_takes_the_place_of_the_old_one() = runTest {
        cache.save(sample, Instant.parse("2026-12-07T18:00:00Z"))

        cache.save(ExerciseListDto(sample.exercises.take(1)), Instant.parse("2026-12-08T18:00:00Z"))

        assertEquals(1, cache.library.first()?.exercises?.size)
    }

    @Test
    fun a_row_that_no_longer_reads_is_no_library() = runTest {
        dao.row.value = LibraryRow(LibraryRow.ONLY, "not json", 0)

        assertNull(cache.library.first())
    }
}
