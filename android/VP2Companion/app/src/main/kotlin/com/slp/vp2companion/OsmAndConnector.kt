package com.slp.vp2companion

import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.content.ServiceConnection
import android.content.pm.PackageManager
import android.os.Handler
import android.os.HandlerThread
import android.os.IBinder
import android.view.KeyEvent
import com.slp.navlink.Diagnostics
import com.slp.navlink.MonoClock
import com.slp.navlink.OsmAndDirection
import com.slp.navlink.OsmAndLink
import com.slp.navlink.OsmAndProvider
import com.slp.navlink.OsmAndRouteInfo
import net.osmand.aidlapi.IOsmAndAidlCallback
import net.osmand.aidlapi.IOsmAndAidlInterface
import net.osmand.aidlapi.gpx.AGpxBitmap
import net.osmand.aidlapi.info.AppInfoParams
import net.osmand.aidlapi.logcat.OnLogcatMessageParams
import net.osmand.aidlapi.navigation.ADirectionInfo
import net.osmand.aidlapi.navigation.ANavigationUpdateParams
import net.osmand.aidlapi.navigation.OnVoiceNavigationParams
import net.osmand.aidlapi.search.SearchResult

/**
 * Binds OsmAnd's documented AIDL service V2 (net.osmand.aidl.OsmandAidlServiceV2) and feeds [OsmAndProvider]
 * (docs/47). Two readings are used: the navigation-update callback (turn type + distance, event driven) and
 * getAppInfo() polled once per second (names, roundabout exit, remaining time/distance). OsmAnd only answers after
 * the user allows this app in OsmAnd's own permission dialog ("navigation" and "location" groups).
 * All AIDL calls run on one worker thread; the binding lives as long as the source is selected, not the activity.
 */
class OsmAndConnector(
    private val context: Context,
    private val provider: OsmAndProvider,
    private val clock: MonoClock,
    private val diag: Diagnostics,
) {
    data class Installed(val pkg: String, val versionName: String, val versionCode: Long)

    companion object {
        /** Play/F-Droid paid, free and nightly builds; the first installed one is used. */
        val PACKAGES = listOf("net.osmand.plus", "net.osmand", "net.osmand.dev")
        const val ACTION_SERVICE_V2 = "net.osmand.aidl.OsmandAidlServiceV2"
        const val ACTION_REQUEST_PERMISSIONS = "net.osmand.aidl.REQUEST_PERMISSIONS"
        const val EXTRA_GROUPS = "groups"
        const val EXTRA_GRANTED_GROUPS = "granted_groups"
        val GROUPS = arrayOf("navigation", "location")
        private const val POLL_MS = 1000L
        private const val REREGISTER_MS = 5000L
        private val REBIND_MS = longArrayOf(1000, 2000, 5000, 10000)
    }

    private val thread = HandlerThread("osmand-aidl").apply { start() }
    private val worker = Handler(thread.looper)
    private val main = Handler(context.mainLooper)

    @Volatile var installed: Installed? = null
        private set
    @Volatile var serviceFound = false
        private set
    @Volatile private var api: IOsmAndAidlInterface? = null
    @Volatile private var active = false
    private var bound = false
    private var callbackId = -1L
    private var lastRegisterTry = -1L
    private var rebindIndex = 0
    private var navAllowed = false
    private var locationAllowed = false
    private var refusalLogged = false

    private val callback = object : IOsmAndAidlCallback.Stub() {
        override fun updateNavigationInfo(info: ADirectionInfo?) {
            if (info != null) provider.onDirection(clock.nowMs(), OsmAndDirection(info.distanceTo, info.turnType))
        }
        override fun onSearchComplete(resultSet: MutableList<SearchResult>?) {}
        override fun onUpdate() {}
        override fun onAppInitialized() {}
        override fun onGpxBitmapCreated(bitmap: AGpxBitmap?) {}
        override fun onContextMenuButtonClicked(buttonId: Int, pointId: String?, layerId: String?) {}
        override fun onVoiceRouterNotify(params: OnVoiceNavigationParams?) {}
        override fun onKeyEvent(params: KeyEvent?) {}
        override fun onLogcatMessage(params: OnLogcatMessageParams?) {}
    }

    private val connection = object : ServiceConnection {
        override fun onServiceConnected(name: ComponentName, binder: IBinder) {
            log("service connected: ${name.className}")
            rebindIndex = 0
            worker.post {
                api = IOsmAndAidlInterface.Stub.asInterface(binder)
                callbackId = -1
                lastRegisterTry = -1L
                navAllowed = false
                locationAllowed = false
                refusalLogged = false
                provider.setLink(OsmAndLink.CONNECTED)
                worker.removeCallbacks(poll)
                worker.post(poll)
            }
        }

        // OsmAnd's process died or was closed; the binding stays and Android reconnects when it can.
        override fun onServiceDisconnected(name: ComponentName) {
            log("service disconnected (OsmAnd closed or killed)")
            worker.post {
                api = null
                callbackId = -1
                worker.removeCallbacks(poll)
                provider.setLink(OsmAndLink.DISCONNECTED, "service disconnected")
            }
        }

        override fun onBindingDied(name: ComponentName) {
            log("binding died (OsmAnd updated or force-stopped); rebinding")
            worker.post {
                api = null
                worker.removeCallbacks(poll)
                provider.setLink(OsmAndLink.DISCONNECTED, "binding died")
            }
            unbind()
            scheduleRebind()
        }

        override fun onNullBinding(name: ComponentName) {
            log("OsmAnd refused the binding (null binder)")
            provider.setLink(OsmAndLink.ERROR, "null binding")
        }
    }

    private val poll = object : Runnable {
        override fun run() {
            if (!active) return
            val a = api ?: return
            try {
                val now = clock.nowMs()
                if (callbackId < 0 && (lastRegisterTry < 0 || now - lastRegisterTry >= REREGISTER_MS)) {
                    lastRegisterTry = now
                    val params = ANavigationUpdateParams().apply { setSubscribeToUpdates(true) }
                    callbackId = a.registerForNavigationUpdates(params, callback)
                    val wasAllowed = navAllowed
                    navAllowed = callbackId >= 0
                    if (navAllowed) log("registered for navigation updates (id $callbackId)")
                    else if (wasAllowed || !refusalLogged) log("navigation updates refused ($callbackId): not allowed in OsmAnd")
                    refusalLogged = !navAllowed
                }
                val info: AppInfoParams? = a.appInfo
                if (locationAllowed != (info != null)) log(if (info != null) "getAppInfo answered" else "getAppInfo refused (null)")
                locationAllowed = info != null
                if (info != null) provider.onRouteInfo(clock.nowMs(), routeInfo(info))
                val missing = buildList {
                    if (!navAllowed) add("navigation")
                    if (!locationAllowed) add("location")
                }
                if (missing.isEmpty()) provider.setLink(OsmAndLink.CONNECTED)
                else provider.setLink(OsmAndLink.NO_PERMISSION, "not allowed: " + missing.joinToString())
            } catch (e: Exception) {
                // DeadObjectException arrives before onServiceDisconnected; keep polling until that callback.
                log("AIDL call failed: ${e.javaClass.simpleName} ${e.message.orEmpty()}")
            }
            worker.postDelayed(this, POLL_MS)
        }
    }

    /** turnInfo keys from OsmAnd's ExternalApiHelper (PARAM_NT_*), prefixes "current_" and "next_". */
    private fun routeInfo(p: AppInfoParams): OsmAndRouteInfo {
        val t = p.turnInfo
        return OsmAndRouteInfo(
            routeCalculated = p.destinationLocation != null,
            hasPosition = p.lastKnownLocation != null,
            leftTimeS = p.leftTime,
            leftDistanceM = p.leftDistance,
            currentName = t?.getString("current_turn_name"),
            nextTurn = t?.getString("next_turn_type"),
            nextDistanceM = t?.getInt("next_turn_distance", -1) ?: -1,
            nextName = t?.getString("next_turn_name"),
            nextLanes = t?.getString("next_turn_lanes"),
        )
    }

    /** Test A: which OsmAnd is installed and whether it resolves the documented V2 service. */
    fun discover(): Installed? {
        val pm = context.packageManager
        val found = PACKAGES.firstNotNullOfOrNull { pkg ->
            try {
                val info = pm.getPackageInfo(pkg, 0)
                Installed(pkg, info.versionName.orEmpty(), info.longVersionCode)
            } catch (e: PackageManager.NameNotFoundException) {
                null
            }
        }
        installed = found
        serviceFound = found != null && pm.queryIntentServices(serviceIntent(found.pkg), 0).isNotEmpty()
        return found
    }

    private fun serviceIntent(pkg: String) = Intent(ACTION_SERVICE_V2).setPackage(pkg)

    /** Intent for OsmAnd's own permission dialog (AidlPermissionRequestActivity); start it for a result. */
    fun permissionIntent(): Intent? = installed?.let {
        Intent(ACTION_REQUEST_PERMISSIONS).setPackage(it.pkg).putExtra(EXTRA_GROUPS, GROUPS)
    }

    /** OsmAnd 5.5+ has the permission dialog; 5.4 only has the on/off switch in its Connected apps screen. */
    fun hasPermissionDialog(): Boolean = permissionIntent()?.let { context.packageManager.resolveActivity(it, 0) != null } ?: false

    /** After the permission dialog: try registering again at once. */
    fun recheck() = worker.post {
        lastRegisterTry = -1L
        worker.removeCallbacks(poll)
        worker.post(poll)
    }

    fun start() {
        if (active) return
        active = true
        val found = discover()
        if (found == null) {
            provider.setLink(OsmAndLink.NOT_INSTALLED, "no OsmAnd package")
            log("OsmAnd not installed")
            return
        }
        log("found ${found.pkg} ${found.versionName} (${found.versionCode}); V2 service ${if (serviceFound) "present" else "missing"}")
        bind()
    }

    private fun bind() {
        val pkg = installed?.pkg ?: return
        provider.setLink(OsmAndLink.BINDING)
        bound = try {
            context.bindService(serviceIntent(pkg), connection, Context.BIND_AUTO_CREATE)
        } catch (e: SecurityException) {
            log("bindService: ${e.message}")
            false
        }
        if (!bound) {
            provider.setLink(OsmAndLink.ERROR, "bindService refused")
            log("bindService returned false")
            scheduleRebind()
        }
    }

    private fun unbind() {
        if (bound) {
            try { context.unbindService(connection) } catch (_: IllegalArgumentException) {}
            bound = false
        }
    }

    private fun scheduleRebind() {
        if (!active) return
        val delay = REBIND_MS[minOf(rebindIndex++, REBIND_MS.size - 1)]
        main.postDelayed({ if (active && !bound) bind() }, delay)
    }

    /** Unsubscribe (documented: subscribeToUpdates=false with the callback id) and unbind. */
    fun stop() {
        if (!active) return
        active = false
        main.removeCallbacksAndMessages(null)
        worker.removeCallbacksAndMessages(null)
        val a = api
        val id = callbackId
        worker.post {
            if (a != null && id >= 0) {
                try {
                    val params = ANavigationUpdateParams().apply { setSubscribeToUpdates(false); setCallbackId(id) }
                    a.registerForNavigationUpdates(params, callback)
                    log("unregistered navigation updates (id $id)")
                } catch (e: Exception) {
                    log("unregister failed: ${e.javaClass.simpleName}")
                }
            }
            api = null
            callbackId = -1
        }
        unbind()
        provider.setLink(OsmAndLink.DISCONNECTED, "source stopped")
    }

    private fun log(text: String) = diag.log(clock.nowMs(), "osmand: $text")
}
