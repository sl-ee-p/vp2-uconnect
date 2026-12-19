// Pure-Kotlin NavLink v1 core: protocol, phone endpoint, reference unit client, display/layout
// ports, transports and the mock provider. No android.* imports (kept testable on the JVM).
plugins {
    id("com.android.library")
}

android {
    namespace = "com.slp.navlink"
    compileSdk = 36

    defaultConfig {
        minSdk = 29
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    testOptions {
        unitTests.all {
            // Cross-implementation checks locate the shared corpus and the C#/Python tools from here.
            it.systemProperty("vp2.repoRoot", rootProject.projectDir.resolve("../..").canonicalPath)
            it.systemProperty("vp2.outDir", layout.buildDirectory.dir("crosscheck").get().asFile.path)
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

dependencies {
    api(project(":pcf"))
    testImplementation("junit:junit:4.13.2")
}
