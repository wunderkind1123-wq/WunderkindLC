package uz.wunderkind.callrec

import android.Manifest
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import android.provider.Settings
import android.os.Environment
import android.provider.CallLog
import java.io.File
import java.text.SimpleDateFormat
import java.util.Locale

/**
 * Finds the file a call recorder wrote for a call.
 *
 * - Samsung One UI 4+: `Recordings/Call/Call recording <name>_<yyMMdd>_<HHmmss>.m4a`; older One UI: `Call/`.
 * - Cube ACR: `CubeCallRecorder/All/phone_<yyyyMMdd>-<HHmmss>.amr`.
 * - «Auto Call Recorder» (com.asjlnwawal.callrecorder): `Android/data/…/files/recordings/<number>_<dir>_<epochMs>.mp3`
 *   (Android 10 da o'qiladi; 11+ da Android/data yopiq — u yerda Samsung yozuvi kerak).
 * Galaxy A6+ kabi modellarda Samsung'ning o'z yozuvchisi YO'Q — shuning uchun hamma papka birga qaraladi.
 * We match by the timestamp in the name when there is one, otherwise by the file's modification time.
 */
object Recordings {
    private val root get() = Environment.getExternalStorageDirectory()
    private val candidates = listOf(
        "Recordings/Call", "Call", "Recordings/Call recordings", "Record/Call",
        "CubeCallRecorder/All",
        "Android/data/com.asjlnwawal.callrecorder/files/recordings",
    )
    private val audioExt = setOf("m4a", "amr", "3gp", "mp3", "aac", "wav", "ogg", "opus")
    private val samsungStamp = Regex("""(\d{6})_(\d{6})""")
    private val cubeStamp = Regex("""(\d{8})-(\d{6})""")
    private val epochStamp = Regex("""_(1\d{12})$""")

    fun folders(prefs: Prefs): List<File> {
        if (prefs.recordingsDir.isNotBlank()) return listOfNotNull(File(prefs.recordingsDir).takeIf { it.isDirectory })
        return candidates.map { File(root, it) }.filter { it.isDirectory }
    }

    fun folder(prefs: Prefs): File? = folders(prefs).firstOrNull()

    /** Yozuv bor deb hisoblaymiz: Samsung avtoyozish yoqilgan YOKI biror yozuvchi papkasi bor. */
    fun ready(ctx: Context, prefs: Prefs): Boolean = samsungAutoRecord(ctx) == true || folders(prefs).isNotEmpty()

    /** Ekranda ko'rsatish uchun: qaysi yozuvchi topildi. */
    fun recorderLabel(ctx: Context, prefs: Prefs): String {
        if (samsungAutoRecord(ctx) == true) return "Samsung avtoyozish yoqilgan"
        val f = folder(prefs) ?: return "Yozuvchi topilmadi"
        return when {
            "CubeCallRecorder" in f.path -> "Yozuvchi: Cube ACR"
            "asjlnwawal" in f.path -> "Yozuvchi: Auto Call Recorder"
            else -> "Yozuvlar papkasi topildi"
        }
    }

    private fun stampOf(name: String): Long? {
        epochStamp.find(name)?.let { return it.groupValues[1].toLongOrNull() }
        cubeStamp.findAll(name).lastOrNull()?.let {
            return runCatching { SimpleDateFormat("yyyyMMddHHmmss", Locale.US).parse(it.groupValues[1] + it.groupValues[2])?.time }.getOrNull()
        }
        samsungStamp.findAll(name).lastOrNull()?.let {
            return runCatching { SimpleDateFormat("yyMMddHHmmss", Locale.US).parse(it.groupValues[1] + it.groupValues[2])?.time }.getOrNull()
        }
        return null
    }

    /** Android 11+: «Barcha fayllarga kirish»; Android 10: oddiy xotira ruxsati (+ requestLegacyExternalStorage). */
    fun canRead(ctx: Context): Boolean =
        if (Build.VERSION.SDK_INT >= 30) Environment.isExternalStorageManager()
        else ctx.checkSelfPermission(Manifest.permission.READ_EXTERNAL_STORAGE) == PackageManager.PERMISSION_GRANTED

    /** Samsung «Avtomatik yozish» yoqilganmi (Samsung tizim sozlamasi; boshqa telefonlarda — null). */
    fun samsungAutoRecord(ctx: Context): Boolean? =
        runCatching { Settings.System.getInt(ctx.contentResolver, "record_calls_automatically_on_off", -1) }
            .getOrNull()?.takeIf { it >= 0 }?.let { it == 1 }

    /** Best recording for a call, or null if none matches. */
    fun find(prefs: Prefs, call: CallItem): File? {
        val files = folders(prefs).flatMap { dir ->
            dir.listFiles { f -> f.isFile && f.extension.lowercase() in audioExt }?.toList().orEmpty()
        }
        if (files.isEmpty()) return null
        val end = call.startedAt + call.durationSec * 1000L
        val digits = phoneKey(call.number)

        return files.mapNotNull { f ->
            val stamp = stampOf(f.nameWithoutExtension)
            // Distance from the call: name stamp ≈ start, modification time ≈ end.
            val dist = when {
                stamp != null -> kotlin.math.abs(stamp - call.startedAt)
                else -> kotlin.math.abs(f.lastModified() - end)
            }
            val numberBonus = if (digits.length >= 7 && f.name.filter { it.isDigit() }.contains(digits)) -30_000 else 0
            if (dist <= 120_000) f to (dist + numberBonus) else null
        }.minByOrNull { it.second }?.first
    }

    /** Uploaded (and confirmed) recordings older than [days] — what «Tozalash» would delete. */
    fun cleanable(ctx: Context, days: Int): List<CallItem> {
        if (days <= 0) return emptyList()
        val cutoff = System.currentTimeMillis() - days * 86_400_000L
        return CallStore.all(ctx).filter {
            it.status == CallStatus.STORED && !it.fileDeleted && it.filePath != null && it.startedAt < cutoff
        }
    }

    /** Every confirmed recording still on the phone (manual «hammasini tozalash»). */
    fun cleanableAll(ctx: Context): List<CallItem> = CallStore.all(ctx).filter {
        it.status == CallStatus.STORED && !it.fileDeleted && it.filePath != null
    }

    /** Deletes files only for calls the server confirmed are safely stored. Returns bytes freed. */
    fun delete(ctx: Context, items: List<CallItem>): Long {
        var freed = 0L
        for (it in items) {
            if (it.status != CallStatus.STORED) continue
            val f = File(it.filePath ?: continue)
            val size = f.length()
            if (!f.exists() || f.delete()) {
                freed += size
                CallStore.update(ctx, it.id) { c -> c.fileDeleted = true }
            }
        }
        return freed
    }
}

/** Reads new entries from the phone's call log into [CallStore]. */
object CallLogScanner {
    fun scan(ctx: Context, prefs: Prefs): Int {
        val since = prefs.lastScanAt
        if (since == 0L) return 0
        val personal = prefs.personalNumbers
        var added = 0
        var newest = since
        val cursor = ctx.contentResolver.query(
            CallLog.Calls.CONTENT_URI,
            arrayOf(CallLog.Calls.NUMBER, CallLog.Calls.TYPE, CallLog.Calls.DATE, CallLog.Calls.DURATION, CallLog.Calls.PHONE_ACCOUNT_ID),
            "${CallLog.Calls.DATE} > ?", arrayOf(since.toString()),
            "${CallLog.Calls.DATE} ASC",
        ) ?: return 0
        cursor.use { c ->
            while (c.moveToNext()) {
                val number = c.getString(0).orEmpty()
                val type = c.getInt(1)
                val date = c.getLong(2)
                val dur = c.getInt(3)
                newest = maxOf(newest, date)
                if (number.isBlank() || phoneKey(number) in personal) continue
                if (!Sims.tracked(prefs, c.getString(4))) continue  // boshqa SIM — umuman olinmaydi
                if (CallStore.exists(ctx, number, date)) continue
                val dir = when (type) {
                    CallLog.Calls.OUTGOING_TYPE -> "out"
                    CallLog.Calls.INCOMING_TYPE -> if (dur > 0) "in" else "missed"
                    CallLog.Calls.MISSED_TYPE, CallLog.Calls.REJECTED_TYPE -> "missed"
                    else -> continue
                }
                CallStore.upsert(ctx, CallItem(number = number, direction = dir, startedAt = date, durationSec = dur))
                added++
            }
        }
        prefs.lastScanAt = newest
        return added
    }
}
