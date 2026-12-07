package nl.gemberkoekje.gemberfit.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBars
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.material3.Icon
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import nl.gemberkoekje.gemberfit.ui.exercises.ExercisesScreen
import nl.gemberkoekje.gemberfit.ui.player.PlayerScreen
import nl.gemberkoekje.gemberfit.ui.player.PlayerViewModel
import nl.gemberkoekje.gemberfit.ui.settings.SettingsScreen
import nl.gemberkoekje.gemberfit.ui.settings.SettingsViewModel
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GfText
import nl.gemberkoekje.gemberfit.ui.today.TodayScreen

/** The four tabs of the mockups. Voortgang gets its screen in a later slice. */
enum class Tab(val label: String, val path: String) {
    Today("Vandaag", "M3 11l9-7 9 7v9a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1z"),
    Progress("Voortgang", "M3 20h18M6 16l4-5 4 3 5-7"),
    Exercises("Oefeningen", "M4 5h16M4 12h16M4 19h10"),
    Settings("Instellingen", "M15 12a3 3 0 1 1-6 0a3 3 0 1 1 6 0M12 2v3M12 19v3M2 12h3M19 12h3"),
    ;

    /** The mock's 24×24 stroke icon, 2 wide; Icon tints it. */
    val icon: ImageVector by lazy {
        ImageVector.Builder(name = label, defaultWidth = 22.dp, defaultHeight = 22.dp, viewportWidth = 24f, viewportHeight = 24f)
            .addPath(PathParser().parsePathString(path).toNodes(), stroke = SolidColor(Color.Black), strokeLineWidth = 2f)
            .build()
    }
}

@Composable
fun AppScreen(settings: SettingsViewModel = viewModel(), player: PlayerViewModel = viewModel()) {
    // The app opens on Instellingen until it is connected (mock: "Eerste start").
    var tab by rememberSaveable { mutableStateOf(if (settings.ui.value.connected) Tab.Today else Tab.Settings) }
    // A session takes the whole screen, without the tabs, until "Naar vandaag".
    val session by player.view.collectAsStateWithLifecycle()
    if (session != null) {
        PlayerScreen(player)
        return
    }
    Scaffold(containerColor = Gf.Screen, bottomBar = { BottomNav(tab) { tab = it } }) { padding ->
        Box(Modifier.padding(padding).fillMaxSize()) {
            when (tab) {
                Tab.Today -> TodayScreen(onStart = player::start)
                Tab.Exercises -> ExercisesScreen()
                Tab.Settings -> SettingsScreen(settings)
                Tab.Progress -> Placeholder(tab)
            }
        }
    }
}

@Composable
private fun BottomNav(selected: Tab, onSelect: (Tab) -> Unit) {
    Column(Modifier.background(Gf.Screen).windowInsetsPadding(WindowInsets.navigationBars)) {
        Box(Modifier.fillMaxWidth().height(1.dp).background(Gf.NavBorder))
        Row(
            modifier = Modifier.fillMaxWidth().padding(top = 8.dp, bottom = 18.dp),
            horizontalArrangement = Arrangement.SpaceAround,
        ) {
            for (tab in Tab.entries) {
                val color = if (tab == selected) Gf.Ginger else Gf.Muted
                Column(
                    modifier = Modifier.widthIn(min = 64.dp).clickable(role = Role.Tab) { onSelect(tab) }.padding(top = 6.dp),
                    horizontalAlignment = Alignment.CenterHorizontally,
                    verticalArrangement = Arrangement.spacedBy(2.dp),
                ) {
                    Icon(tab.icon, contentDescription = null, tint = color, modifier = Modifier.size(22.dp))
                    Text(tab.label, style = GfText.Nav, color = color)
                }
            }
        }
    }
}

@Composable
private fun Placeholder(tab: Tab) {
    Column(
        modifier = Modifier.fillMaxSize().padding(start = 20.dp, top = 20.dp, end = 20.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp),
    ) {
        Text(tab.label, style = GfText.Title)
        Card(tab.label) {
            Note("Komt in een volgende versie. De gegevens komen al binnen: zie Instellingen.")
        }
    }
}
