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

    /** Why Instellingen shows the maximum it shows. */
    enum class Source { Entered, EnteredButMeasured, Estimated, Measured, AgeMissing }

    /** The maximum Instellingen shows: the [value] the model uses, and its [source]. */
    data class Shown(val value: Int, val source: Source)

    /**
     * What Instellingen shows (PLAN.md D30): the entry or the estimate, unless the band [measured]
     * more (the backend's status; 0 when it didn't), which the model then uses instead.
     */
    fun shown(age: Int, override: Int, measured: Int): Shown {
        val own = of(age, override)
        return when {
            override > 0 && measured > override -> Shown(measured, Source.EnteredButMeasured)
            override > 0 -> Shown(override, Source.Entered)
            measured > own -> Shown(measured, Source.Measured)
            own > 0 -> Shown(own, Source.Estimated)
            else -> Shown(0, Source.AgeMissing)
        }
    }
}
