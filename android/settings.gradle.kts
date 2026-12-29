pluginManagement {
    repositories {
        mavenCentral()
        gradlePluginPortal()
        google {
            content {
                includeGroupByRegex("androidx?\\..*")
                includeGroupByRegex("com\\.(android|google)(\\..*)?")
            }
        }
    }
}

dependencyResolutionManagement {
    repositoriesMode = RepositoriesMode.FAIL_ON_PROJECT_REPOS
    repositories {
        mavenCentral()
        google {
            content {
                includeGroupByRegex("androidx?\\..*")
                includeGroupByRegex("com\\.(android|google)(\\..*)?")
            }
        }
    }
}

rootProject.name = "RemoteDevices"
include("link", "pc", "phone", "testing")

// La app necesita el SDK de Android. Sin él, lo demás se compila y se prueba igual.
if (System.getenv("ANDROID_HOME") != null || file("local.properties").exists()) include("app")
