package com.slp.vp2companion

import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.util.Log

/**
 * S1-PREP-2 (docs/61): start/stop the observe-only PCF listener without the activity, so it works on a locked phone
 * and on a running task (an `am start` with extras is not delivered to a running standard-mode activity).
 *   adb shell am broadcast -n com.slp.vp2companion/.ObserveControlReceiver -a com.slp.vp2companion.OBSERVE --es cmd stop
 * Guarded by android.permission.DUMP in the manifest (granted to the adb shell, not to apps); ignored in release builds.
 */
class ObserveControlReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val app = context.applicationContext as CompanionApp
        if (!app.debuggable || intent.action != ACTION) return
        val msg = when (intent.getStringExtra("cmd")) {
            "start" -> app.observe(true)
            "stop" -> app.observe(false)
            "status" -> "observe: ${app.observer?.snapshot() ?: "never started"}"
            // M4: start only from the open app (am start --es answer start); stop and status here.
            "answer-stop" -> app.answer(false)
            "answer-status" -> "answer: ${app.answerer?.snapshot() ?: "never started"}"
            else -> "observe: unknown cmd"
        }
        Log.i("VP2O", "control: $msg")
        resultData = msg
    }

    companion object { const val ACTION = "com.slp.vp2companion.OBSERVE" }
}
