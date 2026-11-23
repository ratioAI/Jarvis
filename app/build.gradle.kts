import org.jetbrains.kotlin.gradle.dsl.JvmTarget

plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.android)
    alias(libs.plugins.kotlin.compose)
}

android {
    namespace = "de.ratio.jarvis"
    compileSdk = 36

    defaultConfig {
        applicationId = "de.ratio.jarvis"
        minSdk = 31
        targetSdk = 36
        versionCode = 1
        versionName = "0.1.0"
    }

    // Fester Test-Schlüssel im Repo: Jeder Build trägt dieselbe Signatur, dadurch lassen sich
    // neue Versionen über die alte installieren, ohne die App vorher zu löschen.
    // Nur für Testversionen in einem privaten Repo – kein Schlüssel für eine Veröffentlichung.
    signingConfigs {
        getByName("debug") {
            storeFile = rootProject.file("keystore/ratiojarvis-test.jks")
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

    buildFeatures {
        compose = true
    }
}

kotlin {
    compilerOptions {
        jvmTarget.set(JvmTarget.JVM_17)
    }
}

dependencies {
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.material3)
    implementation(libs.kotlinx.coroutines.android)
    implementation(libs.porcupine.android)
}
