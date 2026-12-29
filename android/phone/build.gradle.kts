plugins {
    alias(libs.plugins.kotlin.jvm)
}

dependencies {
    api(project(":link"))
    testImplementation(project(":testing"))
    testRuntimeOnly(libs.junit.launcher)
}
