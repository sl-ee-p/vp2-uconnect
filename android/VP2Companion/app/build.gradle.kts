plugins {
    id("com.android.application")
}

android {
    namespace = "com.slp.vp2companion"
    compileSdk = 36

    defaultConfig {
        applicationId = "com.slp.vp2companion"
        // 29: owner phones run Android 11+ (API 30) and 16 (API 36); 29 keeps the emulator images usable.
        minSdk = 29
        targetSdk = 36
        versionCode = 10
        versionName = "0.4.5"
    }

    buildTypes {
        release {
            isMinifyEnabled = false
        }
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
    implementation(project(":navlink"))
    implementation(project(":osmand-api"))
    implementation("androidx.appcompat:appcompat:1.8.0")
    implementation("androidx.activity:activity-ktx:1.13.0")
    implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.11.0")
    implementation("com.google.android.material:material:1.14.0")

    testImplementation("junit:junit:4.13.2")
}
