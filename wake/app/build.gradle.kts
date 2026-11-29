import org.jetbrains.kotlin.gradle.dsl.JvmTarget

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

android {
    namespace = "de.ratio.wake"
    compileSdk = 36

    defaultConfig {
        applicationId = "de.ratio.wake"
        minSdk = 31
        targetSdk = 36
        versionCode = 1
        versionName = "0.1.0"

        // Nur 64-Bit-ARM: hält die APK klein (ONNX Runtime bringt sonst vier Architekturen mit).
        ndk {
            abiFilters += "arm64-v8a"
        }
    }

    // Derselbe feste Test-Schlüssel wie RatioJarvis: neue Versionen lassen sich über die alte
    // installieren. Nur für Testversionen, kein Schlüssel für eine Veröffentlichung.
    signingConfigs {
        getByName("debug") {
            storeFile = rootProject.file("../keystore/ratiojarvis-test.jks")
            storePassword = "ratiojarvis"
            keyAlias = "ratiojarvis"
            keyPassword = "ratiojarvis"
        }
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

    testOptions {
        unitTests.isReturnDefaultValues = true
    }
}

kotlin {
    compilerOptions {
        jvmTarget.set(JvmTarget.JVM_17)
    }
}

dependencies {
    implementation("com.microsoft.onnxruntime:onnxruntime-android:1.22.0")

    testImplementation("junit:junit:4.13.2")
    // Gleiche API wie die Android-Variante, bringt aber die native Bibliothek für den
    // Build-Rechner mit. Damit läuft der Detektor-Test ohne Handy.
    testImplementation("com.microsoft.onnxruntime:onnxruntime:1.22.0")
}
