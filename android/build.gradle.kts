import org.gradle.api.tasks.testing.logging.TestExceptionFormat
import org.gradle.api.tasks.testing.logging.TestLogEvent
import org.jetbrains.kotlin.gradle.dsl.JvmTarget
import org.jetbrains.kotlin.gradle.dsl.KotlinJvmProjectExtension

plugins {
    // Los dos aquí para que Gradle los cargue juntos: el de Android usa las clases del de Kotlin.
    alias(libs.plugins.android.app) apply false
    alias(libs.plugins.kotlin.jvm) apply false
}

// Lo que no necesita Android se compila y se prueba en cualquier PC con Java.
subprojects {
    plugins.withId("org.jetbrains.kotlin.jvm") {
        extensions.configure<KotlinJvmProjectExtension> {
            compilerOptions {
                allWarningsAsErrors = true
                // Un Android de 2017 solo trae las clases de Java 8: así no compila lo que allí fallaría.
                jvmTarget = JvmTarget.JVM_1_8
                freeCompilerArgs.addAll("-Xjdk-release=1.8", "-Xsuppress-version-warnings")
            }
        }
        extensions.configure<JavaPluginExtension> {
            sourceCompatibility = JavaVersion.VERSION_1_8
            targetCompatibility = JavaVersion.VERSION_1_8
        }
        tasks.withType<Test>().configureEach {
            useJUnitPlatform()
            // Dice en el registro qué falló y por qué: en GitHub no se ve el informe.
            testLogging {
                events(TestLogEvent.FAILED)
                exceptionFormat = TestExceptionFormat.FULL
            }
            maxParallelForks = 2
            systemProperty("junit.jupiter.execution.timeout.default", "60 s")
            // Las pruebas contra el agente en C# usan el programa ya compilado, y se omiten si no está.
            val tests = rootDir.resolve("../tests")
            systemProperty("remoices.tests", tests.path)
            inputs.dir(tests.resolve("protocol"))
            inputs.files(fileTree(tests.resolve("Remoices.Interop/bin")) { include("**/Remoices.*.dll") })
        }
    }
}
