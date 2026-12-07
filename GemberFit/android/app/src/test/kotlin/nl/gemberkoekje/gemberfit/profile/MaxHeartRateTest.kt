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

    @Test
    fun instellingen_shows_the_estimate_until_the_band_measures_more() {
        assertEquals(MaxHeartRate.Shown(180, MaxHeartRate.Source.Estimated), MaxHeartRate.shown(age = 40, override = 0, measured = 0))
        assertEquals(MaxHeartRate.Shown(186, MaxHeartRate.Source.Measured), MaxHeartRate.shown(age = 40, override = 0, measured = 186))
    }

    @Test
    fun instellingen_says_when_the_band_measured_more_than_the_entry() {
        assertEquals(MaxHeartRate.Shown(190, MaxHeartRate.Source.Entered), MaxHeartRate.shown(age = 40, override = 190, measured = 0))
        assertEquals(MaxHeartRate.Shown(194, MaxHeartRate.Source.EnteredButMeasured), MaxHeartRate.shown(age = 40, override = 190, measured = 194))
    }

    @Test
    fun without_an_age_instellingen_asks_for_one() {
        assertEquals(MaxHeartRate.Shown(0, MaxHeartRate.Source.AgeMissing), MaxHeartRate.shown(age = 0, override = 0, measured = 0))
    }
}
