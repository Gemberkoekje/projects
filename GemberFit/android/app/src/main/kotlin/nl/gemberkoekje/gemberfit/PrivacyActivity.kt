package nl.gemberkoekje.gemberfit

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.material3.Text
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import nl.gemberkoekje.gemberfit.ui.Card
import nl.gemberkoekje.gemberfit.ui.Note
import nl.gemberkoekje.gemberfit.ui.OutlineButton
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GemberFitTheme
import nl.gemberkoekje.gemberfit.ui.theme.GfText

/** Health Connect shows this when it asks for access, and from its "how this app uses your data" link. */
class PrivacyActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            GemberFitTheme {
                Column(
                    modifier = Modifier.fillMaxSize().background(Gf.Screen).safeDrawingPadding().padding(20.dp),
                    verticalArrangement = Arrangement.spacedBy(14.dp),
                ) {
                    Text("Privacy", style = GfText.Title)
                    Card("Wat GemberFit leest") {
                        Note(
                            "Hartslag, rusthartslag, hartslagvariatie, stappen, slaap en trainingen uit Health Connect. " +
                                "GemberFit schrijft niets terug naar Health Connect.",
                        )
                    }
                    Card("Waar het heen gaat") {
                        Note(
                            "Alleen naar je eigen GemberFit-server, thuis of via Tailscale. " +
                                "Daar worden je trainingen uit berekend. Niemand anders krijgt de gegevens.",
                        )
                    }
                    OutlineButton("Sluiten") { finish() }
                }
            }
        }
    }
}
