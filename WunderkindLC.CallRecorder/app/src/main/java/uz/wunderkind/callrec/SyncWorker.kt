package uz.wunderkind.callrec

import android.content.Context
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.util.concurrent.TimeUnit

/**
 * One sync pass: read new call-log entries → match each with Samsung's recording → upload meta + audio →
 * ask the server which recordings are safely stored in Telegram → delete local copies older than N days.
 * The phone never deletes a recording the server has not confirmed (status STORED).
 */
class SyncWorker(ctx: Context, params: WorkerParameters) : CoroutineWorker(ctx, params) {

    override suspend fun doWork(): Result = withContext(Dispatchers.IO) {
        val ctx = applicationContext
        val prefs = Prefs(ctx)
        if (!prefs.loggedIn) return@withContext Result.success()
        runCatching { CallLogScanner.scan(ctx, prefs) }

        val api = Api(prefs)
        val now = System.currentTimeMillis()
        var failed = false

        for (call in CallStore.all(ctx).filter { it.status == CallStatus.PENDING || it.status == CallStatus.ERROR }) {
            if (!prefs.loggedIn) break
            val endedAt = call.startedAt + call.durationSec * 1000L
            var file = call.filePath?.let { java.io.File(it) }?.takeIf { it.exists() }
            if (file == null && call.direction != "missed" && call.durationSec > 0 && Recordings.canRead(ctx)) {
                file = Recordings.find(prefs, call)
                // Samsung writes the file a few seconds after hang-up; wait up to 3 minutes before sending without audio.
                if (file == null && now - endedAt < 180_000) continue
            }
            try {
                val res = api.upload(call, file)
                CallStore.update(ctx, call.id) {
                    it.filePath = file?.absolutePath
                    it.fileSize = file?.length() ?: 0
                    it.leadId = res.optStringOrNull("leadId")
                    it.leadName = res.optStringOrNull("leadName")
                    it.status = if (file == null) CallStatus.SKIPPED else CallStatus.UPLOADED
                    it.error = null
                }
                prefs.lastUploadAt = System.currentTimeMillis()
            } catch (e: ApiException) {
                failed = true
                CallStore.update(ctx, call.id) { it.status = CallStatus.ERROR; it.error = e.message; it.attempts++ }
                if (e.status == 401) break
            } catch (e: Exception) {
                failed = true
                CallStore.update(ctx, call.id) { it.status = CallStatus.ERROR; it.error = "Internet yo'q yoki server javob bermadi"; it.attempts++ }
            }
        }

        // Which uploaded recordings are already in the Telegram channel?
        val waiting = CallStore.all(ctx).filter { it.status == CallStatus.UPLOADED }.map { it.id }
        if (waiting.isNotEmpty() && prefs.loggedIn) {
            runCatching { api.storedIds(waiting) }.onSuccess { stored ->
                stored.forEach { id -> CallStore.update(ctx, id) { it.status = CallStatus.STORED } }
            }
        }

        // Ilova yangilanishi (6 soatda bir).
        Updater.checkIfDue(ctx)

        // Automatic cleanup of confirmed recordings.
        runCatching { Recordings.delete(ctx, Recordings.cleanable(ctx, prefs.cleanupDays)) }

        if (failed) Result.retry() else Result.success()
    }

    companion object {
        private const val PERIODIC = "callrec-periodic"
        private const val NOW = "callrec-now"

        private fun constraints(prefs: Prefs) = Constraints.Builder()
            .setRequiredNetworkType(if (prefs.wifiOnly) NetworkType.UNMETERED else NetworkType.CONNECTED)
            .build()

        /** Every 15 minutes (WorkManager minimum) — catches anything missed by the call-end trigger. */
        fun schedulePeriodic(ctx: Context) {
            val req = PeriodicWorkRequestBuilder<SyncWorker>(15, TimeUnit.MINUTES)
                .setConstraints(constraints(Prefs(ctx))).build()
            WorkManager.getInstance(ctx).enqueueUniquePeriodicWork(PERIODIC, ExistingPeriodicWorkPolicy.UPDATE, req)
        }

        /** Right after a call (with a short delay so the recording file is finished) or from the "Yuborish" button. */
        fun runNow(ctx: Context, delaySec: Long = 0) {
            val req = OneTimeWorkRequestBuilder<SyncWorker>()
                .setInitialDelay(delaySec, TimeUnit.SECONDS)
                .setConstraints(constraints(Prefs(ctx))).build()
            WorkManager.getInstance(ctx).enqueueUniqueWork(NOW, ExistingWorkPolicy.REPLACE, req)
        }
    }
}
