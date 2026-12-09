package uz.wunderkind.callrec

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.Handler
import android.os.IBinder
import android.os.Looper
import android.provider.Settings
import android.telephony.TelephonyManager
import androidx.core.app.NotificationCompat
import androidx.core.content.ContextCompat
import kotlin.concurrent.thread

/**
 * Always-on (foreground) watcher: listens for call state changes.
 *  • ringing / dialing → caller-ID card (lead name, stage, last note) over the dialer;
 *  • hang-up → result sheet (optional) and a sync shortly after, when Samsung has finished writing the file.
 */
class CallMonitorService : Service() {
    private val main = Handler(Looper.getMainLooper())
    private var lastState = TelephonyManager.EXTRA_STATE_IDLE
    private var lastNumber: String? = null
    private var callStart = 0L
    private var overlay: CallerIdOverlay? = null

    private val receiver = object : BroadcastReceiver() {
        override fun onReceive(ctx: Context, intent: Intent) {
            when (intent.action) {
                @Suppress("DEPRECATION")
                Intent.ACTION_NEW_OUTGOING_CALL -> {
                    intent.getStringExtra(Intent.EXTRA_PHONE_NUMBER)?.let { lastNumber = it; showCallerId(it) }
                }
                TelephonyManager.ACTION_PHONE_STATE_CHANGED -> onState(
                    intent.getStringExtra(TelephonyManager.EXTRA_STATE) ?: return,
                    @Suppress("DEPRECATION") intent.getStringExtra(TelephonyManager.EXTRA_INCOMING_NUMBER),
                )
            }
        }
    }

    private fun onState(state: String, number: String?) {
        if (!number.isNullOrBlank()) lastNumber = number
        when (state) {
            TelephonyManager.EXTRA_STATE_RINGING -> lastNumber?.let { showCallerId(it) }
            TelephonyManager.EXTRA_STATE_OFFHOOK -> if (lastState == TelephonyManager.EXTRA_STATE_IDLE) {
                callStart = System.currentTimeMillis()
            }
            TelephonyManager.EXTRA_STATE_IDLE -> if (lastState != TelephonyManager.EXTRA_STATE_IDLE) onCallEnded()
        }
        lastState = state
    }

    private fun onCallEnded() {
        overlay?.hide()
        val prefs = Prefs(this)
        if (!prefs.loggedIn) return
        val talked = callStart > 0
        val num = lastNumber
        callStart = 0
        lastNumber = null
        if (talked && prefs.showResultSheet && (num == null || phoneKey(num) !in prefs.personalNumbers)) {
            // The call log row appears a moment after IDLE — the sheet scans for it itself.
            main.postDelayed({
                runCatching {
                    startActivity(Intent(this, ResultActivity::class.java).putExtra(ResultActivity.EXTRA_NUMBER, num)
                        .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
                }
            }, 1500)
        }
        SyncWorker.runNow(this, delaySec = 20)
    }

    private fun showCallerId(number: String) {
        val prefs = Prefs(this)
        if (!prefs.loggedIn || !prefs.showCallerId || !Settings.canDrawOverlays(this)) return
        if (phoneKey(number) in prefs.personalNumbers) return
        thread {
            val info = runCatching { Api(prefs).lookup(number) }.getOrNull()
            main.post {
                if (overlay == null) overlay = CallerIdOverlay(this)
                overlay?.show(number, info)
            }
        }
    }

    override fun onCreate() {
        super.onCreate()
        startAsForeground()
        val filter = IntentFilter().apply {
            addAction(TelephonyManager.ACTION_PHONE_STATE_CHANGED)
            @Suppress("DEPRECATION") addAction(Intent.ACTION_NEW_OUTGOING_CALL)
        }
        ContextCompat.registerReceiver(this, receiver, filter, ContextCompat.RECEIVER_EXPORTED)
        SyncWorker.schedulePeriodic(this)
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int = START_STICKY

    override fun onDestroy() {
        runCatching { unregisterReceiver(receiver) }
        overlay?.hide()
        super.onDestroy()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    private fun startAsForeground() {
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(
            NotificationChannel(CHANNEL, "Qo'ng'iroqlarni kuzatish", NotificationManager.IMPORTANCE_MIN)
        )
        val open = PendingIntent.getActivity(
            this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE,
        )
        val n: Notification = NotificationCompat.Builder(this, CHANNEL)
            .setSmallIcon(android.R.drawable.ic_menu_call)
            .setContentTitle("Wunderkind qo'ng'iroqlar")
            .setContentText("Qo'ng'iroqlar CRM'ga yuborilmoqda")
            .setOngoing(true)
            .setContentIntent(open)
            .build()
        if (Build.VERSION.SDK_INT >= 34) {
            startForeground(1, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE)
        } else {
            startForeground(1, n)
        }
    }

    companion object {
        private const val CHANNEL = "monitor"

        fun start(ctx: Context) {
            if (!Prefs(ctx).loggedIn) return
            runCatching { ContextCompat.startForegroundService(ctx, Intent(ctx, CallMonitorService::class.java)) }
        }

        fun stop(ctx: Context) {
            ctx.stopService(Intent(ctx, CallMonitorService::class.java))
        }
    }
}

/** Restarts the watcher after reboot / app update. */
class BootReceiver : BroadcastReceiver() {
    override fun onReceive(ctx: Context, intent: Intent) {
        if (intent.action == Intent.ACTION_BOOT_COMPLETED || intent.action == Intent.ACTION_MY_PACKAGE_REPLACED) {
            CallMonitorService.start(ctx)
            SyncWorker.schedulePeriodic(ctx)
        }
    }
}
