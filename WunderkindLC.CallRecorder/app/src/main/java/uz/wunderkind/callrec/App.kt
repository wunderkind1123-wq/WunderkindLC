package uz.wunderkind.callrec

import android.app.Application

class App : Application() {
    override fun onCreate() {
        super.onCreate()
        if (Prefs(this).loggedIn) {
            SyncWorker.schedulePeriodic(this)
            CallMonitorService.start(this)
        }
    }
}
