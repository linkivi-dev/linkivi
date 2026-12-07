plugins {
    id("com.android.application")
}

// Numéro de la construction de la CI : chaque APK a sa version (1.0.123), visible dans les réglages cachés et dans Réglages › Players.
val build = System.getenv("GITHUB_RUN_NUMBER")?.toIntOrNull() ?: 0

// Fichiers produits : app/build/outputs/apk/release/Linkivi-1.0.<build>-release.apk
base { archivesName.set("Linkivi-1.0.$build") }

android {
    namespace = "com.linkivi.player"
    compileSdk = 36

    defaultConfig {
        applicationId = "com.linkivi.player"
        minSdk = 28
        targetSdk = 36
        versionCode = 1 + build
        versionName = "1.0.$build"

        // Adresse de Linkivi, modifiable ensuite dans les réglages cachés : ./gradlew assembleRelease -PserverUrl=https://…
        val serverUrl = (project.findProperty("serverUrl") as String?) ?: "https://app.linkivi.duckdns.org"
        buildConfigField("String", "SERVER_URL", "\"$serverUrl\"")
    }

    buildFeatures { buildConfig = true }

    // Clé de signature gardée hors du dépôt (secrets de la CI, ADR 0023) ; sans elle, l'APK est signé en debug, pour l'essai seulement.
    val keystore = System.getenv("ANDROID_KEYSTORE")?.takeIf { it.isNotEmpty() && file(it).exists() }
    signingConfigs {
        if (keystore != null) {
            create("release") {
                storeFile = file(keystore)
                storePassword = System.getenv("ANDROID_KEYSTORE_PASSWORD")
                keyAlias = System.getenv("ANDROID_KEY_ALIAS")
                keyPassword = System.getenv("ANDROID_KEY_PASSWORD")
            }
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = signingConfigs.findByName("release") ?: signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies {
    testImplementation("junit:junit:4.13.2")
}
