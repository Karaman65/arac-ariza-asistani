package com.karaman.arizaasistani.ui

import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.karaman.arizaasistani.data.Urgency

/** Ekran başlığı. onBack verilirse solda geri düğmesi çıkar. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun AppTopBar(title: String, onBack: (() -> Unit)? = null) {
    TopAppBar(
        title = { Text(title, fontWeight = FontWeight.SemiBold) },
        navigationIcon = {
            if (onBack != null) {
                // İkon kütüphanesi eklememek için ok karakteri kullanılıyor.
                IconButton(onClick = onBack, modifier = Modifier.semantics { contentDescription = "Geri" }) {
                    Text("←", fontSize = 22.sp)
                }
            }
        },
    )
}

@Composable
fun UrgencyBadge(urgency: Urgency, modifier: Modifier = Modifier) {
    val style = urgencyStyle(urgency)
    Surface(
        color = style.container,
        contentColor = style.content,
        shape = RoundedCornerShape(50),
        modifier = modifier,
    ) {
        Text(
            urgency.title,
            style = MaterialTheme.typography.labelMedium,
            fontWeight = FontWeight.SemiBold,
            modifier = Modifier.padding(horizontal = 10.dp, vertical = 4.dp),
        )
    }
}

@Composable
fun SectionTitle(text: String) {
    Text(text, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
}

@Composable
fun HintText(text: String, modifier: Modifier = Modifier) {
    Text(
        text,
        style = MaterialTheme.typography.bodySmall,
        color = MaterialTheme.colorScheme.onSurfaceVariant,
        modifier = modifier,
    )
}

@Composable
fun Disclaimer() {
    HintText(
        "Bu uygulama kesin teşhis koymaz; olası nedenleri gösterir. Yalnızca okuma yapar, " +
            "arıza kodlarını silmez. Araç sürülürken kullanmayın.",
    )
}
