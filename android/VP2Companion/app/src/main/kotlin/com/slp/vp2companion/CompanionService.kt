package com.slp.vp2companion

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder

/**
 * Keeps the companion process out of the cached/frozen state while the OsmAnd source is selected (docs/47 §5).
 * Measured on Android 16: with OsmAnd in front the app was frozen, and OsmAnd's synchronous navigation callback
 * into the frozen process made the system kill it ("Sync transaction while frozen"). The engine still lives in
 * CompanionApp; this service only holds the foreground state and shows that the companion is running.
 * Type specialUse; plus connectedDevice while the S0.4 PCF Bluetooth link is selected (needs BLUETOOTH_CONNECT).
 * S0.4: also runs while that link is selected, so the RFCOMM server survives the app going to the background.
 */
class CompanionService : Service() {
    companion object {
        private const val CHANNEL = "companion"
        private const val NOTIFICATION_ID = 1

        private const val EXTRA_BLUETOOTH = "bluetooth"

        /** [bluetooth]: the PCF Bluetooth link is in use, so the service also carries the connectedDevice type (S0.4). */
        fun start(context: Context, bluetooth: Boolean = false) {
            context.startForegroundService(Intent(context, CompanionService::class.java).putExtra(EXTRA_BLUETOOTH, bluetooth))
            startRequestedAt = android.os.SystemClock.elapsedRealtime()
            startPending = true
        }
        @Volatile var startRequestedAt = 0L
            private set

        /**
         * S1-PREP-2 (docs/61): a start has been requested but onStartCommand (startForeground) has not run yet.
         * Stopping in that window makes Android kill the app (ForegroundServiceDidNotStartInTimeException), so
         * CompanionApp defers stops while this is set.
         */
        @Volatile var startPending = false
            private set
        /** Between onStartCommand and onDestroy. */
        @Volatile var running = false
            private set
        fun stop(context: Context) = context.stopService(Intent(context, CompanionService::class.java))
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onDestroy() {
        running = false
        (application as CompanionApp).onServiceDestroyed() // S1-PREP-2: no observing without the service
        super.onDestroy()
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        val nm = getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel(CHANNEL, getString(R.string.service_channel), NotificationManager.IMPORTANCE_LOW))
        val open = PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val n = Notification.Builder(this, CHANNEL)
            .setSmallIcon(R.drawable.ic_launcher)
            .setContentTitle(getString(R.string.app_name))
            .setContentText(getString(R.string.service_text))
            .setContentIntent(open)
            .setOngoing(true)
            .build()
        // The specialUse type exists from API 34; older systems take the untyped call.
        val bt = intent?.getBooleanExtra(EXTRA_BLUETOOTH, false) == true
        if (Build.VERSION.SDK_INT >= 34) startForeground(NOTIFICATION_ID, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE or
            if (bt) ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE else 0)
        else if (bt) startForeground(NOTIFICATION_ID, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE)
        else startForeground(NOTIFICATION_ID, n)
        running = true
        startPending = false
        // Not sticky: after a kill the user reopens the app; a restart from the background is not allowed anyway.
        return START_NOT_STICKY
    }
}
