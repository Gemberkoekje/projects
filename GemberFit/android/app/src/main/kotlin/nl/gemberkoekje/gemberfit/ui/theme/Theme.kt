package nl.gemberkoekje.gemberfit.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.ExperimentalTextApi
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.Font
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontVariation
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.em
import androidx.compose.ui.unit.sp
import nl.gemberkoekje.gemberfit.R

/** The colours of the mockups (docs/design/mockups/, mock/instellingen.html and mock/training.html). */
object Gf {
    val Screen = Color(0xFF111315)
    val Card = Color(0xFF1C1F22)
    val Border = Color(0xFF343A40)
    val NavBorder = Color(0xFF23272B)
    val Text = Color(0xFFF2F2F0)
    val Muted = Color(0xFFA3A8AE)
    val FieldLabel = Color(0xFFC9CDD2)
    val Placeholder = Color(0xFF6B7178)
    val Ginger = Color(0xFFF08A3C)
    val Ok = Color(0xFF4FC3B0)
    val Stop = Color(0xFFC9353A)

    /** The empty part of the readiness ring. */
    val Track = Color(0xFF2A2E32)

    /** The card after an unwell stop, and its safety box (`.card.alert`, `.safety`). */
    val AlertCard = Color(0xFF2A1517)
    val Safety = Color(0xFF3A1416)

    // The player (mock/training.html states 7-12, the design's TooMuch screen).

    /** The `.done` box, the adjust box on the stop screen and the summary's tick. */
    val CalmBox = Color(0xFF13262A)
    val CalmText = Color(0xFFD7F2EE)

    /** A chosen reason on the stop screen. */
    val Chosen = Color(0xFF2B1F15)

    /** The border of the summary's "makkelijker" tag. */
    val TagBorder = Color(0xFF5A3A20)

    // The explanations (mock/oefeningen.html).

    /** The "Let op" box (`.watch`). */
    val WatchBox = Color(0xFF2A2116)
    val WatchText = Color(0xFFF2E2D2)

    /** The › after a row that opens something (`.chev`). */
    val Chevron = Color(0xFF5C636A)

    /** The border of the "In je training" chip (`.chip.in`). */
    val ChipIn = Color(0xFF2B5A52)

    /** The `.dim` behind the pause sheet: #0B0C0E at 78%. */
    val Dim = Color(0xC70B0C0E)
    val White = Color(0xFFFFFFFF)
}

// Both fonts are variable: one file each, the weight picked by its axis.
@OptIn(ExperimentalTextApi::class)
private fun variable(resource: Int, weight: Int) =
    Font(resource, FontWeight(weight), variationSettings = FontVariation.Settings(FontVariation.weight(weight)))

val Inter = FontFamily(variable(R.font.inter, 400), variable(R.font.inter, 500), variable(R.font.inter, 600))
val SpaceGrotesk = FontFamily(
    variable(R.font.space_grotesk, 500),
    variable(R.font.space_grotesk, 600),
    variable(R.font.space_grotesk, 700),
)

/** The text styles of the mock, by what they are for. */
object GfText {
    val Title = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 28.sp, color = Gf.Text)
    val Label = TextStyle(fontFamily = Inter, fontSize = 12.sp, letterSpacing = 0.08.em, color = Gf.Muted)
    val FieldLabel = TextStyle(fontFamily = Inter, fontSize = 13.sp, color = Gf.FieldLabel)
    val Body = TextStyle(fontFamily = Inter, fontSize = 15.sp, color = Gf.Text)
    val Status = TextStyle(fontFamily = Inter, fontWeight = FontWeight.SemiBold, fontSize = 15.sp, lineHeight = 20.sp, color = Gf.Text)
    val Note = TextStyle(fontFamily = Inter, fontSize = 13.sp, lineHeight = 19.sp, color = Gf.Muted)
    val Check = TextStyle(fontFamily = Inter, fontSize = 14.sp, lineHeight = 19.sp, color = Gf.Text)
    val Button = TextStyle(fontFamily = Inter, fontWeight = FontWeight.SemiBold, fontSize = 16.sp)
    val OutlineButton = TextStyle(fontFamily = Inter, fontWeight = FontWeight.Medium, fontSize = 14.sp, color = Gf.Text)
    val Link = TextStyle(fontFamily = Inter, fontSize = 14.sp, color = Gf.Ginger)
    val Number = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 18.sp, color = Gf.Text)
    val Stepper = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 22.sp, color = Gf.Text)
    val Segment = TextStyle(fontFamily = Inter, fontWeight = FontWeight.SemiBold, fontSize = 15.sp)
    val Nav = TextStyle(fontFamily = Inter, fontSize = 12.sp)

    // Vandaag (mock/training.html).
    val Date = TextStyle(fontFamily = Inter, fontSize = 14.sp, color = Gf.Muted)
    val Brand = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 15.sp, letterSpacing = 0.02.em, color = Gf.Ginger)
    val Heading = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 26.sp, lineHeight = 28.6.sp, color = Gf.Text)
    val Subheading = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.SemiBold, fontSize = 22.sp, color = Gf.Text)
    val Paragraph = TextStyle(fontFamily = Inter, fontSize = 14.sp, lineHeight = 20.3.sp, color = Gf.FieldLabel)
    val Reason = TextStyle(fontFamily = Inter, fontSize = 14.sp, lineHeight = 18.9.sp, color = Gf.Text)
    val Line = TextStyle(fontFamily = Inter, fontSize = 14.sp, color = Gf.Text)

    // The player.
    val Where = TextStyle(fontFamily = Inter, fontSize = 12.sp, letterSpacing = 0.1.em, color = Gf.Ok)
    val Exercise = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 28.sp, lineHeight = 30.8.sp, color = Gf.Text)
    val Instruction = TextStyle(fontFamily = Inter, fontSize = 15.sp, lineHeight = 21.75.sp, color = Gf.FieldLabel)
    val Big = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 72.sp, lineHeight = 72.sp)
    val Round = TextStyle(fontFamily = Inter, fontSize = 26.sp, color = Gf.Text)
    val Unit = TextStyle(fontFamily = Inter, fontSize = 14.sp, color = Gf.Muted)
    val Was = TextStyle(fontFamily = Inter, fontSize = 13.sp, color = Gf.Ginger)
    val PlayerButton = TextStyle(fontFamily = Inter, fontWeight = FontWeight.Medium, fontSize = 15.sp)
    val StopButton = TextStyle(fontFamily = Inter, fontWeight = FontWeight.Bold, fontSize = 19.sp, color = Gf.White)
    val Tick = TextStyle(fontFamily = Inter, fontWeight = FontWeight.Bold, fontSize = 38.sp, color = Gf.Ok)
    val Tag = TextStyle(fontFamily = Inter, fontSize = 12.sp, color = Gf.Ginger)
    val CalmBox = TextStyle(fontFamily = Inter, fontSize = 14.sp, lineHeight = 20.3.sp, color = Gf.CalmText)

    // The explanations and the rest (mock/oefeningen.html).
    val StageExercise = Exercise.copy(fontSize = 26.sp, lineHeight = 28.6.sp)
    val Uitleg = TextStyle(fontFamily = Inter, fontSize = 13.sp, color = Gf.Ginger)
    val Watch = TextStyle(fontFamily = Inter, fontSize = 14.sp, lineHeight = 20.3.sp, color = Gf.WatchText)
    val RestTitle = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.SemiBold, fontSize = 20.sp, color = Gf.CalmText)
    val RestClock = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 56.sp, lineHeight = 56.sp, color = Gf.Ok)
    val Back = TextStyle(fontFamily = Inter, fontSize = 14.sp, color = Gf.Muted)

    // Oefeningen (mock/oefeningen.html states 6 and 7).
    val Group = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.SemiBold, fontSize = 17.sp, color = Gf.Text)
    val LibraryName = TextStyle(fontFamily = Inter, fontSize = 14.sp, lineHeight = 18.2.sp, color = Gf.Text)
    val LibraryWhere = TextStyle(fontFamily = Inter, fontSize = 12.sp, lineHeight = 15.6.sp, color = Gf.Muted)
    val Chip = TextStyle(fontFamily = Inter, fontSize = 12.sp)

    // The stop screen (TooMuch).
    val StopTitle = TextStyle(fontFamily = SpaceGrotesk, fontWeight = FontWeight.Bold, fontSize = 28.sp, lineHeight = 32.2.sp, color = Gf.Text)
    val StopIntro = TextStyle(fontFamily = Inter, fontSize = 15.sp, lineHeight = 21.sp, color = Gf.FieldLabel)
    val ReasonLabel = TextStyle(fontFamily = Inter, fontWeight = FontWeight.SemiBold, fontSize = 16.sp, color = Gf.Text)
    val ReasonEffect = TextStyle(fontFamily = Inter, fontSize = 13.sp, color = Gf.Muted)
    val StopBox = TextStyle(fontFamily = Inter, fontSize = 15.sp, lineHeight = 21.75.sp, color = Gf.Text)
}

@Composable
fun GemberFitTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = darkColorScheme(
            primary = Gf.Ginger,
            onPrimary = Gf.Screen,
            background = Gf.Screen,
            onBackground = Gf.Text,
            surface = Gf.Screen,
            onSurface = Gf.Text,
            surfaceVariant = Gf.Card,
            onSurfaceVariant = Gf.Muted,
            outline = Gf.Border,
            error = Gf.Stop,
        ),
        typography = Typography(bodyLarge = GfText.Body, bodyMedium = GfText.Body, labelLarge = GfText.OutlineButton),
        content = content,
    )
}
