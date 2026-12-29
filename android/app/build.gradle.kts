import org.jetbrains.kotlin.gradle.dsl.JvmTarget
import org.w3c.dom.Element
import javax.xml.parsers.DocumentBuilderFactory

plugins {
    alias(libs.plugins.android.app)
}

// Una sola versión para todo RemoteDevices.
val version: String = DocumentBuilderFactory.newInstance().newDocumentBuilder()
    .parse(rootDir.resolve("../Directory.Build.props"))
    .getElementsByTagName("VersionPrefix").let { (it.item(0) as Element).textContent }

android {
    namespace = "remotedevices.mobile"
    compileSdk = 36

    defaultConfig {
        applicationId = "remotedevices.mobile"
        minSdk = 26
        targetSdk = 36
        versionName = version
        // 1.23.4 es 12304: Android solo deja instalar encima un número mayor.
        versionCode = version.split('.').fold(0) { code, part -> code * 100 + part.toInt() }
    }

    // La clave con la que se firma nunca está en el repositorio. Sin estas variables sale un APK sin firmar.
    val keyFile = providers.environmentVariable("REMOTEDEVICES_KEYSTORE").orNull
    if (keyFile != null) {
        signingConfigs.create("release") {
            storeFile = file(keyFile)
            storePassword = providers.environmentVariable("REMOTEDEVICES_KEYSTORE_PASSWORD").get()
            keyAlias = providers.environmentVariable("REMOTEDEVICES_KEY_ALIAS").get()
            keyPassword = storePassword
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
            signingConfig = signingConfigs.findByName("release")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    // Las licencias de lo que lleva dentro viajan con la app.
    sourceSets["main"].assets.srcDir("../../licenses/android")

    lint {
        warningsAsErrors = true
        abortOnError = true
        // Avisan de versiones más nuevas, y dependen del día en que se compile.
        disable += listOf("GradleDependency", "AndroidGradlePluginVersion", "NewerVersionAvailable", "OldTargetApi")
    }

    packaging.resources.excludes += listOf("META-INF/versions/**", "META-INF/*.kotlin_module", "org/bouncycastle/pqc/**/*.properties")
}

kotlin.compilerOptions {
    allWarningsAsErrors = true
    jvmTarget = JvmTarget.JVM_17
}

dependencies {
    implementation(project(":pc"))
    implementation(project(":phone"))
}
