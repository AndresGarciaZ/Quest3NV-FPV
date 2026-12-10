// Where Gradle finds *plugins* (the Android Gradle Plugin lives on Google's Maven).
pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}

// Where Gradle finds *library dependencies*. FAIL_ON_PROJECT_REPOS stops a
// module from quietly adding its own repositories.
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        google()
        mavenCentral()
    }
}

rootProject.name = "nv-android"

include(":nvuvc")
include(":sample-app")
