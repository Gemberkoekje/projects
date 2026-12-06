package nl.gemberkoekje.gemberfit.sync

import java.time.Instant

/** What the sync remembers between runs. Kept in Settings on the phone; in memory in the tests. */
interface SyncState {
    /** Health Connect's change token for the five kinds of records; null before the first start. */
    var recordsToken: String?

    /** The change token for steps. */
    var stepsToken: String?

    /** Where the backfill started going back from: the moment the change tokens were taken. */
    var backfillFrom: Instant?

    /** Everything from here to [backfillFrom] has been uploaded; the backfill goes on before it. */
    var backfillCursor: Instant?

    /** Weeks without any data in a row, counted back from the cursor. */
    var emptyWeeks: Int

    var backfillDone: Boolean

    /** The oldest moment with data found so far: "Gegevens vanaf". */
    var earliestData: Instant?
}
