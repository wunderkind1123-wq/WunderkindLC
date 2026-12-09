package uz.wunderkind.callrec

import android.Manifest
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.PowerManager
import android.provider.Settings
import android.telecom.TelecomManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.ContextCompat
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.text.SimpleDateFormat
import java.util.Calendar
import java.util.Date
import java.util.Locale

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContent { Root() }
    }

    override fun onResume() {
        super.onResume()
        CallMonitorService.start(this)
    }
}

@Composable
private fun Root() {
    val ctx = LocalContext.current
    val prefs = remember { Prefs(ctx) }
    var loggedIn by remember { mutableStateOf(prefs.loggedIn) }
    // Re-checked periodically: a 401 from the server logs the device out.
    LaunchedEffect(Unit) { while (true) { delay(3000); loggedIn = prefs.loggedIn } }
    Box(Modifier.fillMaxSize().background(Ios.bg)) {
        if (!loggedIn) LoginScreen { loggedIn = true } else MainTabs { loggedIn = false }
    }
}

// ============================================================================ login

@Composable
private fun LoginScreen(onDone: () -> Unit) {
    val ctx = LocalContext.current
    val prefs = remember { Prefs(ctx) }
    val scope = rememberCoroutineScope()
    var server by remember { mutableStateOf(prefs.serverUrl) }
    var login by remember { mutableStateOf("") }
    var password by remember { mutableStateOf("") }
    var busy by remember { mutableStateOf(false) }
    var error by remember { mutableStateOf<String?>(null) }
    var showServer by remember { mutableStateOf(false) }

    Column(Modifier.fillMaxSize().statusBarsPadding().verticalScroll(rememberScrollState())) {
        Spacer(Modifier.height(60.dp))
        Text("📞", fontSize = 56.sp, modifier = Modifier.fillMaxWidth(), textAlign = TextAlign.Center)
        Text("Wunderkind qo'ng'iroqlar", fontSize = 26.sp, fontWeight = FontWeight.Bold,
            modifier = Modifier.fillMaxWidth().padding(top = 8.dp), textAlign = TextAlign.Center)
        Text("CRM login va parolingiz bilan kiring", fontSize = 15.sp, color = Ios.gray,
            modifier = Modifier.fillMaxWidth().padding(top = 4.dp, bottom = 24.dp), textAlign = TextAlign.Center)
        Group {
            FieldRow("Login", login, { login = it })
            Sep()
            FieldRow("Parol", password, { password = it }, password = true)
        }
        if (showServer) {
            SectionHeader("Server")
            Group { FieldRow("https://…", server, { server = it.trim() }, keyboard = KeyboardType.Uri) }
        }
        error?.let { Text(it, color = Ios.red, fontSize = 14.sp, modifier = Modifier.padding(horizontal = 32.dp, vertical = 10.dp)) }
        Spacer(Modifier.height(20.dp))
        FilledButton(if (busy) "Kirilmoqda…" else "Kirish", enabled = !busy && login.isNotBlank() && password.isNotBlank()) {
            busy = true; error = null
            scope.launch {
                prefs.serverUrl = server.trimEnd('/')
                val r = withContext(Dispatchers.IO) {
                    runCatching { Api(prefs).login(login.trim(), password, "${Build.MANUFACTURER} ${Build.MODEL}") }
                }
                busy = false
                r.onSuccess {
                    // Start from "now": old call-log history is not uploaded.
                    if (prefs.lastScanAt == 0L) prefs.lastScanAt = System.currentTimeMillis()
                    SyncWorker.schedulePeriodic(ctx)
                    CallMonitorService.start(ctx)
                    onDone()
                }.onFailure { error = it.message ?: "Kirib bo'lmadi" }
            }
        }
        Text(if (showServer) "Serverni yashirish" else "Server manzili", color = Ios.blue, fontSize = 14.sp,
            modifier = Modifier.fillMaxWidth().clickable { showServer = !showServer }.padding(16.dp), textAlign = TextAlign.Center)
    }
}

// ============================================================================ tabs

@Composable
private fun MainTabs(onLogout: () -> Unit) {
    val ctx = LocalContext.current
    var tab by remember { mutableIntStateOf(0) }
    var calls by remember { mutableStateOf(CallStore.all(ctx)) }
    LaunchedEffect(Unit) {
        while (true) {
            calls = withContext(Dispatchers.IO) { CallStore.all(ctx) }
            delay(3000)
        }
    }
    val pending = calls.count { it.status == CallStatus.PENDING || it.status == CallStatus.ERROR || it.status == CallStatus.UPLOADED }

    Column(Modifier.fillMaxSize()) {
        Box(Modifier.weight(1f).statusBarsPadding()) {
            when (tab) {
                0 -> CallsTab(calls)
                1 -> QueueTab(calls)
                else -> SettingsTab(onLogout)
            }
        }
        Box(Modifier.fillMaxWidth().height(0.5.dp).background(Ios.sep))
        Row(Modifier.fillMaxWidth().background(Color(0xFFF9F9F9)).navigationBarsPadding().padding(vertical = 6.dp)) {
            TabItem("☎", "Qo'ng'iroqlar", tab == 0) { tab = 0 }
            TabItem("⇡", if (pending > 0) "Navbat ($pending)" else "Navbat", tab == 1) { tab = 1 }
            TabItem("⚙", "Sozlamalar", tab == 2) { tab = 2 }
        }
    }
}

@Composable
private fun androidx.compose.foundation.layout.RowScope.TabItem(icon: String, label: String, active: Boolean, onClick: () -> Unit) {
    Column(Modifier.weight(1f).clickable(onClick = onClick), horizontalAlignment = Alignment.CenterHorizontally) {
        Text(icon, fontSize = 20.sp, color = if (active) Ios.blue else Ios.gray)
        Text(label, fontSize = 10.sp, color = if (active) Ios.blue else Ios.gray)
    }
}

private val timeFmt = SimpleDateFormat("HH:mm", Locale.US)
private val dayFmt = SimpleDateFormat("dd.MM HH:mm", Locale.US)

private fun isToday(ms: Long): Boolean {
    val a = Calendar.getInstance().apply { timeInMillis = ms }
    val b = Calendar.getInstance()
    return a.get(Calendar.YEAR) == b.get(Calendar.YEAR) && a.get(Calendar.DAY_OF_YEAR) == b.get(Calendar.DAY_OF_YEAR)
}

private fun durationText(sec: Int) = if (sec >= 3600) "%d:%02d:%02d".format(sec / 3600, sec % 3600 / 60, sec % 60)
else "%d:%02d".format(sec / 60, sec % 60)

private fun statusText(c: CallItem): Pair<String, Color> = when (c.status) {
    CallStatus.STORED -> "Yuklandi" to Ios.green
    CallStatus.SKIPPED -> (if (c.direction == "missed") "Qayd etildi" else "Yozuvsiz") to Ios.gray
    CallStatus.UPLOADED -> "Saqlanmoqda" to Ios.blue
    CallStatus.ERROR -> "Xato" to Ios.red
    CallStatus.PENDING -> "Kutmoqda" to Ios.orange
}

// ---------------------------------------------------------------------------- Qo'ng'iroqlar

@Composable
private fun CallsTab(calls: List<CallItem>) {
    val ctx = LocalContext.current
    val prefs = remember { Prefs(ctx) }
    var seg by remember { mutableIntStateOf(0) }
    val checks = rememberSetupChecks()
    val allOk = checks.all { it.ok }
    val list = calls.filter {
        when (seg) {
            0 -> isToday(it.startedAt)
            1 -> it.status == CallStatus.PENDING || it.status == CallStatus.ERROR || it.status == CallStatus.UPLOADED
            else -> it.direction == "missed"
        }
    }.sortedByDescending { it.startedAt }

    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) {
        LargeTitle("Qo'ng'iroqlar")
        Updater.readyVersion(ctx)?.let { v ->
            Group {
                Row1("Yangi versiya $v tayyor", subtitle = "Bosing — o'rnatish (1 daqiqa)", titleColor = Ios.blue,
                    leading = { Text("⬆", fontSize = 18.sp, color = Ios.blue) }, chevron = true,
                    onClick = { Updater.install(ctx) })
            }
            Spacer(Modifier.height(14.dp))
        }
        Group {
            Row1(
                if (allOk) "Hammasi ishlayapti" else "Sozlash kerak",
                subtitle = Recordings.recorderLabel(ctx, prefs) +
                    (if (prefs.lastUploadAt > 0) " · Oxirgi yuklash ${timeFmt.format(Date(prefs.lastUploadAt))}" else ""),
                leading = { StatusDot(allOk) },
            )
        }
        Spacer(Modifier.height(14.dp))
        Segmented(listOf("Bugun", "Kutmoqda", "Javobsiz"), seg) { seg = it }
        Spacer(Modifier.height(12.dp))
        if (list.isEmpty()) {
            Text("Hozircha bo'sh", color = Ios.gray, fontSize = 15.sp,
                modifier = Modifier.fillMaxWidth().padding(32.dp), textAlign = TextAlign.Center)
        } else Group {
            list.forEachIndexed { i, c ->
                if (i > 0) Sep(64)
                val (st, color) = statusText(c)
                Row1(
                    c.leadName ?: c.number,
                    subtitle = (if (c.leadName != null) c.number + " · " else "") +
                        (if (c.direction == "missed") "Javobsiz" else durationText(c.durationSec)) +
                        (c.result?.let { " · " + (Results[it] ?: it) } ?: ""),
                    value = (if (isToday(c.startedAt)) timeFmt else dayFmt).format(Date(c.startedAt)),
                    leading = { DirectionBadge(c.direction) },
                    trailing = { Text("  $st", fontSize = 12.sp, color = color) },
                    onClick = if (c.direction != "missed") ({ ResultActivity.open(ctx, c.id) }) else null,
                )
            }
        }
        Spacer(Modifier.height(24.dp))
    }
}

// ---------------------------------------------------------------------------- Navbat

@Composable
private fun QueueTab(calls: List<CallItem>) {
    val ctx = LocalContext.current
    val prefs = remember { Prefs(ctx) }
    val queue = calls.filter { it.status == CallStatus.PENDING || it.status == CallStatus.ERROR || it.status == CallStatus.UPLOADED }
        .sortedByDescending { it.startedAt }
    var sent by remember { mutableStateOf(false) }

    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) {
        LargeTitle("Navbat")
        if (queue.isEmpty()) {
            Text("Hamma qo'ng'iroqlar CRM'ga yetib bordi ✓", color = Ios.gray, fontSize = 15.sp,
                modifier = Modifier.fillMaxWidth().padding(32.dp), textAlign = TextAlign.Center)
        } else Group {
            queue.forEachIndexed { i, c ->
                if (i > 0) Sep(64)
                val (st, color) = statusText(c)
                Row1(
                    c.leadName ?: c.number,
                    subtitle = c.error ?: (if (c.status == CallStatus.UPLOADED) "Serverda — Telegram kanalga joylanmoqda"
                    else if (c.filePath != null) "Yozuv: ${c.fileSize / 1024} KB" else "Yozuv qidirilmoqda"),
                    value = dayFmt.format(Date(c.startedAt)),
                    leading = { DirectionBadge(c.direction) },
                    trailing = { Text("  $st", fontSize = 12.sp, color = color) },
                )
            }
        }
        SectionFooter(
            if (prefs.wifiOnly) "Faqat Wi-Fi orqali yuboriladi (Sozlamalarda o'zgartirish mumkin)."
            else "Internet bo'lganda avtomatik yuboriladi, har 15 daqiqada qayta tekshiriladi.",
        )
        Spacer(Modifier.height(16.dp))
        FilledButton(if (sent) "Yuborish boshlandi" else "Hozir yuborish", enabled = !sent) {
            SyncWorker.runNow(ctx); sent = true
        }
        Spacer(Modifier.height(24.dp))
    }
}

// ---------------------------------------------------------------------------- Sozlamalar

data class SetupCheck(val title: String, val hint: String, val ok: Boolean, val fix: (Context) -> Unit)

@Composable
private fun rememberSetupChecks(): List<SetupCheck> {
    val ctx = LocalContext.current
    var tick by remember { mutableIntStateOf(0) }
    LaunchedEffect(Unit) { while (true) { delay(2000); tick++ } }
    @Suppress("UNUSED_EXPRESSION") tick
    val prefs = Prefs(ctx)
    fun granted(p: String) = ContextCompat.checkSelfPermission(ctx, p) == PackageManager.PERMISSION_GRANTED
    val pm = ctx.getSystemService(PowerManager::class.java)
    return listOf(
        SetupCheck("Qo'ng'iroqlar ro'yxati", "Ruxsat bering. Ruxsat oynasi chiqmasa: Ilova haqida → ⋮ → «Cheklangan sozlamalarga ruxsat»",
            granted(Manifest.permission.READ_CALL_LOG) && granted(Manifest.permission.READ_PHONE_STATE)) { openAppSettings(it) },
        SetupCheck("Yozuvlarni o'qish", "Xotiraga kirish — Samsung yozuvlarini topish uchun", Recordings.canRead(ctx)) {
            if (Build.VERSION.SDK_INT >= 30)
                it.startActivity(Intent(Settings.ACTION_MANAGE_APP_ALL_FILES_ACCESS_PERMISSION, Uri.parse("package:${it.packageName}")))
            else openAppSettings(it)
        },
        SetupCheck("Qo'ng'iroqlarni yozish", "Samsung avtoyozish (Telefon → ⋮ → Sozlamalar) yoki Cube ACR / Auto Call Recorder",
            Recordings.ready(ctx, prefs)) {
            runCatching { it.startActivity(Intent(TelecomManager.ACTION_SHOW_CALL_SETTINGS)) }
        },
        SetupCheck("Yangilanishlarni o'rnatish", "Ilova o'zini yangilay olishi uchun — «Shu manbadan ruxsat»", Updater.canInstall(ctx)) {
            Updater.openInstallPermission(it)
        },
        SetupCheck("Lid kartasi (ekran ustida)", "Qo'ng'iroq paytida lid ismini ko'rsatish", Settings.canDrawOverlays(ctx)) {
            it.startActivity(Intent(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:${it.packageName}")))
        },
        SetupCheck("Batareya cheklovi o'chiq", "Ilova fonda uxlab qolmasin", pm.isIgnoringBatteryOptimizations(ctx.packageName)) {
            @Suppress("BatteryLife")
            it.startActivity(Intent(Settings.ACTION_REQUEST_IGNORE_BATTERY_OPTIMIZATIONS, Uri.parse("package:${it.packageName}")))
        },
        SetupCheck("Bildirishnomalar", "Fon xizmati belgisi uchun",
            Build.VERSION.SDK_INT < 33 || granted(Manifest.permission.POST_NOTIFICATIONS)) { openAppSettings(it) },
    )
}

private fun openAppSettings(ctx: Context) =
    ctx.startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:${ctx.packageName}")))

@Composable
private fun SettingsTab(onLogout: () -> Unit) {
    val ctx = LocalContext.current
    val prefs = remember { Prefs(ctx) }
    val checks = rememberSetupChecks()
    var wifiOnly by remember { mutableStateOf(prefs.wifiOnly) }
    var sheet by remember { mutableStateOf(prefs.showResultSheet) }
    var callerId by remember { mutableStateOf(prefs.showCallerId) }
    var days by remember { mutableIntStateOf(prefs.cleanupDays) }
    var personal by remember { mutableStateOf(prefs.personalNumbers.toList().sorted()) }
    var newNumber by remember { mutableStateOf("") }
    var trackedSim by remember { mutableStateOf(prefs.trackedSim) }
    val sims = remember { Sims.list(ctx) }
    var cleanup by remember { mutableStateOf(false) }

    val permLauncher = rememberLauncherForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { }
    LaunchedEffect(Unit) {
        val need = buildList {
            add(Manifest.permission.READ_CALL_LOG); add(Manifest.permission.READ_PHONE_STATE)
            @Suppress("DEPRECATION") add(Manifest.permission.PROCESS_OUTGOING_CALLS)
            if (Build.VERSION.SDK_INT >= 33) add(Manifest.permission.POST_NOTIFICATIONS)
            if (Build.VERSION.SDK_INT < 30) { add(Manifest.permission.READ_EXTERNAL_STORAGE); add(Manifest.permission.WRITE_EXTERNAL_STORAGE) }
        }.filter { ContextCompat.checkSelfPermission(ctx, it) != PackageManager.PERMISSION_GRANTED }
        if (need.isNotEmpty()) permLauncher.launch(need.toTypedArray())
    }

    if (cleanup) { CleanupScreen(days) { cleanup = false }; return }

    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) {
        LargeTitle("Sozlamalar")

        SectionHeader("Tekshiruv")
        Group {
            checks.forEachIndexed { i, c ->
                if (i > 0) Sep(42)
                Row1(c.title, subtitle = if (c.ok) null else c.hint, leading = { StatusDot(c.ok) },
                    value = if (c.ok) "✓" else "Sozlash", valueColor = if (c.ok) Ios.green else Ios.blue,
                    onClick = if (c.ok) null else ({ c.fix(ctx) }))
            }
        }

        SectionHeader("Yuborish")
        Group {
            ToggleRow("Faqat Wi-Fi orqali", "Mobil internet sarflanmaydi", wifiOnly) {
                wifiOnly = it; prefs.wifiOnly = it; SyncWorker.schedulePeriodic(ctx)
            }
            Sep()
            ToggleRow("Natija oynasi", "Qo'ng'iroqdan keyin natija va izoh so'raladi", sheet) { sheet = it; prefs.showResultSheet = it }
            Sep()
            ToggleRow("Lid kartasi", "Qo'ng'iroq paytida lid ismi va bosqichi", callerId) { callerId = it; prefs.showCallerId = it }
        }

        SectionHeader("Telefon xotirasi")
        Group {
            Row1("Avtomatik o'chirish", subtitle = "CRM'ga saqlangan yozuvlar shu muddatdan keyin o'chadi", trailing = {
                listOf(3, 7, 14, 30).forEach { d ->
                    Text(" ${d}k ", fontSize = 14.sp, color = if (days == d) Color.White else Ios.blue,
                        modifier = Modifier.padding(start = 4.dp)
                            .background(if (days == d) Ios.blue else Color.Transparent, androidx.compose.foundation.shape.RoundedCornerShape(6.dp))
                            .clickable { days = d; prefs.cleanupDays = d }.padding(horizontal = 4.dp, vertical = 2.dp))
                }
            })
            Sep()
            Row1("Tozalash…", titleColor = Ios.blue, chevron = true, onClick = { cleanup = true })
        }
        SectionFooter("Faqat CRM tasdiqlagan (Telegram kanalga saqlangan) yozuvlar o'chiriladi.")

        SectionHeader("Kuzatiladigan SIM")
        Group {
            Row1("Hamma SIM", trailing = { if (trackedSim.isBlank()) Text("✓", color = Ios.blue, fontSize = 17.sp) },
                onClick = { trackedSim = ""; prefs.trackedSim = ""; prefs.trackedSimLabel = "" })
            sims.forEach { s ->
                Sep()
                Row1(s.label, trailing = { if (trackedSim == s.id) Text("✓", color = Ios.blue, fontSize = 17.sp) },
                    onClick = { trackedSim = s.id; prefs.trackedSim = s.id; prefs.trackedSimLabel = s.label })
            }
            if (trackedSim.isNotBlank() && sims.none { it.id == trackedSim }) {
                Sep()
                Row1("${prefs.trackedSimLabel} (hozir telefonda yo'q)", trailing = { Text("✓", color = Ios.blue, fontSize = 17.sp) })
            }
        }
        SectionFooter("Tanlangan SIM'dagi qo'ng'iroqlargina CRM'ga yuboriladi. Boshqa SIM'dagilari olinmaydi.")

        SectionHeader("Shaxsiy raqamlar")
        Group {
            personal.forEachIndexed { i, n ->
                if (i > 0) Sep()
                Row1("…$n", trailing = {
                    Text("O'chirish", color = Ios.red, fontSize = 14.sp, modifier = Modifier.clickable {
                        prefs.personalNumbers = prefs.personalNumbers - n; personal = prefs.personalNumbers.toList().sorted()
                    })
                })
            }
            if (personal.isNotEmpty()) Sep()
            Row(verticalAlignment = Alignment.CenterVertically) {
                Box(Modifier.weight(1f)) { FieldRow("+998 90 123 45 67", newNumber, { newNumber = it }, keyboard = KeyboardType.Phone) }
                Text("Qo'shish", color = Ios.blue, fontSize = 15.sp, modifier = Modifier.clickable {
                    val k = phoneKey(newNumber)
                    if (k.length >= 7) { prefs.personalNumbers = prefs.personalNumbers + k; personal = prefs.personalNumbers.toList().sorted(); newNumber = "" }
                }.padding(16.dp))
            }
        }
        SectionFooter("Bu raqamlar bilan qo'ng'iroqlar CRM'ga yuborilmaydi.")

        SectionHeader("Ilova")
        Group {
            var updMsg by remember { mutableStateOf<String?>(null) }
            var checking by remember { mutableStateOf(false) }
            val scope = rememberCoroutineScope()
            Row1("Versiya", value = Updater.currentLabel())
            Sep()
            Row1(if (checking) "Tekshirilmoqda…" else "Yangilanishni tekshirish", subtitle = updMsg, titleColor = Ios.blue,
                onClick = if (checking) null else ({
                    checking = true
                    scope.launch {
                        updMsg = withContext(Dispatchers.IO) { runCatching { Updater.check(ctx) }.getOrElse { it.message ?: "Xato" } }
                        checking = false
                    }
                }))
            Updater.readyVersion(ctx)?.let { v ->
                Sep()
                Row1("O'rnatish: $v", titleColor = Ios.blue, chevron = true, onClick = { Updater.install(ctx) })
            }
        }
        SectionFooter("Yangi versiya CRM'ga yuklansa, ilova uni o'zi yuklab oladi — faqat «O'rnatish»ni bosasiz.")

        SectionHeader("Akkaunt")
        Group {
            Row1("Operator", value = prefs.operatorName ?: "—")
            Sep()
            Row1("Server", value = prefs.serverUrl.removePrefix("https://"))
            Sep()
            Row1("Chiqish", titleColor = Ios.red, onClick = {
                prefs.logout(); CallMonitorService.stop(ctx); onLogout()
            })
        }
        Spacer(Modifier.height(32.dp))
    }
}

@Composable
private fun CleanupScreen(days: Int, onClose: () -> Unit) {
    val ctx = LocalContext.current
    var allStored by remember { mutableStateOf(false) }
    var items by remember { mutableStateOf(emptyList<CallItem>()) }
    var freed by remember { mutableStateOf<Long?>(null) }
    LaunchedEffect(allStored, freed) {
        items = withContext(Dispatchers.IO) { if (allStored) Recordings.cleanableAll(ctx) else Recordings.cleanable(ctx, days) }
    }
    val total = items.sumOf { it.fileSize }

    Column(Modifier.fillMaxSize().verticalScroll(rememberScrollState())) {
        Text("‹ Sozlamalar", color = Ios.blue, fontSize = 17.sp, modifier = Modifier.clickable(onClick = onClose).padding(16.dp))
        LargeTitle("Tozalash")
        Segmented(listOf("$days kundan eski", "Hamma saqlanganlar"), if (allStored) 1 else 0) { allStored = it == 1 }
        SectionHeader("${items.size} ta yozuv · ${"%.1f".format(total / 1048576.0)} MB")
        if (items.isEmpty()) {
            Text("O'chiriladigan yozuv yo'q", color = Ios.gray, fontSize = 15.sp,
                modifier = Modifier.fillMaxWidth().padding(24.dp), textAlign = TextAlign.Center)
        } else Group {
            items.sortedByDescending { it.startedAt }.forEachIndexed { i, c ->
                if (i > 0) Sep(64)
                Row1(c.leadName ?: c.number, subtitle = dayFmt.format(Date(c.startedAt)) + " · " + durationText(c.durationSec),
                    value = "${c.fileSize / 1024} KB", leading = { DirectionBadge(c.direction) })
            }
        }
        freed?.let { SectionFooter("Bo'shatildi: ${"%.1f".format(it / 1048576.0)} MB") }
        Spacer(Modifier.height(16.dp))
        val scope = rememberCoroutineScope()
        FilledButton("O'chirish (${items.size})", enabled = items.isNotEmpty(), color = Ios.red) {
            scope.launch { freed = withContext(Dispatchers.IO) { Recordings.delete(ctx, items) } }
        }
        SectionFooter("Faqat CRM'ga saqlangani tasdiqlangan yozuvlar ko'rsatiladi — boshqalari o'chmaydi.")
        Spacer(Modifier.height(32.dp))
    }
}

val Results = linkedMapOf(
    "talked" to "Gaplashdik",
    "no_answer" to "Javob bermadi",
    "call_back" to "Qayta qo'ng'iroq qilish",
    "trial" to "Sinovga yozildi",
)
