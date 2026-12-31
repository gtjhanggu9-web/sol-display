plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

if (file("google-services.json").exists()) {
    apply(plugin = "com.google.gms.google-services")
}

android {
    namespace = "com.solstudio.sol_display"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // TODO: Specify your own unique Application ID (https://developer.android.com/studio/build/application-id.html).
        applicationId = "com.solstudio.sol_display"
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = flutter.minSdkVersion
        targetSdk = flutter.targetSdkVersion
        // Uses the version code from pubspec.yaml. When using split APKs, 1000 * ABI_VERSION
        // is added automatically by Flutter. (https://developer.android.com/studio/build/configure-apk-splits#configure-APK-versions)
        // You can force using the value of versionCode by specifying the `-P force-version-code-ignoring-abi=true`
        // flag during build.
        versionCode = flutter.versionCode
        versionName = flutter.versionName
        // Google AdMob official test App ID for dev; override via -PadmobAppId or ADMOB_ANDROID_APP_ID env for release builds.
        manifestPlaceholders["admobAppId"] = (project.findProperty("admobAppId") as String?)
            ?: System.getenv("ADMOB_ANDROID_APP_ID")?.takeIf { it.isNotBlank() }
            ?: "ca-app-pub-3940256099942544~3347511713"
    }

    signingConfigs {
        create("release") {
            val storeFilePath = System.getenv("SOL_UPLOAD_STORE_FILE")
            val storePwd = System.getenv("SOL_UPLOAD_STORE_PASSWORD")
            val keyAliasVal = System.getenv("SOL_UPLOAD_KEY_ALIAS") ?: "upload"
            val keyPwd = System.getenv("SOL_UPLOAD_KEY_PASSWORD") ?: storePwd
            if (!storeFilePath.isNullOrBlank() && !storePwd.isNullOrBlank()) {
                storeFile = file(storeFilePath)
                storePassword = "$storePwd"
                keyAlias = keyAliasVal
                keyPassword = "$keyPwd"
            }
        }
    }

    buildTypes {
        release {
            val hasReleaseKey = !System.getenv("SOL_UPLOAD_STORE_FILE").isNullOrBlank() &&
                !System.getenv("SOL_UPLOAD_STORE_PASSWORD").isNullOrBlank()
            signingConfig = if (hasReleaseKey) {
                signingConfigs.getByName("release")
            } else {
                signingConfigs.getByName("debug")
            }
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}
