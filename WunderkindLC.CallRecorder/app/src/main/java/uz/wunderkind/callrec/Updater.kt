package uz.wunderkind.callrec

import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.Settings
import androidx.core.app.NotificationCompat
import androidx.core.content.FileProvider
import java.io.File
import java.security.MessageDigest

/**
 * O'z-o'zini yangilash: CRM'ga yangi APK yuklanadi → ilova (6 soatda bir yoki «Tekshirish» bilan) uni yuklab oladi,
 * SHA-256 ni tekshiradi va «Yangilanish tayyor — o'rnatish» bildirishnomasini chiqaradi. Android sideload ilovani
 * so'roqsiz o'rnatmaydi — bitta «O'rnatish» bosish SHART (birinchi marta «Noma'lum ilovalarga ruxsat» ham).
 */
object Updater {
    private const val CHECK_EVERY_MS = 6 * 3600_000L
    private const val CHANNEL = "updates"
    private const val NOTIF_ID = 77

    fun currentCode(): Int = BuildConfig.VERSION_CODE
    fun currentLabel(): String = "${BuildConfig.VERSION_NAME} (${BuildConfig.VERSION_CODE})"

    private fun apkFile(ctx: Context) = File(File(ctx.cacheDir, "updates").apply { mkdirs() }, "update.apk")

    /** Yuklab olingan, o'rnatishga tayyor yangi versiya nomi (yo'q bo'lsa null). */
    fun readyVersion(ctx: Context): String? {
        val p = Prefs(ctx)
        return if (p.updateReadyCode > currentCode() && apkFile(ctx).exists()) p.updateReadyName else null
    }

    fun canInstall(ctx: Context): Boolean = ctx.packageManager.canRequestPackageInstalls()

    fun openInstallPermission(ctx: Context) = ctx.startActivity(
        Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:${ctx.packageName}"))
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
    )

    /** Fon tekshiruvi (SyncWorker): 6 soatda bir martadan ko'p emas. */
    fun checkIfDue(ctx: Context) {
        val p = Prefs(ctx)
        if (System.currentTimeMillis() - p.lastUpdateCheck < CHECK_EVERY_MS) return
        runCatching { check(ctx) }
    }

    /** Serverdan tekshiradi; yangisi bo'lsa yuklab oladi. Natija — foydalanuvchiga matn. */
    fun check(ctx: Context): String {
        val p = Prefs(ctx)
        p.lastUpdateCheck = System.currentTimeMillis()
        val api = Api(p)
        val latest = api.appLatest()
        if (latest.versionCode <= currentCode()) {
            p.updateReadyCode = 0
            apkFile(ctx).delete()
            return "Eng yangi versiya o'rnatilgan"
        }
        if (readyVersion(ctx) != null && p.updateReadyCode == latest.versionCode) {
            notifyReady(ctx); return "Yangi versiya ${latest.versionName} tayyor"
        }
        val tmp = File(apkFile(ctx).parentFile, "download.tmp")
        api.downloadApk(tmp)
        if (!sha256(tmp).equals(latest.sha256, ignoreCase = true)) {
            tmp.delete(); throw IllegalStateException("Yuklangan fayl buzilgan — keyinroq qayta urinadi")
        }
        tmp.renameTo(apkFile(ctx).also { it.delete() })
        p.updateReadyCode = latest.versionCode
        p.updateReadyName = latest.versionName
        notifyReady(ctx)
        return "Yangi versiya ${latest.versionName} yuklab olindi"
    }

    fun installIntent(ctx: Context): Intent {
        val uri = FileProvider.getUriForFile(ctx, "${ctx.packageName}.files", apkFile(ctx))
        return Intent(Intent.ACTION_VIEW).setDataAndType(uri, "application/vnd.android.package-archive")
            .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
    }

    /** «O'rnatish»: ruxsat bo'lmasa — avval ruxsat ekrani. */
    fun install(ctx: Context) {
        if (!canInstall(ctx)) openInstallPermission(ctx) else ctx.startActivity(installIntent(ctx))
    }

    private fun notifyReady(ctx: Context) {
        val nm = ctx.getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel(CHANNEL, "Ilova yangilanishi", NotificationManager.IMPORTANCE_DEFAULT))
        val open = PendingIntent.getActivity(
            ctx, 1, Intent(ctx, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
        )
        nm.notify(NOTIF_ID, NotificationCompat.Builder(ctx, CHANNEL)
            .setSmallIcon(android.R.drawable.stat_sys_download_done)
            .setContentTitle("Yangilanish tayyor")
            .setContentText("Versiya ${Prefs(ctx).updateReadyName} — o'rnatish uchun bosing")
            .setContentIntent(open).setAutoCancel(true).build())
    }

    private fun sha256(f: File): String {
        val md = MessageDigest.getInstance("SHA-256")
        f.inputStream().use { s -> val buf = ByteArray(64 * 1024); while (true) { val n = s.read(buf); if (n < 0) break; md.update(buf, 0, n) } }
        return md.digest().joinToString("") { "%02x".format(it) }
    }
}
