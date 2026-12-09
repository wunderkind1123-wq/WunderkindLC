package uz.wunderkind.callrec

import android.content.Context

/** App settings and the login session. */
class Prefs(ctx: Context) {
    private val p = ctx.getSharedPreferences("callrec", Context.MODE_PRIVATE)

    var serverUrl: String
        get() = p.getString("serverUrl", DEFAULT_SERVER) ?: DEFAULT_SERVER
        set(v) = p.edit().putString("serverUrl", v.trim().trimEnd('/')).apply()

    var deviceToken: String?
        get() = p.getString("deviceToken", null)
        set(v) = p.edit().putString("deviceToken", v).apply()

    var operatorName: String?
        get() = p.getString("operatorName", null)
        set(v) = p.edit().putString("operatorName", v).apply()

    /** Only calls after this moment are picked up (set at first login — old history is not uploaded). */
    var lastScanAt: Long
        get() = p.getLong("lastScanAt", 0)
        set(v) = p.edit().putLong("lastScanAt", v).apply()

    var lastUpdateCheck: Long
        get() = p.getLong("lastUpdateCheck", 0)
        set(v) = p.edit().putLong("lastUpdateCheck", v).apply()

    var updateReadyCode: Int
        get() = p.getInt("updateReadyCode", 0)
        set(v) = p.edit().putInt("updateReadyCode", v).apply()

    var updateReadyName: String
        get() = p.getString("updateReadyName", "") ?: ""
        set(v) = p.edit().putString("updateReadyName", v).apply()

    var lastUploadAt: Long
        get() = p.getLong("lastUploadAt", 0)
        set(v) = p.edit().putLong("lastUploadAt", v).apply()

    var wifiOnly: Boolean
        get() = p.getBoolean("wifiOnly", false)
        set(v) = p.edit().putBoolean("wifiOnly", v).apply()

    /** Delete uploaded recordings from the phone after N days (0 = never). */
    var cleanupDays: Int
        get() = p.getInt("cleanupDays", 7)
        set(v) = p.edit().putInt("cleanupDays", v).apply()

    var showResultSheet: Boolean
        get() = p.getBoolean("showResultSheet", true)
        set(v) = p.edit().putBoolean("showResultSheet", v).apply()

    var showCallerId: Boolean
        get() = p.getBoolean("showCallerId", true)
        set(v) = p.edit().putBoolean("showCallerId", v).apply()

    /** Numbers (digits only) that are never uploaded. */
    var personalNumbers: Set<String>
        get() = p.getStringSet("personal", emptySet()) ?: emptySet()
        set(v) = p.edit().putStringSet("personal", v).apply()

    /** Kuzatiladigan SIM (`PhoneAccountHandle.id`); bo'sh — hamma SIM. */
    var trackedSim: String
        get() = p.getString("trackedSim", "") ?: ""
        set(v) = p.edit().putString("trackedSim", v).apply()

    var trackedSimLabel: String
        get() = p.getString("trackedSimLabel", "") ?: ""
        set(v) = p.edit().putString("trackedSimLabel", v).apply()

    /** User-picked recordings folder (empty = auto-detect). */
    var recordingsDir: String
        get() = p.getString("recordingsDir", "") ?: ""
        set(v) = p.edit().putString("recordingsDir", v).apply()

    val loggedIn get() = !deviceToken.isNullOrBlank()

    fun logout() = p.edit().remove("deviceToken").remove("operatorName").apply()

    companion object {
        const val DEFAULT_SERVER = "https://lc.wunderkindedu.uz"
    }
}

/** Digits only, last 9 (Uzbek national number) — the same rule the server uses to match leads. */
fun phoneKey(raw: String?): String {
    val d = raw.orEmpty().filter { it.isDigit() }
    return if (d.length > 9) d.takeLast(9) else d
}
