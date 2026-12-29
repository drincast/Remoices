plugins {
    alias(libs.plugins.kotlin.jvm)
}

// Ayudas para las pruebas de los demás módulos. No va dentro de la app.
dependencies {
    api(platform(libs.junit.bom))
    api(libs.junit.jupiter)
}
