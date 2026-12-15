package com.karaman.arizaasistani

import android.Manifest
import android.annotation.SuppressLint
import android.bluetooth.BluetoothDevice
import android.bluetooth.BluetoothManager
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import com.karaman.arizaasistani.data.DtcInfo
import com.karaman.arizaasistani.data.DtcRepository
import com.karaman.arizaasistani.data.Urgency
import com.karaman.arizaasistani.obd.transport.BluetoothTransport
import com.karaman.arizaasistani.obd.transport.TcpTransport
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {

    private lateinit var session: ObdSession

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val json = assets.open("dtc_tr.json").bufferedReader(Charsets.UTF_8).use { it.readText() }
        session = ObdSession(DtcRepository(json))
        setContent {
            MaterialTheme {
                Scaffold { padding ->
                    ObdScreen(
                        session = session,
                        loadPairedDevices = ::pairedDevices,
                        modifier = Modifier.padding(padding),
                    )
                }
            }
        }
    }

    override fun onDestroy() {
        session.closeQuietly()
        super.onDestroy()
    }

    @SuppressLint("MissingPermission")
    private fun pairedDevices(): List<BluetoothDevice> {
        val adapter = getSystemService(BluetoothManager::class.java)?.adapter ?: return emptyList()
        return adapter.bondedDevices?.toList().orEmpty()
    }
}

private enum class ConnectionMode { EMULATOR, BLUETOOTH }

@SuppressLint("MissingPermission")
private fun BluetoothDevice.displayName(): String = "${name ?: "İsimsiz cihaz"} ($address)"

@Composable
private fun ObdScreen(
    session: ObdSession,
    loadPairedDevices: () -> List<BluetoothDevice>,
    modifier: Modifier = Modifier,
) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()

    var mode by rememberSaveable { mutableStateOf(ConnectionMode.EMULATOR) }
    var host by rememberSaveable { mutableStateOf("192.168.1.") }
    var port by rememberSaveable { mutableStateOf("35000") }
    var devices by remember { mutableStateOf<List<BluetoothDevice>>(emptyList()) }
    var selectedDevice by remember { mutableStateOf<BluetoothDevice?>(null) }
    var showLog by rememberSaveable { mutableStateOf(false) }

    val permissionLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { granted ->
        if (granted) devices = loadPairedDevices()
        else session.setMessage("Bluetooth izni verilmedi. Ayarlardan izin verebilirsin.")
    }

    fun requestDevices() {
        val needsPermission = Build.VERSION.SDK_INT >= Build.VERSION_CODES.S &&
            ContextCompat.checkSelfPermission(context, Manifest.permission.BLUETOOTH_CONNECT) !=
            PackageManager.PERMISSION_GRANTED
        if (needsPermission) {
            permissionLauncher.launch(Manifest.permission.BLUETOOTH_CONNECT)
        } else {
            devices = loadPairedDevices()
            if (devices.isEmpty()) {
                session.setMessage("Eşleşmiş cihaz yok. Önce telefonun Bluetooth ayarlarından adaptörü eşleştir.")
            }
        }
    }

    Column(
        modifier = modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Text("OBD Prototip", style = MaterialTheme.typography.headlineSmall, fontWeight = FontWeight.Bold)

        Card(
            modifier = Modifier.fillMaxWidth(),
            colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.secondaryContainer),
        ) {
            Text(session.status, modifier = Modifier.padding(12.dp))
        }

        Text("Bağlantı türü", fontWeight = FontWeight.SemiBold)
        ModeOption("Emülatör (bilgisayar, Wi-Fi)", mode == ConnectionMode.EMULATOR) {
            mode = ConnectionMode.EMULATOR
        }
        ModeOption("Bluetooth adaptör (araç)", mode == ConnectionMode.BLUETOOTH) {
            mode = ConnectionMode.BLUETOOTH
        }

        when (mode) {
            ConnectionMode.EMULATOR -> Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                OutlinedTextField(
                    value = host,
                    onValueChange = { host = it.trim() },
                    label = { Text("Bilgisayarın IP adresi") },
                    singleLine = true,
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri),
                    modifier = Modifier.weight(2f),
                )
                OutlinedTextField(
                    value = port,
                    onValueChange = { port = it.filter(Char::isDigit) },
                    label = { Text("Port") },
                    singleLine = true,
                    keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                    modifier = Modifier.weight(1f),
                )
            }

            ConnectionMode.BLUETOOTH -> Column {
                OutlinedButton(onClick = ::requestDevices, enabled = !session.busy) {
                    Text("Eşleşmiş cihazları listele")
                }
                devices.forEach { device ->
                    ModeOption(device.displayName(), selectedDevice?.address == device.address) {
                        selectedDevice = device
                    }
                }
            }
        }

        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(
                enabled = !session.busy,
                onClick = {
                    val transport = when (mode) {
                        ConnectionMode.EMULATOR -> {
                            val p = port.toIntOrNull()
                            if (host.isBlank() || p == null) {
                                session.setMessage("IP adresi ve port gir.")
                                return@Button
                            }
                            TcpTransport(host, p)
                        }

                        ConnectionMode.BLUETOOTH -> {
                            val device = selectedDevice
                            if (device == null) {
                                session.setMessage("Önce listeden adaptörü seç.")
                                return@Button
                            }
                            BluetoothTransport(device)
                        }
                    }
                    scope.launch { session.connect(transport) }
                },
            ) { Text("Bağlan") }

            Button(
                enabled = session.connected && !session.busy,
                onClick = { scope.launch { session.readCodes() } },
            ) { Text("Kodları oku") }

            OutlinedButton(
                enabled = session.connected && !session.busy,
                onClick = { scope.launch { session.disconnect() } },
            ) { Text("Kes") }
        }

        if (session.hasRead) {
            HorizontalDivider()
            CodeSection("Kayıtlı arıza kodları", session.storedCodes, session::info)
            CodeSection("Bekleyen arıza kodları", session.pendingCodes, session::info)
        }

        HorizontalDivider()
        TextButton(onClick = { showLog = !showLog }) {
            Text(if (showLog) "Ham iletişim günlüğünü gizle" else "Ham iletişim günlüğünü göster (${session.log.size})")
        }
        if (showLog) {
            Card(modifier = Modifier.fillMaxWidth()) {
                Text(
                    text = session.log.takeLast(120).joinToString("\n"),
                    fontFamily = FontFamily.Monospace,
                    fontSize = 12.sp,
                    modifier = Modifier.padding(8.dp),
                )
            }
        }

        Text(
            "Bu uygulama kesin teşhis koymaz; olası nedenleri gösterir. Yalnızca okuma yapar, " +
                "arıza kodlarını silmez. Araç sürülürken kullanmayın.",
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
    }
}

@Composable
private fun ModeOption(text: String, selected: Boolean, onSelect: () -> Unit) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        modifier = Modifier
            .fillMaxWidth()
            .selectable(selected = selected, onClick = onSelect),
    ) {
        RadioButton(selected = selected, onClick = onSelect)
        Spacer(Modifier.width(4.dp))
        Text(text)
    }
}

@Composable
private fun CodeSection(title: String, codes: List<String>, info: (String) -> DtcInfo?) {
    Text(title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.SemiBold)
    if (codes.isEmpty()) {
        Text("Kod yok.", color = MaterialTheme.colorScheme.onSurfaceVariant)
    } else {
        codes.forEach { DtcCard(it, info(it)) }
    }
}

@Composable
private fun DtcCard(code: String, info: DtcInfo?) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(Modifier.padding(12.dp)) {
            Text(code, style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
            if (info == null) {
                Text("Bu kod henüz tabloda yok. assets/dtc_tr.json dosyasına eklenebilir.")
                return@Column
            }
            Text(info.title, style = MaterialTheme.typography.titleSmall)
            Text(
                "Sistem: ${info.system} • 3D parça: ${info.partId}",
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Spacer(Modifier.height(8.dp))
            Text(info.description)
            Spacer(Modifier.height(8.dp))
            Text("Olası nedenler:", fontWeight = FontWeight.SemiBold)
            info.possibleCauses.forEach { Text("• $it") }
            Spacer(Modifier.height(8.dp))
            Text(
                "Aciliyet: ${info.urgency.label}",
                fontWeight = FontWeight.SemiBold,
                color = if (info.urgency == Urgency.HIGH) MaterialTheme.colorScheme.error
                else MaterialTheme.colorScheme.onSurface,
            )
            if (!info.verified) {
                Text(
                    "Bu bilgi henüz bir usta tarafından doğrulanmadı.",
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
            }
        }
    }
}
