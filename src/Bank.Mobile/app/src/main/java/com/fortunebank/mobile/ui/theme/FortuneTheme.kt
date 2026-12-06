package com.fortunebank.mobile.ui.theme

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.*
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val FortuneNavy = Color(0xFF0B1220)
val FortuneNavyCard = Color(0xFF14213D)
val FortuneGold = Color(0xFFD97706)
val FortuneEmerald = Color(0xFF059669)
val FortuneRed = Color(0xFFDC2626)

private val LightColors = lightColorScheme(
    primary = FortuneNavy,
    onPrimary = Color.White,
    secondary = FortuneGold,
    onSecondary = Color.White,
    tertiary = FortuneEmerald,
    background = Color(0xFFF1F5F9),
    surface = Color.White,
    onSurface = Color(0xFF0F172A),
    error = FortuneRed
)

private val DarkColors = darkColorScheme(
    primary = Color(0xFF38BDF8),
    onPrimary = FortuneNavy,
    secondary = Color(0xFFF59E0B),
    onSecondary = FortuneNavy,
    tertiary = Color(0xFF10B981),
    background = Color(0xFF0B1120),
    surface = Color(0xFF111827),
    onSurface = Color(0xFFF8FAFC),
    error = Color(0xFFF87171)
)

@Composable
fun FortuneBankTheme(
    darkTheme: Boolean = isSystemInDarkTheme(),
    content: @Composable () -> Unit
) {
    MaterialTheme(
        colorScheme = if (darkTheme) DarkColors else LightColors,
        content = content
    )
}