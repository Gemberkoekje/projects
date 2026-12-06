package nl.gemberkoekje.gemberfit.api

import org.junit.Assert.assertEquals
import org.junit.Test
import java.io.File

/** The app speaks the backend's contract: backend/samples/ingest.json, which the backend's own specs load. */
class ContractTest {
    private val sample = File("../../backend/samples/ingest.json").readText()

    @Test
    fun the_backend_sample_reads_as_every_kind_of_record() {
        val request = ApiJson.decodeFromString(IngestRequest.serializer(), sample)

        assertEquals(
            listOf(
                HeartRateDto::class,
                RestingHeartRateDto::class,
                HeartRateVariabilityDto::class,
                SleepDto::class,
                ExerciseDto::class,
            ),
            request.records.map { it::class },
        )
        assertEquals(60, request.stepHours.single().minutes.size)
        assertEquals(listOf("sample-gone-1"), request.deleted)
    }

    @Test
    fun the_backend_sample_writes_back_unchanged() {
        val request = ApiJson.decodeFromString(IngestRequest.serializer(), sample)

        val written = ApiJson.encodeToJsonElement(IngestRequest.serializer(), request)

        assertEquals(ApiJson.parseToJsonElement(sample), written)
    }

    @Test
    fun the_status_reads_with_a_kind_that_has_nothing_yet() {
        val text = """{"types":[{"type":"steps","count":0,"latest":"0001-01-01T00:00:00+00:00"}]}"""

        val status = ApiJson.decodeFromString(SyncStatus.serializer(), text)

        assertEquals(TypeStatus("steps", 0, "0001-01-01T00:00:00+00:00"), status.types.single())
    }
}
