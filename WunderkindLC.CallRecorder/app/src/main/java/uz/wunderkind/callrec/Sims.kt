package uz.wunderkind.callrec

import android.content.Context
import android.telecom.TelecomManager

/**
 * Ikki SIM'li telefon: faqat TANLANGAN SIM'dagi qo'ng'iroqlar CRM'ga yuboriladi (egasining talabi, 2026-12-10).
 * Kalit — telecom `PhoneAccountHandle.id`: qo'ng'iroqlar jurnali har qatorda aynan shuni yozadi (`PHONE_ACCOUNT_ID`).
 */
data class SimOption(val id: String, val label: String)

object Sims {
    fun list(ctx: Context): List<SimOption> = runCatching {
        val tm = ctx.getSystemService(TelecomManager::class.java)
        @Suppress("MissingPermission")
        tm.callCapablePhoneAccounts.mapIndexed { i, h ->
            val acc = tm.getPhoneAccount(h)
            val name = acc?.label?.toString()?.takeIf { it.isNotBlank() } ?: "SIM ${i + 1}"
            val num = acc?.address?.schemeSpecificPart?.takeIf { it.isNotBlank() }
            val carrier = runCatching {
                @Suppress("MissingPermission")
                ctx.getSystemService(android.telephony.SubscriptionManager::class.java).activeSubscriptionInfoList
                    ?.getOrNull(i)?.carrierName?.toString()
            }.getOrNull()?.takeIf { it.isNotBlank() && it != name }
            val head = if (name.startsWith("SIM")) name else "SIM ${i + 1} · $name"
            SimOption(h.id, head + (carrier?.let { " · $it" } ?: "") + (num?.let { " · $it" } ?: ""))
        }
    }.getOrDefault(emptyList())

    /** true — bu qo'ng'iroq kuzatiladi. SIM tanlanmagan yoki jurnalda SIM yozilmagan bo'lsa — kuzatiladi. */
    fun tracked(prefs: Prefs, accountId: String?): Boolean =
        prefs.trackedSim.isBlank() || accountId.isNullOrBlank() || accountId == prefs.trackedSim
}
