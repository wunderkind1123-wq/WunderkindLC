package uz.wunderkind.callrec

import okhttp3.MediaType.Companion.toMediaType
import okhttp3.MultipartBody
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.asRequestBody
import okhttp3.RequestBody.Companion.toRequestBody
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.io.IOException
import java.time.Instant
import java.util.concurrent.TimeUnit

class ApiException(val status: Int, message: String) : IOException(message)

data class LeadInfo(
    val leadId: String, val name: String, val stage: String?, val course: String?, val lastNote: String?,
    /** Lid «Yo'qotilgan» (arxiv) — saqlashdan oldin operator tanlaydi. */
    val archived: Boolean = false, val lostReason: String? = null,
)

/**
 * The CRM's call-recorder API (`/api/callrec/...`). Auth is a per-device token issued at login
 * (`Authorization: Device <token>`); the admin can revoke a phone in CRM → «Qurilmalar».
 */
class Api(private val prefs: Prefs) {
    private val http = OkHttpClient.Builder()
        .connectTimeout(20, TimeUnit.SECONDS)
        .readTimeout(120, TimeUnit.SECONDS)
        .writeTimeout(300, TimeUnit.SECONDS)
        .build()
    private val json = "application/json; charset=utf-8".toMediaType()

    private fun url(path: String) = "${prefs.serverUrl}/api/callrec/$path"

    private fun Request.Builder.auth() = apply {
        prefs.deviceToken?.let { header("Authorization", "Device $it") }
        header("X-App-Version", Updater.currentLabel())
    }

    private fun exec(req: Request): JSONObject {
        http.newCall(req).execute().use { r ->
            val body = r.body?.string().orEmpty()
            if (!r.isSuccessful) {
                val msg = runCatching { JSONObject(body).optString("message") }.getOrNull()
                    ?.takeIf { it.isNotBlank() } ?: "Server xatosi (${r.code})"
                if (r.code == 401) prefs.logout()
                throw ApiException(r.code, msg)
            }
            return if (body.isBlank()) JSONObject() else JSONObject(body)
        }
    }

    /** CRM login + password → device token. */
    fun login(login: String, password: String, deviceName: String): String {
        val body = JSONObject().put("login", login).put("password", password).put("deviceName", deviceName)
        val o = exec(Request.Builder().url(url("device/login")).post(body.toString().toRequestBody(json)).build())
        prefs.deviceToken = o.getString("token")
        prefs.operatorName = o.optString("operatorName")
        return prefs.operatorName.orEmpty()
    }

    /** Who is calling — for the incoming-call card. Null when the number is not a lead. */
    fun lookup(phone: String): LeadInfo? {
        val o = exec(Request.Builder().url(url("lookup?phone=" + java.net.URLEncoder.encode(phone, "UTF-8"))).auth().get().build())
        if (!o.optBoolean("found")) return null
        return LeadInfo(o.getString("leadId"), o.getString("name"), o.optStringOrNull("stage"),
            o.optStringOrNull("course"), o.optStringOrNull("lastNote"),
            o.optBoolean("archived"), o.optStringOrNull("lostReason"))
    }

    /** Uploads one call (and its recording, if any). Idempotent on [CallItem.id]. */
    fun upload(call: CallItem, file: File?): JSONObject {
        val b = MultipartBody.Builder().setType(MultipartBody.FORM)
            .addFormDataPart("clientId", call.id)
            .addFormDataPart("phone", call.number)
            .addFormDataPart("direction", call.direction)
            .addFormDataPart("startedAt", Instant.ofEpochMilli(call.startedAt).toString())
            .addFormDataPart("durationSec", call.durationSec.toString())
        call.result?.let { b.addFormDataPart("result", it) }
        call.note?.let { b.addFormDataPart("note", it) }
        call.leadAction?.let { b.addFormDataPart("leadAction", it) }
        call.newLeadName?.let { b.addFormDataPart("leadName", it) }
        if (file != null && file.exists()) {
            b.addFormDataPart("audio", file.name, file.asRequestBody("application/octet-stream".toMediaType()))
        }
        return exec(Request.Builder().url(url("calls")).auth().post(b.build()).build())
    }

    fun setResult(clientId: String, result: String?, note: String?) {
        val body = JSONObject().put("result", result).put("note", note)
        exec(Request.Builder().url(url("calls/$clientId/result")).auth().put(body.toString().toRequestBody(json)).build())
    }

    /** Operator's lead choice after upload: restore | new | none. Returns (leadId, leadName). */
    fun setLead(clientId: String, action: String, name: String?): Pair<String?, String?> {
        val body = JSONObject().put("action", action).put("name", name)
        val o = exec(Request.Builder().url(url("calls/$clientId/lead")).auth().post(body.toString().toRequestBody(json)).build())
        return o.optStringOrNull("leadId") to o.optStringOrNull("leadName")
    }

    data class AppLatest(val versionCode: Int, val versionName: String, val sha256: String)

    /** Serverdagi eng yangi ilova versiyasi. */
    fun appLatest(): AppLatest {
        val o = exec(Request.Builder().url(url("app/latest")).auth().get().build())
        return AppLatest(o.optInt("versionCode"), o.optString("versionName"), o.optString("sha256"))
    }

    /** Yangi APK'ni [dest] ga yuklab oladi. */
    fun downloadApk(dest: File) {
        http.newCall(Request.Builder().url(url("app/apk")).auth().get().build()).execute().use { r ->
            if (!r.isSuccessful) throw ApiException(r.code, "Yangilanishni yuklab bo'lmadi (${r.code})")
            dest.outputStream().use { out -> r.body!!.byteStream().copyTo(out) }
        }
    }

    /** Which uploaded calls are safely stored in Telegram (only those may be deleted from the phone). */
    fun storedIds(clientIds: List<String>): Set<String> {
        if (clientIds.isEmpty()) return emptySet()
        val body = JSONObject().put("clientIds", JSONArray(clientIds))
        val o = exec(Request.Builder().url(url("calls/status")).auth().post(body.toString().toRequestBody(json)).build())
        val arr = o.optJSONArray("stored") ?: return emptySet()
        return (0 until arr.length()).map { arr.getString(it) }.toSet()
    }
}
