package uz.wunderkind.callrec

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.BasicTextField
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** iOS-like building blocks (approved design: «Klassik iOS», variant A). */
object Ios {
    val bg = Color(0xFFF2F2F7)
    val card = Color.White
    val blue = Color(0xFF007AFF)
    val green = Color(0xFF34C759)
    val red = Color(0xFFFF3B30)
    val orange = Color(0xFFFF9500)
    val gray = Color(0xFF8E8E93)
    val gray2 = Color(0xFFC7C7CC)
    val sep = Color(0xFFE5E5EA)
    val label2 = Color(0xFF3C3C43)
}

@Composable
fun LargeTitle(text: String) = Text(
    text, fontSize = 32.sp, fontWeight = FontWeight.Bold, color = Color.Black,
    modifier = Modifier.padding(start = 20.dp, top = 12.dp, bottom = 8.dp),
)

@Composable
fun SectionHeader(text: String) = Text(
    text.uppercase(), fontSize = 12.sp, color = Ios.gray,
    modifier = Modifier.padding(start = 32.dp, top = 18.dp, bottom = 6.dp),
)

@Composable
fun SectionFooter(text: String) = Text(
    text, fontSize = 12.sp, color = Ios.gray, lineHeight = 16.sp,
    modifier = Modifier.padding(start = 32.dp, end = 32.dp, top = 6.dp),
)

/** Inset grouped list. Rows are separated by hairlines. */
@Composable
fun Group(content: @Composable () -> Unit) = Column(
    Modifier.padding(horizontal = 16.dp).fillMaxWidth().clip(RoundedCornerShape(12.dp)).background(Ios.card),
) { content() }

@Composable
fun Sep(indent: Int = 16) = Box(Modifier.padding(start = indent.dp).fillMaxWidth().height(0.5.dp).background(Ios.sep))

@Composable
fun Row1(
    title: String,
    subtitle: String? = null,
    value: String? = null,
    valueColor: Color = Ios.gray,
    titleColor: Color = Color.Black,
    chevron: Boolean = false,
    leading: (@Composable () -> Unit)? = null,
    trailing: (@Composable RowScope.() -> Unit)? = null,
    onClick: (() -> Unit)? = null,
) {
    Row(
        Modifier.fillMaxWidth().let { if (onClick != null) it.clickable(onClick = onClick) else it }
            .padding(horizontal = 16.dp, vertical = 11.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        if (leading != null) { leading(); Box(Modifier.width(12.dp)) }
        Column(Modifier.weight(1f)) {
            Text(title, fontSize = 16.sp, color = titleColor)
            if (subtitle != null) Text(subtitle, fontSize = 13.sp, color = Ios.gray)
        }
        if (value != null) Text(value, fontSize = 15.sp, color = valueColor)
        trailing?.invoke(this)
        if (chevron) Text("  ›", fontSize = 20.sp, color = Ios.gray2)
    }
}

@Composable
fun ToggleRow(title: String, subtitle: String? = null, checked: Boolean, onChange: (Boolean) -> Unit) =
    Row1(title, subtitle, trailing = {
        Switch(
            checked = checked, onCheckedChange = onChange,
            colors = SwitchDefaults.colors(checkedTrackColor = Ios.green, checkedThumbColor = Color.White),
        )
    })

@Composable
fun StatusDot(ok: Boolean) = Box(Modifier.size(10.dp).clip(CircleShape).background(if (ok) Ios.green else Ios.orange))

/** Round direction badge: ↗ outgoing (blue), ↙ incoming (green), ↙ missed (red). */
@Composable
fun DirectionBadge(direction: String) {
    val c = when (direction) { "missed" -> Ios.red; "in" -> Ios.green; else -> Ios.blue }
    Box(Modifier.size(36.dp).clip(CircleShape).background(c.copy(alpha = 0.12f)), contentAlignment = Alignment.Center) {
        Text(if (direction == "out") "↗" else "↙", color = c, fontSize = 18.sp, fontWeight = FontWeight.Bold)
    }
}

@Composable
fun Segmented(options: List<String>, selected: Int, onSelect: (Int) -> Unit) {
    Row(
        Modifier.padding(horizontal = 16.dp).fillMaxWidth().clip(RoundedCornerShape(9.dp))
            .background(Color(0xFFE3E3E8)).padding(2.dp),
    ) {
        options.forEachIndexed { i, o ->
            Box(
                Modifier.weight(1f).clip(RoundedCornerShape(7.dp))
                    .background(if (i == selected) Color.White else Color.Transparent)
                    .clickable { onSelect(i) }.padding(vertical = 7.dp),
                contentAlignment = Alignment.Center,
            ) { Text(o, fontSize = 13.sp, fontWeight = if (i == selected) FontWeight.SemiBold else FontWeight.Normal) }
        }
    }
}

@Composable
fun FilledButton(text: String, enabled: Boolean = true, color: Color = Ios.blue, onClick: () -> Unit) {
    Box(
        Modifier.padding(horizontal = 16.dp).fillMaxWidth().clip(RoundedCornerShape(12.dp))
            .background(if (enabled) color else Ios.gray2)
            .let { if (enabled) it.clickable(onClick = onClick) else it }.padding(vertical = 14.dp),
        contentAlignment = Alignment.Center,
    ) { Text(text, color = Color.White, fontSize = 17.sp, fontWeight = FontWeight.SemiBold) }
}

@Composable
fun FieldRow(
    placeholder: String,
    value: String,
    onChange: (String) -> Unit,
    password: Boolean = false,
    keyboard: KeyboardType = KeyboardType.Text,
    singleLine: Boolean = true,
    minHeight: Int = 0,
) {
    Box(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 12.dp).let { if (minHeight > 0) it.height(minHeight.dp) else it }) {
        if (value.isEmpty()) Text(placeholder, fontSize = 16.sp, color = Ios.gray2)
        BasicTextField(
            value = value, onValueChange = onChange, singleLine = singleLine,
            textStyle = TextStyle(fontSize = 16.sp, color = Color.Black),
            visualTransformation = if (password) PasswordVisualTransformation() else VisualTransformation.None,
            keyboardOptions = KeyboardOptions(keyboardType = if (password) KeyboardType.Password else keyboard),
            modifier = Modifier.fillMaxWidth(),
        )
    }
}

@Composable
fun Chip(text: String, color: Color) = Text(
    text, fontSize = 12.sp, color = color, fontWeight = FontWeight.SemiBold,
    modifier = Modifier.clip(RoundedCornerShape(50)).background(color.copy(alpha = 0.12f)).padding(horizontal = 8.dp, vertical = 2.dp),
)

@Suppress("unused")
val Spaced = Arrangement.spacedBy(8.dp)

@Suppress("unused")
fun Modifier.hairline() = border(0.5.dp, Ios.sep, RoundedCornerShape(12.dp))
