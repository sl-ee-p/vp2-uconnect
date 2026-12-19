// Pure-Kotlin phone side of the VP2 PCF link (docs/53, docs/54): SLIP framing, a minimal IPv4/TCP endpoint,
// the PCF HTTP contract and a virtual VP2 for off-car tests. No android.* imports and no Bluetooth.
// Independent of :navlink; NavLink plugs in through PcfRouter's route handler.
plugins {
    id("com.android.library")
}

android {
    namespace = "com.slp.pcf"
    compileSdk = 36

    defaultConfig {
        minSdk = 29
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

dependencies {
    testImplementation("junit:junit:4.13.2")
}
