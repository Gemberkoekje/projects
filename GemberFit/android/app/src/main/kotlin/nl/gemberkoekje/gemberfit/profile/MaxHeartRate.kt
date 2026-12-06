package nl.gemberkoekje.gemberfit.profile

import kotlin.math.roundToInt

/** The maximum heart rate the model works with (brief, "Over jou"). */
object MaxHeartRate {
    const val MIN_AGE = 10
    const val MAX_AGE = 100

    /** Tanaka's estimate, 208 − 0.7 × age, as the brief has it. */
    fun estimate(age: Int): Int = (208 - 0.7 * age).roundToInt()

    /** The value filled in by hand when there is one, else the estimate; 0 while age is unknown. */
    fun of(age: Int, override: Int): Int = when {
        override > 0 -> override
        age in MIN_AGE..MAX_AGE -> estimate(age)
        else -> 0
    }
}
