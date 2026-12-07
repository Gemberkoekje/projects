package nl.gemberkoekje.gemberfit.profile

import org.junit.Assert.assertEquals
import org.junit.Test

class MaxHeartRateTest {
    @Test
    fun the_estimate_is_208_minus_seven_tenths_of_the_age() {
        assertEquals(180, MaxHeartRate.estimate(40))
        assertEquals(187, MaxHeartRate.estimate(30))
    }

    @Test
    fun a_value_filled_in_by_hand_wins() {
        assertEquals(192, MaxHeartRate.of(age = 40, override = 192))
    }

    @Test
    fun without_an_age_there_is_no_maximum() {
        assertEquals(0, MaxHeartRate.of(age = 0, override = 0))
    }
}
