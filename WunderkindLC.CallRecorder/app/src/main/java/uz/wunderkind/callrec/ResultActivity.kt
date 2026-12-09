package uz.wunderkind.callrec

import android.content.Context
import android.content.Intent
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import kotlin.concurrent.thread

/**
 * After-call sheet (approved design, variant A): result + note. Optional — «Keyinroq» closes it, the call is uploaded anyway.
 * Opened automatically on hang-up (newest call from the call log) or from the list (specific call id).
 */
class ResultActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val callId = intent.getStringExtra(EXTRA_ID)
        val number = intent.getStringExtra(EXTRA_NUMBER)
        setContent { Sheet(callId, number) { finish() } }
    }

    companion object {
        private const val EXTRA_ID = "callId"
        const val EXTRA_NUMBER = "number"
        fun open(ctx: Context, callId: String) = ctx.startActivity(
            Intent(ctx, ResultActivity::class.java).putExtra(EXTRA_ID, callId).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
        )
    }
}

@Composable
private fun Sheet(callId: String?, number: String?, close: () -> Unit) {
    val ctx = androidx.compose.ui.platform.LocalContext.current
    val prefs = remember { Prefs(ctx) }
    var call by remember { mutableStateOf<CallItem?>(null) }
    var searched by remember { mutableStateOf(false) }
    var lead by remember { mutableStateOf<LeadInfo?>(null) }
    var result by remember { mutableStateOf<String?>(null) }
    var note by remember { mutableStateOf("") }
    var looked by remember { mutableStateOf(false) }
    var leadAction by remember { mutableStateOf<String?>(null) }
    var newLeadName by remember { mutableStateOf("") }

    LaunchedEffect(callId) {
        val found = withContext(Dispatchers.IO) {
            if (callId != null) return@withContext CallStore.all(ctx).firstOrNull { it.id == callId }
            // The call-log row appears a moment after hang-up — retry for a few seconds.
            repeat(6) {
                runCatching { CallLogScanner.scan(ctx, prefs) }
                val recent = CallStore.all(ctx)
                    // Shu tugagan qo'ng'iroqning o'zi (boshqa SIM'dagi qo'ng'iroq jurnalga olinmaydi — eski qatorni ko'rsatmaslik).
                    .filter { number.isNullOrBlank() || phoneKey(it.number) == phoneKey(number) }
                    .filter { it.direction != "missed" && System.currentTimeMillis() - (it.startedAt + it.durationSec * 1000L) < 5 * 60_000 }
                    .maxByOrNull { it.startedAt }
                if (recent != null) return@withContext recent
                delay(1500)
            }
            null
        }
        call = found
        searched = true
        found?.let { c ->
            result = c.result
            note = c.note.orEmpty()
            if (c.leadName == null) lead = withContext(Dispatchers.IO) { runCatching { Api(prefs).lookup(c.number) }.getOrNull() }
            leadAction = c.leadAction
            newLeadName = c.newLeadName.orEmpty()
        }
        looked = true
    }
    LaunchedEffect(searched) { if (searched && call == null) close() }

    val save: () -> Unit = save@{
        val c = call ?: return@save
        if (lead?.archived == true && leadAction == null) return@save   // arxivdagi lid — tanlov majburiy
        val r = result
        val n = note.trim().ifEmpty { null }
        val act = leadAction
        val nm = if (act == "new") newLeadName.trim().ifEmpty { null } else null
        CallStore.update(ctx, c.id) { it.result = r; it.note = n; it.leadAction = act; it.newLeadName = nm }
        if (act != null && act != "none" && c.leadId == null &&
            c.status != CallStatus.PENDING && c.status != CallStatus.ERROR) thread {
            // Yozuv allaqachon yuklangan — tanlov alohida yuboriladi.
            runCatching { Api(prefs).setLead(c.id, act, nm) }
                .onSuccess { (id, name) -> CallStore.update(ctx, c.id) { it.leadId = id; it.leadName = name } }
                .onFailure { e -> CallStore.update(ctx, c.id) { it.error = "Lid tanlovi yuborilmadi: ${e.message}" } }
        }
        if (c.status == CallStatus.PENDING || c.status == CallStatus.ERROR) {
            SyncWorker.runNow(ctx, delaySec = 5) // result goes together with the upload
        } else thread {
            runCatching { Api(prefs).setResult(c.id, r, n) }
                .onFailure { e -> CallStore.update(ctx, c.id) { it.error = "Natija yuborilmadi: ${e.message}" } }
        }
        close()
    }

    Box(Modifier.fillMaxSize().clickable(onClick = close), contentAlignment = Alignment.BottomCenter) {
        Column(
            Modifier.fillMaxWidth().clip(RoundedCornerShape(topStart = 14.dp, topEnd = 14.dp)).background(Ios.bg)
                .clickable(enabled = false) {}.navigationBarsPadding().imePadding()
                .verticalScroll(rememberScrollState()),
        ) {
            Box(Modifier.padding(top = 6.dp).size(36.dp, 5.dp).clip(RoundedCornerShape(3.dp)).background(Ios.gray2).align(Alignment.CenterHorizontally))
            Row(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 10.dp), verticalAlignment = Alignment.CenterVertically) {
                Text("Keyinroq", color = Ios.blue, fontSize = 17.sp, modifier = Modifier.clickable(onClick = close))
                Text("Qo'ng'iroq tugadi", fontSize = 17.sp, fontWeight = FontWeight.SemiBold, modifier = Modifier.weight(1f), textAlign = TextAlign.Center)
                val canSave = call != null && !(lead?.archived == true && leadAction == null)
                Text("Saqlash", color = if (canSave) Ios.blue else Ios.gray2, fontSize = 17.sp, fontWeight = FontWeight.SemiBold,
                    modifier = Modifier.clickable(enabled = canSave, onClick = save))
            }
            val c = call
            if (c == null) {
                Text("Qo'ng'iroq aniqlanmoqda…", color = Ios.gray, modifier = Modifier.fillMaxWidth().padding(40.dp), textAlign = TextAlign.Center)
                return@Column
            }
            val name = c.leadName ?: lead?.name
            Group {
                Row(Modifier.padding(16.dp), verticalAlignment = Alignment.CenterVertically) {
                    Box(Modifier.size(52.dp).clip(CircleShape).background(Ios.blue.copy(alpha = 0.12f)), contentAlignment = Alignment.Center) {
                        Text((name ?: "?").take(1).uppercase(), color = Ios.blue, fontSize = 22.sp, fontWeight = FontWeight.Bold)
                    }
                    Column(Modifier.padding(start = 14.dp).weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
                        Text(name ?: "Noma'lum raqam", fontSize = 18.sp, fontWeight = FontWeight.SemiBold)
                        Text(
                            c.number + " · " + (if (c.direction == "out") "Chiquvchi" else "Kiruvchi") + " · " +
                                "%d:%02d".format(c.durationSec / 60, c.durationSec % 60),
                            fontSize = 13.sp, color = Ios.gray,
                        )
                        lead?.stage?.let { Chip(it, Ios.blue) }
                    }
                }
            }
            // Lid arxivda (yo'qotilgan) yoki raqam umuman lid emas — operator tanlaydi (egasining talabi, 2026-12-10).
            val archived = lead?.archived == true
            if (c.leadId == null && looked && (archived || lead == null)) {
                SectionHeader(if (archived) "Lid arxivda" else "Lid topilmadi")
                Group {
                    val options = buildList {
                        if (archived) add("restore" to "Arxivdan chiqarish")
                        add("new" to "Yangi lid yaratish")
                        add("none" to "Lidsiz saqlash")
                    }
                    options.forEachIndexed { i, (k, label) ->
                        if (i > 0) Sep()
                        Row1(label, onClick = { leadAction = k }, trailing = {
                            if (leadAction == k) Text("✓", color = Ios.blue, fontSize = 18.sp, fontWeight = FontWeight.Bold)
                        })
                    }
                    if (leadAction == "new") {
                        Sep()
                        FieldRow("Lid ismi (masalan: Aliyev Vali)", newLeadName, { newLeadName = it })
                    }
                }
                SectionFooter(
                    if (archived) "«${lead?.name}» yo'qotilganlar ro'yxatida" + (lead?.lostReason?.let { " ($it)" } ?: "") +
                        ". Tanlamasangiz saqlab bo'lmaydi."
                    else "Tanlanmasa — qo'ng'iroq CRM'da «Biriktirilmagan» bo'limida qoladi."
                )
            }
            SectionHeader("Natija")
            Group {
                Results.entries.forEachIndexed { i, (k, label) ->
                    if (i > 0) Sep()
                    Row1(label, onClick = { result = if (result == k) null else k }, trailing = {
                        if (result == k) Text("✓", color = Ios.blue, fontSize = 18.sp, fontWeight = FontWeight.Bold)
                    })
                }
            }
            SectionHeader("Izoh")
            Group { FieldRow("Masalan: dushanba 17:00 ga sinovga keladi", note, { note = it }, singleLine = false, minHeight = 80) }
            Text(
                if (c.status == CallStatus.STORED || c.status == CallStatus.UPLOADED) "Yozuv CRM'ga yuklandi"
                else "Yozuv avtomatik yuklanmoqda…",
                color = Ios.gray, fontSize = 12.sp, modifier = Modifier.fillMaxWidth().padding(16.dp), textAlign = TextAlign.Center,
            )
            Spacer(Modifier.height(8.dp))
        }
    }
    @Suppress("UNUSED_VARIABLE") val unused = Color.Unspecified
}
