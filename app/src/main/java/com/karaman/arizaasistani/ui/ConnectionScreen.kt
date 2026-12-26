package com.karaman.arizaasistani.ui

import android.Manifest
import android.annotation.SuppressLint
import android.bluetooth.BluetoothDevice
import android.content.pm.PackageManager
import android.os.Build
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import com.karaman.arizaasistani.ObdSession
import com.karaman.arizaasistani.obd.transport.BluetoothTransport
import com.karaman.arizaasistani.obd.transport.TcpTransport
import kotlinx.coroutines.launch

@SuppressLint("MissingPermission")
private fun BluetoothDevice.displayName(): String = name ?: "İsimsiz cihaz"

@Composable
fun ConnectionScreen(
    session: ObdSession,
    prefs: ConnectionPrefs,
    loadPairedDevices: () -> List<BluetoothDevice>,
    onCodesRead: () -> Unit,
    /** null: bu sürümde 3D modül yok, oyun düğmesi görünmez. */
    onOpenGame: (() -> Unit)?,
    /** null: telefon AR'yi desteklemiyor, AR düğmesi görünmez. */
    onOpenAr: (() -> Unit)?,
) {
    val context = LocalContext.current
    val scope = rememberCoroutineScope()

    var mode by rememberSaveable { mutableStateOf(prefs.mode) }
    var host by rememberSaveable { mutableStateOf(prefs.host) }
    var port by rememberSaveable { mutableStateOf(prefs.port) }
    var devices by remember { mutableStateOf<List<BluetoothDevice>>(emptyList()) }
    var selectedAddress by rememberSaveable { mutableStateOf(prefs.bluetoothAddress) }
    var showLog by rememberSaveable { mutableStateOf(false) }

    fun hasBluetoothPermission() = Build.VERSION.SDK_INT < Build.VERSION_CODES.S ||
        ContextCompat.checkSelfPermission(context, Manifest.permission.BLUETOOTH_CONNECT) ==
        PackageManager.PERMISSION_GRANTED

    fun refreshDevices() {
        devices = loadPairedDevices()
        if (devices.isEmpty()) {
            session.setMessage("Eşleşmiş cihaz yok. Önce telefonun Bluetooth ayarlarından adaptörü eşleştir.")
        }
    }

    val permissionLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.RequestPermission()
    ) { granted ->
        if (granted) refreshDevices()
        else session.setMessage("Bluetooth izni verilmedi. Ayarlardan izin verebilirsin.")
    }

    // Bluetooth seçiliyse ve izin zaten varsa listeyi kendiliğinden doldur.
    LaunchedEffect(mode) {
        if (mode == ConnectionMode.BLUETOOTH && hasBluetoothPermission()) devices = loadPairedDevices()
    }

    fun connect() {
        val transport = when (mode) {
            ConnectionMode.EMULATOR -> {
                val p = port.toIntOrNull()
                if (host.isBlank() || p == null || p !in 1..65535) {
                    session.setMessage("Geçerli bir IP adresi ve port gir.")
                    return
                }
                prefs.host = host
                prefs.port = port
                TcpTransport(host, p)
            }

            ConnectionMode.BLUETOOTH -> {
                val device = devices.firstOrNull { it.address == selectedAddress }
                if (device == null) {
                    session.setMessage("Önce listeden adaptörü seç.")
                    return
                }
                prefs.bluetoothAddress = device.address
                BluetoothTransport(device)
            }
        }
        prefs.mode = mode
        scope.launch { session.connect(transport) }
    }

    Scaffold(topBar = { AppTopBar("Araç Arıza Asistanı") }) { padding ->
        Column(
            modifier = Modifier
                .padding(padding)
                .fillMaxSize()
                .verticalScroll(rememberScrollState())
                .padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            StatusCard(session)

            SectionTitle("Bağlantı türü")
            Column(Modifier.selectableGroup()) {
                RadioRow(
                    title = "Bluetooth adaptör",
                    subtitle = "Araçtaki ELM327 adaptörü (ör. V-LINK)",
                    selected = mode == ConnectionMode.BLUETOOTH,
                    enabled = !session.connected,
                ) { mode = ConnectionMode.BLUETOOTH }
                RadioRow(
                    title = "Emülatör (test)",
                    subtitle = "Bilgisayardaki ELM327 emülatörü, TCP ile",
                    selected = mode == ConnectionMode.EMULATOR,
                    enabled = !session.connected,
                ) { mode = ConnectionMode.EMULATOR }
            }

            if (!session.connected) {
                when (mode) {
                    ConnectionMode.EMULATOR -> EmulatorFields(
                        host = host,
                        port = port,
                        onHost = { host = it },
                        onPort = { port = it },
                    )

                    ConnectionMode.BLUETOOTH -> Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        if (devices.isEmpty()) {
                            HintText("Adaptör önce telefonun Bluetooth ayarlarından eşleştirilmeli (PIN genelde 1234 veya 0000).")
                        }
                        Column(Modifier.selectableGroup()) {
                            devices.forEach { device ->
                                RadioRow(
                                    title = device.displayName(),
                                    subtitle = device.address,
                                    selected = device.address == selectedAddress,
                                ) { selectedAddress = device.address }
                            }
                        }
                        OutlinedButton(
                            enabled = !session.busy,
                            onClick = {
                                if (hasBluetoothPermission()) refreshDevices()
                                else permissionLauncher.launch(Manifest.permission.BLUETOOTH_CONNECT)
                            },
                        ) { Text(if (devices.isEmpty()) "Eşleşmiş cihazları listele" else "Listeyi yenile") }
                    }
                }
            }

            if (session.connected) {
                Button(
                    enabled = !session.busy,
                    onClick = { scope.launch { if (session.readCodes()) onCodesRead() } },
                    modifier = Modifier.fillMaxWidth(),
                ) { Text("Arıza kodlarını oku") }
                OutlinedButton(
                    enabled = !session.busy,
                    onClick = { scope.launch { session.disconnect() } },
                    modifier = Modifier.fillMaxWidth(),
                ) { Text("Bağlantıyı kes") }
            } else {
                Button(
                    enabled = !session.busy,
                    onClick = ::connect,
                    modifier = Modifier.fillMaxWidth(),
                ) { Text("Bağlan") }
            }

            if (session.hasRead) {
                TextButton(onClick = onCodesRead, modifier = Modifier.fillMaxWidth()) {
                    Text("Son okunan kodları göster")
                }
            }

            HintText("Kodları araç park hâlindeyken, kontak açıkken oku.")

            if (onOpenGame != null) {
                HorizontalDivider()
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    OutlinedButton(onClick = onOpenGame, modifier = Modifier.fillMaxWidth()) {
                        Text("Arızayı bul (eğitim modu)")
                    }
                    HintText("Araç gerekmez: kod verilir, parçayı 3D modelde bulursun.")
                }
            }
            if (onOpenAr != null) {
                Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                    OutlinedButton(onClick = onOpenAr, modifier = Modifier.fillMaxWidth()) {
                        Text("Arabayı AR'de gör")
                    }
                    HintText("Araç gerekmez: arabayı masana koyarsın.")
                    ArCoreNotice()
                }
            }

            HorizontalDivider()
            TextButton(onClick = { showLog = !showLog }) {
                Text(if (showLog) "Ham iletişim günlüğünü gizle" else "Ham iletişim günlüğünü göster (${session.log.size})")
            }
            if (showLog) {
                Card(modifier = Modifier.fillMaxWidth()) {
                    Text(
                        text = session.log.takeLast(120).joinToString("\n").ifEmpty { "(boş)" },
                        fontFamily = FontFamily.Monospace,
                        fontSize = 12.sp,
                        modifier = Modifier.padding(8.dp),
                    )
                }
            }
            Disclaimer()
        }
    }
}

@Composable
private fun StatusCard(session: ObdSession) {
    val colors = MaterialTheme.colorScheme
    val (container, content) = when {
        session.isError -> colors.errorContainer to colors.onErrorContainer
        session.connected -> colors.primaryContainer to colors.onPrimaryContainer
        else -> colors.secondaryContainer to colors.onSecondaryContainer
    }
    Card(
        modifier = Modifier.fillMaxWidth(),
        colors = CardDefaults.cardColors(containerColor = container, contentColor = content),
    ) {
        Column(Modifier.padding(12.dp)) {
            val headline = when {
                session.busy -> "Lütfen bekle"
                session.isError -> "Sorun var"
                session.connected -> "Bağlı"
                else -> "Bağlı değil"
            }
            Text(headline, style = MaterialTheme.typography.labelLarge, fontWeight = FontWeight.Bold)
            if (session.status != headline) {
                Text(session.status, style = MaterialTheme.typography.bodyMedium)
            }
            if (session.busy) {
                Spacer(Modifier.padding(top = 8.dp))
                LinearProgressIndicator(modifier = Modifier.fillMaxWidth())
            }
        }
    }
}

@Composable
private fun EmulatorFields(
    host: String,
    port: String,
    onHost: (String) -> Unit,
    onPort: (String) -> Unit,
) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedTextField(
                value = host,
                onValueChange = { onHost(it.trim()) },
                label = { Text("Bilgisayarın IP adresi") },
                singleLine = true,
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Uri),
                modifier = Modifier.weight(2f),
            )
            OutlinedTextField(
                value = port,
                onValueChange = { onPort(it.filter(Char::isDigit).take(5)) },
                label = { Text("Port") },
                singleLine = true,
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Number),
                modifier = Modifier.weight(1f),
            )
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedButton(onClick = { onHost(ConnectionPrefs.USB_HOST) }) { Text("USB kablosu") }
            OutlinedButton(onClick = { onHost(ConnectionPrefs.AVD_HOST) }) { Text("Sanal telefon") }
        }
        HintText(
            "USB kablosu: bilgisayarda \"adb reverse tcp:35000 tcp:35000\" çalıştırılmış olmalı. " +
                "Sanal telefon: Android Studio emülatörü. Aynı Wi-Fi ağı: bilgisayarın yerel IP adresini yaz.",
        )
    }
}

@Composable
private fun RadioRow(
    title: String,
    subtitle: String?,
    selected: Boolean,
    enabled: Boolean = true,
    onSelect: () -> Unit,
) {
    Row(
        verticalAlignment = Alignment.CenterVertically,
        modifier = Modifier
            .fillMaxWidth()
            .selectable(selected = selected, enabled = enabled, role = Role.RadioButton, onClick = onSelect)
            .padding(vertical = 4.dp),
    ) {
        RadioButton(selected = selected, onClick = null, enabled = enabled)
        Spacer(Modifier.width(12.dp))
        Column {
            Text(title, style = MaterialTheme.typography.bodyLarge)
            if (subtitle != null) HintText(subtitle)
        }
    }
}
