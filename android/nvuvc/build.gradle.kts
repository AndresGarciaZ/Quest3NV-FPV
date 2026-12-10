// nvuvc: Android library (-> nvuvc-release.aar) that owns the USB UVC camera.
import java.util.Properties

plugins {
    id("com.android.library")
}

// Machine-specific paths live in the git-ignored local.properties (see README "Building from source").
val localProps = Properties().apply {
    rootProject.file("local.properties").takeIf { it.exists() }?.inputStream()?.use { load(it) }
}

android {
    namespace = "com.nv.uvc"
    compileSdk = 36          // installed in Unity's SDK (platforms 34/36/37)

    // The NDK ships inside the Unity install, not in the SDK's ndk/ folder.
    ndkPath = localProps.getProperty("nv.ndk.dir")
        ?: error("Set nv.ndk.dir=<Unity AndroidPlayer>/NDK in android/local.properties")
    ndkVersion = "27.2.12479018"   // must equal the NDK at ndkPath (Unity 6000.6.12f1 ships 27.2)

    defaultConfig {
        minSdk = 32          // matches the Unity build's min API
        ndk { abiFilters += "arm64-v8a" }   // Quest 3 is 64-bit ARM only
        consumerProguardFiles("consumer-rules.pro")
        // AGP stamps the AAR with "consumers must compile against >= our compileSdk (36)".
        // Unity's Gradle project compiles against 34 and we use nothing newer, so say so.
        aarMetadata { minCompileSdk = 34 }
    }

    externalNativeBuild {
        cmake {
            path = file("src/main/cpp/CMakeLists.txt")
            version = "3.22.1"   // the CMake bundled in Unity's SDK
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies {
    // Local JVM unit tests (src/test): run on the PC, no device needed.
    testImplementation("junit:junit:4.13.2")
}
