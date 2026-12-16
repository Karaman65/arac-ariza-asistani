package com.karaman.arizaasistani.ui

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.graphics.Color
import com.karaman.arizaasistani.data.Urgency

private val LightColors = lightColorScheme(
    primary = Color(0xFF1F5FA8),
    onPrimary = Color.White,
    primaryContainer = Color(0xFFD5E3FF),
    onPrimaryContainer = Color(0xFF001B3C),
    secondaryContainer = Color(0xFFDCE3F0),
    onSecondaryContainer = Color(0xFF141C27),
)

private val DarkColors = darkColorScheme(
    primary = Color(0xFFA7C8FF),
    onPrimary = Color(0xFF003061),
    primaryContainer = Color(0xFF004788),
    onPrimaryContainer = Color(0xFFD5E3FF),
    secondaryContainer = Color(0xFF3C4758),
    onSecondaryContainer = Color(0xFFD8E3F8),
)

/** Aciliyet rengi. Dinamik tema yerine sabit renk: kırmızı/turuncu/yeşil anlamı korunsun. */
@Immutable
data class UrgencyStyle(val container: Color, val content: Color)

private val LightUrgency = mapOf(
    Urgency.LOW to UrgencyStyle(Color(0xFFD7F0D9), Color(0xFF0D3B14)),
    Urgency.MEDIUM to UrgencyStyle(Color(0xFFFFE3B3), Color(0xFF4A2C00)),
    Urgency.HIGH to UrgencyStyle(Color(0xFFFFDAD6), Color(0xFF690005)),
)

private val DarkUrgency = mapOf(
    Urgency.LOW to UrgencyStyle(Color(0xFF1E4D26), Color(0xFFC4ECC9)),
    Urgency.MEDIUM to UrgencyStyle(Color(0xFF5C3D00), Color(0xFFFFDDA6)),
    Urgency.HIGH to UrgencyStyle(Color(0xFF93000A), Color(0xFFFFDAD6)),
)

private val LocalUrgency = staticCompositionLocalOf { LightUrgency }

@Composable
fun AppTheme(content: @Composable () -> Unit) {
    val dark = isSystemInDarkTheme()
    CompositionLocalProvider(LocalUrgency provides if (dark) DarkUrgency else LightUrgency) {
        MaterialTheme(colorScheme = if (dark) DarkColors else LightColors, content = content)
    }
}

@Composable
fun urgencyStyle(urgency: Urgency): UrgencyStyle = LocalUrgency.current.getValue(urgency)
