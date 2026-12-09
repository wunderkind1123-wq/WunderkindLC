package uz.wunderkind.callrec

import android.content.Context
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.util.UUID

/** Upload state of one call on this phone. */
enum class CallStatus { PENDING, UPLOADED, STORED, SKIPPED, ERROR }

/** One phone call seen in the call log, plus what we know about its recording and upload. */
data class CallItem(
    val id: String = UUID.randomUUID().toString(),   // client id — the server dedups on it
    val number: String,
    val direction: String,          // "in" | "out" | "missed"
    val startedAt: Long,            // epoch millis
    val durationSec: Int,
    var filePath: String? = null,   // Samsung recording, if found
    var fileSize: Long = 0,
    var status: CallStatus = CallStatus.PENDING,
    var leadId: String? = null,
    var leadName: String? = null,
    var result: String? = null,
    var note: String? = null,
    var error: String? = null,
    var attempts: Int = 0,
    var fileDeleted: Boolean = false,
    var leadAction: String? = null,   // restore | new | none — operator's choice for an archived/unknown lead
    var newLeadName: String? = null,
) {
    fun toJson(): JSONObject = JSONObject()
        .put("id", id).put("number", number).put("direction", direction)
        .put("startedAt", startedAt).put("durationSec", durationSec)
        .put("filePath", filePath).put("fileSize", fileSize).put("status", status.name)
        .put("leadId", leadId).put("leadName", leadName).put("result", result).put("note", note)
        .put("error", error).put("attempts", attempts).put("fileDeleted", fileDeleted)
        .put("leadAction", leadAction).put("newLeadName", newLeadName)

    companion object {
        fun fromJson(o: JSONObject) = CallItem(
            id = o.getString("id"),
            number = o.getString("number"),
            direction = o.getString("direction"),
            startedAt = o.getLong("startedAt"),
            durationSec = o.getInt("durationSec"),
            filePath = o.optStringOrNull("filePath"),
            fileSize = o.optLong("fileSize"),
            status = runCatching { CallStatus.valueOf(o.getString("status")) }.getOrDefault(CallStatus.PENDING),
            leadId = o.optStringOrNull("leadId"),
            leadName = o.optStringOrNull("leadName"),
            result = o.optStringOrNull("result"),
            note = o.optStringOrNull("note"),
            error = o.optStringOrNull("error"),
            attempts = o.optInt("attempts"),
            fileDeleted = o.optBoolean("fileDeleted"),
            leadAction = o.optStringOrNull("leadAction"),
            newLeadName = o.optStringOrNull("newLeadName"),
        )
    }
}

fun JSONObject.optStringOrNull(key: String): String? =
    if (isNull(key) || !has(key)) null else optString(key).ifEmpty { null }

/**
 * Small JSON-file store of recent calls (the phone keeps ~60 days of history; a call centre
 * makes a few hundred calls a month, so a flat file is plenty and needs no database).
 */
object CallStore {
    private const val FILE = "calls.json"
    private const val KEEP_DAYS = 60L
    private val lock = Any()

    fun all(ctx: Context): List<CallItem> = synchronized(lock) { read(ctx) }

    fun upsert(ctx: Context, item: CallItem) = synchronized(lock) {
        val list = read(ctx).toMutableList()
        val i = list.indexOfFirst { it.id == item.id }
        if (i >= 0) list[i] = item else list.add(item)
        write(ctx, list)
    }

    fun update(ctx: Context, id: String, change: (CallItem) -> Unit) = synchronized(lock) {
        val list = read(ctx)
        list.firstOrNull { it.id == id }?.let(change)
        write(ctx, list)
    }

    /** Same call already logged? (call log re-scan must not create duplicates) */
    fun exists(ctx: Context, number: String, startedAt: Long): Boolean =
        all(ctx).any { it.number == number && kotlin.math.abs(it.startedAt - startedAt) < 2000 }

    private fun read(ctx: Context): List<CallItem> {
        val f = File(ctx.filesDir, FILE)
        if (!f.exists()) return emptyList()
        return runCatching {
            val arr = JSONArray(f.readText())
            (0 until arr.length()).map { CallItem.fromJson(arr.getJSONObject(it)) }
        }.getOrDefault(emptyList())
    }

    private fun write(ctx: Context, list: List<CallItem>) {
        val cutoff = System.currentTimeMillis() - KEEP_DAYS * 86_400_000L
        val kept = list.filter { it.startedAt >= cutoff || it.status == CallStatus.PENDING }
            .sortedByDescending { it.startedAt }
        val arr = JSONArray().apply { kept.forEach { put(it.toJson()) } }
        val tmp = File(ctx.filesDir, "$FILE.tmp")
        tmp.writeText(arr.toString())
        tmp.renameTo(File(ctx.filesDir, FILE))
    }
}
