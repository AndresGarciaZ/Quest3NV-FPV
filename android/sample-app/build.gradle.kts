// Flat 2D test app: proves the camera path on the Quest before Unity is involved.
plugins {
    id("com.android.application")
}

android {
    namespace = "com.nv.sample"
    compileSdk = 36

    defaultConfig {
        applicationId = "com.nv.sample"
        minSdk = 32
        targetSdk = 34          // Horizon OS v204 is Android 14
        versionCode = 1
        versionName = "0.1"
        ndk { abiFilters += "arm64-v8a" }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies {
    implementation(project(":nvuvc"))
}
