plugins {
    alias(libs.plugins.kotlin.jvm)
}

dependencies {
    implementation(libs.bouncycastle.tls)
    testImplementation(project(":testing"))
    testRuntimeOnly(libs.junit.launcher)
}
