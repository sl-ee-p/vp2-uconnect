package com.slp.vp2companion

import android.app.Application
import com.slp.navlink.CompanionEngine
import com.slp.navlink.MockRouteProvider
import com.slp.navlink.TransportKind

/**
 * Holds the companion engine for the process. S0 runs it only while the app process lives (no foreground
 * service yet: that arrives with the real PCF transport, which needs a connectedDevice service).
 */
class CompanionApp : Application() {
    lateinit var provider: MockRouteProvider
        private set
    lateinit var engine: CompanionEngine
        private set

    override fun onCreate() {
        super.onCreate()
        provider = MockRouteProvider(speedup = 1.0)
        engine = CompanionEngine(provider)
        engine.useTransport(TransportKind.SIMULATOR)
        engine.run()
    }
}
