package nl.gemberkoekje.gemberfit.ui

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicSecureTextField
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.input.InputTransformation
import androidx.compose.foundation.text.input.TextFieldDecorator
import androidx.compose.foundation.text.input.TextFieldLineLimits
import androidx.compose.foundation.text.input.TextFieldState
import androidx.compose.foundation.text.input.maxLengthReject
import androidx.compose.foundation.text.input.then
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.LinkAnnotation
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.TextLinkStyles
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.withLink
import androidx.compose.ui.unit.dp
import nl.gemberkoekje.gemberfit.ui.theme.Gf
import nl.gemberkoekje.gemberfit.ui.theme.GfText

// The building blocks of the Instellingen mock (mock/instellingen.html), one per CSS class there.

@Composable
fun Card(label: String, content: @Composable ColumnScope.() -> Unit) {
    Column(
        modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(20.dp)).background(Gf.Card).padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(10.dp),
    ) {
        Text(label.uppercase(), style = GfText.Label)
        content()
    }
}

/** A field's label with its input, closer together than the card's other lines (mock: margin −4px). */
@Composable
fun Field(label: String, input: @Composable () -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text(label, style = GfText.FieldLabel)
        input()
    }
}

private val InputShape = RoundedCornerShape(12.dp)

private fun Modifier.inputBox(): Modifier =
    height(48.dp).clip(InputShape).background(Gf.Screen).border(1.dp, Gf.Border, InputShape)

/** The mock's `.input`: a placeholder in grey while empty, centred text for numbers. */
private fun decorator(state: TextFieldState, placeholder: String, textStyle: TextStyle) = TextFieldDecorator { field ->
    val center = textStyle.textAlign == TextAlign.Center
    Box(
        modifier = Modifier.padding(horizontal = if (center) 4.dp else 14.dp),
        contentAlignment = if (center) Alignment.Center else Alignment.CenterStart,
    ) {
        if (state.text.isEmpty()) Text(placeholder, style = textStyle.copy(color = Gf.Placeholder))
        field()
    }
}

@Composable
fun Input(
    state: TextFieldState,
    modifier: Modifier = Modifier,
    placeholder: String = "",
    textStyle: TextStyle = GfText.Body,
    keyboardOptions: KeyboardOptions = KeyboardOptions.Default,
    inputTransformation: InputTransformation? = null,
) {
    BasicTextField(
        state = state,
        lineLimits = TextFieldLineLimits.SingleLine,
        textStyle = textStyle,
        cursorBrush = SolidColor(Gf.Ginger),
        keyboardOptions = keyboardOptions,
        inputTransformation = inputTransformation,
        modifier = modifier.inputBox(),
        decorator = decorator(state, placeholder, textStyle),
    )
}

/** An [Input] that shows dots, for the device token. */
@Composable
fun SecretInput(state: TextFieldState, placeholder: String) {
    BasicSecureTextField(
        state = state,
        textStyle = GfText.Body,
        cursorBrush = SolidColor(Gf.Ginger),
        modifier = Modifier.fillMaxWidth().inputBox(),
        decorator = decorator(state, placeholder, GfText.Body),
    )
}

/** Up to three digits, for ages and heart rates. */
val ThreeDigits: InputTransformation = InputTransformation.maxLengthReject(3).then {
    if (!asCharSequence().all(Char::isDigit)) revertAllChanges()
}

@Composable
fun PrimaryButton(text: String, enabled: Boolean = true, onClick: () -> Unit) {
    Box(
        modifier = Modifier
            .fillMaxWidth()
            .height(52.dp)
            .clip(RoundedCornerShape(14.dp))
            .background(if (enabled) Gf.Ginger else Gf.Border)
            .clickable(enabled = enabled, role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text(text, style = GfText.Button, color = if (enabled) Gf.Screen else Gf.Muted)
    }
}

@Composable
fun OutlineButton(text: String, enabled: Boolean = true, onClick: () -> Unit) {
    Box(
        modifier = Modifier
            .fillMaxWidth()
            .height(44.dp)
            .clip(RoundedCornerShape(12.dp))
            .border(1.dp, Gf.Border, RoundedCornerShape(12.dp))
            .clickable(enabled = enabled, role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text(text, style = GfText.OutlineButton, color = if (enabled) Gf.Text else Gf.Muted)
    }
}

/** A coloured dot and a sentence: the state of something. */
@Composable
fun Status(dot: Color, text: String) {
    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        Text("●", style = GfText.Status, color = dot)
        Text(text, style = GfText.Status)
    }
}

@Composable
fun Check(ok: Boolean, text: String) {
    Row(horizontalArrangement = Arrangement.spacedBy(10.dp)) {
        Text(if (ok) "✓" else "○", style = GfText.Check, color = if (ok) Gf.Ok else Gf.Muted)
        Text(text, style = GfText.Check, color = if (ok) Gf.Text else Gf.Muted)
    }
}

@Composable
fun Note(text: String, color: Color = Gf.Muted) {
    Text(text, style = GfText.Note, color = color)
}

/** A note that ends in a link, like "Berekend uit je leeftijd. Zelf invullen". */
@Composable
fun NoteWithLink(text: String, link: String, onClick: () -> Unit) {
    val annotated: AnnotatedString = buildAnnotatedString {
        append(text)
        append(" ")
        withLink(LinkAnnotation.Clickable("link", TextLinkStyles(SpanStyle(color = Gf.Ginger))) { onClick() }) {
            append(link)
        }
    }
    Text(annotated, style = GfText.Note)
}

@Composable
fun Link(text: String, onClick: () -> Unit) {
    Text(
        text,
        style = GfText.Link,
        textAlign = TextAlign.Center,
        modifier = Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = onClick).padding(vertical = 4.dp),
    )
}

/** A line with a name on the left and its value or control on the right. */
@Composable
fun SettingRow(label: String, trailing: @Composable () -> Unit) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(label, style = GfText.Body, modifier = Modifier.weight(1f).padding(end = 12.dp))
        trailing()
    }
}

/** A line with a name and a switch (mock: `.switch`); the whole line switches it. */
@Composable
fun ToggleRow(label: String, on: Boolean, onChange: (Boolean) -> Unit) {
    Row(
        modifier = Modifier.fillMaxWidth().toggleable(value = on, role = Role.Switch, onValueChange = onChange),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(label, style = GfText.Body, modifier = Modifier.weight(1f).padding(end = 12.dp))
        Box(
            modifier = Modifier.size(52.dp, 32.dp).clip(RoundedCornerShape(16.dp)).background(if (on) Gf.Ginger else Gf.Border),
            contentAlignment = Alignment.CenterStart,
        ) {
            Box(
                Modifier
                    .padding(start = if (on) 24.dp else 4.dp)
                    .size(24.dp)
                    .clip(CircleShape)
                    .background(if (on) Gf.Screen else Gf.Muted),
            )
        }
    }
}

@Composable
fun Stepper(value: Int, onMinus: () -> Unit, onPlus: () -> Unit, canMinus: Boolean, canPlus: Boolean) {
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
        StepperButton("−", canMinus, onMinus)
        Text(value.toString(), style = GfText.Stepper, textAlign = TextAlign.Center, modifier = Modifier.width(36.dp))
        StepperButton("+", canPlus, onPlus)
    }
}

@Composable
private fun StepperButton(text: String, enabled: Boolean, onClick: () -> Unit) {
    Box(
        modifier = Modifier
            .size(44.dp)
            .clip(RoundedCornerShape(12.dp))
            .border(1.dp, Gf.Border, RoundedCornerShape(12.dp))
            .clickable(enabled = enabled, role = Role.Button, onClick = onClick),
        contentAlignment = Alignment.Center,
    ) {
        Text(text, style = GfText.Stepper.copy(fontFamily = GfText.Body.fontFamily), color = if (enabled) Gf.Text else Gf.Border)
    }
}

/** Segmented choice: the chosen one is ginger. */
@Composable
fun <T> Segmented(options: List<Pair<T, String>>, selected: T, onSelect: (T) -> Unit) {
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
        for ((value, label) in options) {
            val on = value == selected
            Box(
                modifier = Modifier
                    .weight(1f)
                    .height(44.dp)
                    .clip(RoundedCornerShape(12.dp))
                    .background(if (on) Gf.Ginger else Color.Transparent)
                    .border(1.dp, if (on) Gf.Ginger else Gf.Border, RoundedCornerShape(12.dp))
                    .clickable(role = Role.RadioButton) { onSelect(value) },
                contentAlignment = Alignment.Center,
            ) {
                Text(label, style = GfText.Segment, color = if (on) Gf.Screen else Gf.Text)
            }
        }
    }
}
