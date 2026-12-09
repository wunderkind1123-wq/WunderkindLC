plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

android {
    namespace = "uz.wunderkind.callrec"
    compileSdk = 35

    defaultConfig {
        applicationId = "uz.wunderkind.callrec"
        minSdk = 29
        targetSdk = 34
        // ⚠️ Har yangi versiyada versionCode +1 — telefonlar faqat KATTAROQ versionCode ga yangilanadi.
        versionCode = 2
        versionName = "1.1.0"
    }

    // ⚠️ YAGONA imzo kaliti: signing/wk-callrec.keystore (gitignore'da — ZAXIRASINI saqlang). Kalit almashsa,
    // telefondagi ilova yangilanmaydi (o'chirib qayta o'rnatish kerak bo'ladi).
    signingConfigs {
        create("wk") {
            storeFile = rootProject.file("signing/wk-callrec.keystore")
            storePassword = "android"
            keyAlias = "androiddebugkey"
            keyPassword = "android"
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = signingConfigs.getByName("wk")
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget = "17" }
    buildFeatures { buildConfig = true }
    buildFeatures { compose = true }
}

dependencies {
    implementation("androidx.core:core-ktx:1.13.1")
    implementation("androidx.activity:activity-compose:1.9.2")
    implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.8.6")
    implementation(platform("androidx.compose:compose-bom:2024.09.03"))
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.foundation:foundation")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.work:work-runtime-ktx:2.9.1")
    implementation("com.squareup.okhttp3:okhttp:4.12.0")
}
