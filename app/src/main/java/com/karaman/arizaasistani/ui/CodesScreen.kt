package com.karaman.arizaasistani.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import com.karaman.arizaasistani.ObdSession
import com.karaman.arizaasistani.data.DtcInfo
import java.text.DateFormat
import java.util.Date
import kotlinx.coroutines.launch

@Composable
fun CodesScreen(
    session: ObdSession,
    onBack: () -> Unit,
    onOpenCode: (code: String, pending: Boolean) -> Unit,
) {
    val scope = rememberCoroutineScope()
    val stored = session.storedCodes
    val pending = session.pendingCodes

    Scaffold(topBar = { AppTopBar("Arıza kodları", onBack) }) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            SummaryCard(session)

            Button(
                enabled = session.connected && !session.busy,
                onClick = { scope.launch { session.readCodes() } },
                modifier = Modifier.fillMaxWidth(),
            ) { Text("Tekrar oku") }
            if (!session.connected) {
                HintText("Bağlantı yok. Tekrar okumak için bağlantı ekranına dön.")
            }

            if (stored.isEmpty() && pending.isEmpty()) {
                Card(modifier = Modifier.fillMaxWidth()) {
                    Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text("Arıza kodu bulunamadı", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
                        Text("Aracın kontrol ünitesi kayıtlı veya bekleyen bir arıza kodu bildirmedi.")
                    }
                }
            } else {
                CodeSection(
                    title = "Kayıtlı kodlar (${stored.size})",
                    hint = "Kontrol ünitesinin kesinleştirdiği arızalar. Genellikle motor arıza lambası yanar.",
                    codes = stored,
                    pending = false,
                    info = session::info,
                    onOpenCode = onOpenCode,
                )
                CodeSection(
                    title = "Bekleyen kodlar (${pending.size})",
                    hint = "Kontrol ünitesinin bir kez gördüğü ama henüz kesinleştirmediği sorunlar. Arıza lambası yanmamış olabilir.",
                    codes = pending,
                    pending = true,
                    info = session::info,
                    onOpenCode = onOpenCode,
                )
            }
            Disclaimer()
        }
    }
}

@Composable
private fun SummaryCard(session: ObdSession) {
    val colors = MaterialTheme.colorScheme
    Card(
        modifier = Modifier.fillMaxWidth(),
        colors = CardDefaults.cardColors(
            containerColor = if (session.isError) colors.errorContainer else colors.secondaryContainer,
        ),
    ) {
        Column(Modifier.padding(12.dp)) {
            Text(
                "${session.storedCodes.size} kayıtlı • ${session.pendingCodes.size} bekleyen",
                style = MaterialTheme.typography.titleMedium,
                fontWeight = FontWeight.Bold,
            )
            session.lastReadAt?.let {
                Text("Son okuma: ${DateFormat.getTimeInstance(DateFormat.MEDIUM).format(Date(it))}")
            }
            if (session.isError || session.busy) Text(session.status)
            if (session.busy) {
                Spacer(Modifier.padding(top = 8.dp))
                LinearProgressIndicator(modifier = Modifier.fillMaxWidth())
            }
        }
    }
}

@Composable
private fun CodeSection(
    title: String,
    hint: String,
    codes: List<String>,
    pending: Boolean,
    info: (String) -> DtcInfo?,
    onOpenCode: (String, Boolean) -> Unit,
) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        SectionTitle(title)
        HintText(hint)
        if (codes.isEmpty()) {
            Text("Kod yok.", color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
        // En acil olan üstte; bilgi tabanında olmayanlar en altta. Eşitlerde kontrol ünitesinin sırası korunur.
        codes.map { it to info(it) }
            .sortedByDescending { (_, i) -> i?.urgency?.ordinal ?: -1 }
            .forEach { (code, i) -> CodeRow(code, i) { onOpenCode(code, pending) } }
    }
}

@Composable
private fun CodeRow(code: String, info: DtcInfo?, onClick: () -> Unit) {
    Card(onClick = onClick, modifier = Modifier.fillMaxWidth()) {
        Row(
            verticalAlignment = Alignment.CenterVertically,
            modifier = Modifier.padding(horizontal = 12.dp, vertical = 10.dp),
        ) {
            Column(Modifier.weight(1f)) {
                Text(code, style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
                Text(
                    info?.title ?: "Bilgi tabanında yok",
                    style = MaterialTheme.typography.bodyMedium,
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis,
                )
                info?.let { HintText(it.system) }
            }
            Spacer(Modifier.width(8.dp))
            if (info != null) UrgencyBadge(info.urgency)
            Text("  ›", style = MaterialTheme.typography.titleLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
}
