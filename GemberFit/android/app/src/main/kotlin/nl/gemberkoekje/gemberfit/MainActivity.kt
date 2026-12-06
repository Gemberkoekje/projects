package nl.gemberkoekje.gemberfit

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.lifecycleScope
import androidx.lifecycle.repeatOnLifecycle
import kotlinx.coroutines.launch
import nl.gemberkoekje.gemberfit.ui.AppScreen
import nl.gemberkoekje.gemberfit.ui.theme.GemberFitTheme

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        val graph = (application as GemberFitApp).graph
        // Catch-up and backfill only while the app is in view (D14).
        lifecycleScope.launch { repeatOnLifecycle(Lifecycle.State.STARTED) { graph.whileOpen() } }
        setContent { GemberFitTheme { AppScreen() } }
    }
}
