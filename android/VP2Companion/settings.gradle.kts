pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

dependencyResolutionManagement {
    repositories {
        google()
        mavenCentral()
    }
}

rootProject.name = "VP2Companion"
include(":pcf")
include(":navlink")
include(":app")
include(":osmand-api")
