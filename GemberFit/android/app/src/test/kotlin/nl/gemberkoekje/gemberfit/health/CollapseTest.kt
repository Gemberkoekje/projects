package nl.gemberkoekje.gemberfit.health

import nl.gemberkoekje.gemberfit.sync.resting
import org.junit.Assert.assertEquals
import org.junit.Test
import java.time.Instant

class CollapseTest {
    private val now = Instant.parse("2026-12-06T08:00:00Z")

    @Test
    fun a_record_changed_and_then_deleted_is_only_deleted() {
        val collapsed = collapse(listOf(RecordChange.Upsert(resting("a", now)), RecordChange.Delete("a")))

        assertEquals(emptyList<String>(), collapsed.records.map { it.id })
        assertEquals(listOf("a"), collapsed.deleted)
    }

    @Test
    fun a_record_deleted_and_then_written_again_is_only_stored() {
        val collapsed = collapse(listOf(RecordChange.Delete("a"), RecordChange.Upsert(resting("a", now))))

        assertEquals(listOf("a"), collapsed.records.map { it.id })
        assertEquals(emptyList<String>(), collapsed.deleted)
    }

    @Test
    fun the_last_version_of_a_record_wins() {
        val first = resting("a", now)
        val second = resting("a", now.plusSeconds(60))

        val collapsed = collapse(listOf(RecordChange.Upsert(first), RecordChange.Upsert(second)))

        assertEquals(listOf(second), collapsed.records)
    }
}
