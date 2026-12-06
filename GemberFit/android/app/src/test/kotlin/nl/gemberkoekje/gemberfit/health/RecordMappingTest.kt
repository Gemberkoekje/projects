package nl.gemberkoekje.gemberfit.health

import androidx.health.connect.client.records.ExerciseSessionRecord
import androidx.health.connect.client.records.HeartRateRecord
import androidx.health.connect.client.records.HeartRateVariabilityRmssdRecord
import androidx.health.connect.client.records.RestingHeartRateRecord
import androidx.health.connect.client.records.SleepSessionRecord
import androidx.health.connect.client.records.metadata.Metadata
import nl.gemberkoekje.gemberfit.api.ExerciseDto
import nl.gemberkoekje.gemberfit.api.HeartRateDto
import nl.gemberkoekje.gemberfit.api.HeartRateSampleDto
import nl.gemberkoekje.gemberfit.api.HeartRateVariabilityDto
import nl.gemberkoekje.gemberfit.api.RestingHeartRateDto
import nl.gemberkoekje.gemberfit.api.SleepDto
import nl.gemberkoekje.gemberfit.api.SleepStageDto
import org.junit.Assert.assertEquals
import org.junit.Test
import java.time.Instant
import java.time.ZoneOffset

class RecordMappingTest {
    private val plusOne = ZoneOffset.ofHours(1)
    private val plusTwo = ZoneOffset.ofHours(2)
    private fun at(text: String): Instant = Instant.parse(text)

    @Test
    fun heart_rate_samples_take_the_records_start_offset() {
        val record = HeartRateRecord(
            startTime = at("2026-12-05T08:00:00Z"),
            startZoneOffset = plusOne,
            endTime = at("2026-12-05T08:02:00Z"),
            endZoneOffset = plusOne,
            samples = listOf(HeartRateRecord.Sample(at("2026-12-05T08:01:00Z"), 131)),
            metadata = Metadata.manualEntry(),
        )

        val dto = HealthConnectSource.toDto(record) as HeartRateDto

        assertEquals("2026-12-05T09:00:00.000+01:00", dto.start)
        assertEquals("2026-12-05T09:02:00.000+01:00", dto.end)
        assertEquals(listOf(HeartRateSampleDto("2026-12-05T09:01:00.000+01:00", 131)), dto.samples)
    }

    @Test
    fun resting_heart_rate_and_variability_keep_their_values_and_offsets() {
        val resting = RestingHeartRateRecord(at("2026-12-05T06:00:00Z"), plusOne, 52, Metadata.manualEntry())
        val variability = HeartRateVariabilityRmssdRecord(at("2026-07-05T05:00:00Z"), plusTwo, 41.5, Metadata.manualEntry())

        val restingDto = HealthConnectSource.toDto(resting) as RestingHeartRateDto
        val variabilityDto = HealthConnectSource.toDto(variability) as HeartRateVariabilityDto

        assertEquals("2026-12-05T07:00:00.000+01:00", restingDto.time)
        assertEquals(52, restingDto.bpm)
        assertEquals("2026-07-05T07:00:00.000+02:00", variabilityDto.time)
        assertEquals(41.5, variabilityDto.rmssdMillis, 0.0)
    }

    @Test
    fun a_night_across_a_clock_change_keeps_both_offsets() {
        val record = SleepSessionRecord(
            startTime = at("2026-10-24T21:30:00Z"),
            startZoneOffset = plusTwo,
            endTime = at("2026-10-25T06:00:00Z"),
            endZoneOffset = plusOne,
            metadata = Metadata.manualEntry(),
            stages = listOf(
                SleepSessionRecord.Stage(at("2026-10-24T21:30:00Z"), at("2026-10-25T06:00:00Z"), SleepSessionRecord.STAGE_TYPE_LIGHT),
            ),
        )

        val dto = HealthConnectSource.toDto(record) as SleepDto

        assertEquals("2026-10-24T23:30:00.000+02:00", dto.start)
        assertEquals("2026-10-25T07:00:00.000+01:00", dto.end)
        assertEquals(
            listOf(SleepStageDto("2026-10-24T23:30:00.000+02:00", "2026-10-25T07:00:00.000+01:00", SleepSessionRecord.STAGE_TYPE_LIGHT)),
            dto.stages,
        )
    }

    @Test
    fun an_exercise_without_a_title_gets_an_empty_title() {
        val record = ExerciseSessionRecord(
            startTime = at("2026-12-05T09:00:00Z"),
            startZoneOffset = plusOne,
            endTime = at("2026-12-05T09:20:00Z"),
            endZoneOffset = plusOne,
            metadata = Metadata.manualEntry(),
            exerciseType = ExerciseSessionRecord.EXERCISE_TYPE_WALKING,
        )

        val dto = HealthConnectSource.toDto(record) as ExerciseDto

        assertEquals("", dto.title)
        assertEquals(ExerciseSessionRecord.EXERCISE_TYPE_WALKING, dto.exerciseType)
        assertEquals("2026-12-05T10:20:00.000+01:00", dto.end)
    }
}
