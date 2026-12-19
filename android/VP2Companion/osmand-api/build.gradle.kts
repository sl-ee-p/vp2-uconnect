// OsmAnd's public AIDL client API ("OsmAnd-api", package net.osmand.aidlapi), copied unmodified from
// github.com/osmandapp/OsmAnd branch r5.5 (see NOTICE.md). Kept as its own module so the navigation
// provider can bind OsmAndAidlServiceV2 without touching the NavLink core or the transports.
plugins {
    id("com.android.library")
}

android {
    namespace = "net.osmand.aidlapi"
    compileSdk = 36

    defaultConfig {
        minSdk = 29
    }

    buildFeatures {
        aidl = true
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies {
    implementation("androidx.annotation:annotation:1.9.1")
}
