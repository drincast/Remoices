import org.jetbrains.kotlin.gradle.dsl.JvmTarget
import org.w3c.dom.Element
import javax.xml.parsers.DocumentBuilderFactory

plugins {
    alias(libs.plugins.android.app)
}

// Va aparte de la de los programas de PC: sube solo cuando cambia esta app.
val version: String = DocumentBuilderFactory.newInstance().newDocumentBuilder()
    .parse(rootDir.resolve("../Directory.Build.props"))
    .getElementsByTagName("AndroidVersion").let { (it.item(0) as Element).textContent }

android {
    namespace = "remoices.mobile"
    compileSdk = 36

    defaultConfig {
        applicationId = "remoices.mobile"
        minSdk = 26
        targetSdk = 36
        versionName = version
        // 1.23.4 es 12304: Android solo deja instalar encima un número mayor.
        versionCode = version.split('.').fold(0) { code, part -> code * 100 + part.toInt() }
    }

    // La clave con la que se firma nunca está en el repositorio. Sin estas variables sale un APK sin firmar.
    val keyFile = providers.environmentVariable("REMOICES_KEYSTORE").orNull
    if (keyFile != null) {
        signingConfigs.create("release") {
            storeFile = file(keyFile)
            storePassword = providers.environmentVariable("REMOICES_KEYSTORE_PASSWORD").get()
            keyAlias = providers.environmentVariable("REMOICES_KEY_ALIAS").get()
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
    sourceSets["main"].assets.directories.add("../../licenses/android")

    lint {
        warningsAsErrors = true
        abortOnError = true
        // Avisan de versiones más nuevas, y dependen del día en que se compile.
        disable += listOf("GradleDependency", "AndroidGradlePluginVersion", "NewerVersionAvailable", "OldTargetApi")
        // Pide una anotación de AndroidX, que la app no usa.
        disable += "UseRequiresApi"
    }

    // Las licencias de Bouncy Castle ya van en licenses/android.
    packaging.resources.excludes += listOf("META-INF/versions/**", "META-INF/*.kotlin_module", "META-INF/LICENSE.md", "org/bouncycastle/pqc/**/*.properties")
}

kotlin.compilerOptions {
    allWarningsAsErrors = true
    jvmTarget = JvmTarget.JVM_17
}

dependencies {
    implementation(project(":pc"))
    implementation(project(":phone"))
}
