package com.karaman.arizaasistani.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.karaman.arizaasistani.data.DtcInfo

@Composable
fun DetailScreen(
    code: String,
    info: DtcInfo?,
    pending: Boolean,
    /** null: bu sürümde 3D modül yok, düğme pasif kalır. */
    onOpen3D: ((partId: String) -> Unit)?,
    /** null: telefon AR'yi desteklemiyor, AR düğmesi görünmez. */
    onOpenAr: ((partId: String) -> Unit)?,
    onBack: () -> Unit,
) {
    Scaffold(topBar = { AppTopBar("Kod ayrıntısı", onBack) }) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Text(code, style = MaterialTheme.typography.headlineMedium, fontWeight = FontWeight.Bold)
                HintText(if (pending) "Bekleyen kod (henüz kesinleşmedi)" else "Kayıtlı kod")
            }

            if (info == null) {
                UnknownCode(code)
            } else {
                KnownCode(info, onOpen3D, onOpenAr)
            }
            Disclaimer()
        }
    }
}

@Composable
private fun KnownCode(info: DtcInfo, onOpen3D: ((String) -> Unit)?, onOpenAr: ((String) -> Unit)?) {
    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        Text(info.title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
        HintText("Sistem: ${info.system}")
    }

    val style = urgencyStyle(info.urgency)
    Card(
        modifier = Modifier.fillMaxWidth(),
        colors = CardDefaults.cardColors(containerColor = style.container, contentColor = style.content),
    ) {
        Column(Modifier.padding(12.dp)) {
            Text("Aciliyet: ${info.urgency.title}", style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
            Text(info.urgency.advice)
        }
    }

    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        SectionTitle("Ne anlama geliyor?")
        Text(info.description)
    }

    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
        SectionTitle("Olası nedenler")
        info.possibleCauses.forEach { Text("•  $it") }
        HintText("Bunlar en sık görülen nedenlerdir; hangisi olduğunu ancak kontrol ederek anlayabilirsin.")
    }

    Card(modifier = Modifier.fillMaxWidth()) {
        Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            SectionTitle("3D modelde")
            Text(
                buildAnnotatedString {
                    append("İlgili parça: ")
                    withStyle(SpanStyle(fontFamily = FontFamily.Monospace)) { append(info.partId) }
                },
            )
            HintText("3D model benzinli motorların ortak yapısını temsil eder. Parçanın tam konumu araca göre değişebilir.")
            OutlinedButton(
                onClick = { onOpen3D?.invoke(info.partId) },
                enabled = onOpen3D != null,
                modifier = Modifier.fillMaxWidth(),
            ) {
                Text(if (onOpen3D != null) "3D modelde göster" else "3D modelde göster (bu sürümde yok)")
            }
            if (onOpenAr != null) {
                OutlinedButton(onClick = { onOpenAr(info.partId) }, modifier = Modifier.fillMaxWidth()) {
                    Text("AR'de göster")
                }
            }
        }
    }

    if (!info.verified) {
        HintText("Bu bilgi henüz bir usta tarafından doğrulanmadı.")
    }
}

@Composable
private fun UnknownCode(code: String) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
            Text("Bu kod henüz uygulamanın bilgi tabanında yok.", fontWeight = FontWeight.SemiBold)
            if (code.startsWith("P1")) {
                Text("P1 ile başlayan kodlar üreticiye özeldir ve bu uygulamanın kapsamı dışındadır.")
            }
            HintText("Kodu aracın servis kılavuzunda veya bir ustaya danışarak araştırabilirsin.")
        }
    }
}
