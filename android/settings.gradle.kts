pluginManagement {
    repositories {
        google {
            content {
                includeGroupByRegex("androidx?\\..*")
                includeGroupByRegex("com\\.android(\\..*)?|com\\.google\\.(android|testing)(\\..*)?")
            }
        }
        mavenCentral()
        gradlePluginPortal()
    }
}

dependencyResolutionManagement {
    repositoriesMode = RepositoriesMode.FAIL_ON_PROJECT_REPOS
    repositories {
        google {
            content {
                includeGroupByRegex("androidx?\\..*")
                includeGroupByRegex("com\\.android(\\..*)?|com\\.google\\.(android|testing)(\\..*)?")
            }
        }
        mavenCentral()
    }
}

rootProject.name = "Remoices"
include("link", "pc", "phone", "testing")

// La app necesita el SDK de Android. Sin él, lo demás se compila y se prueba igual.
if (System.getenv("ANDROID_HOME") != null || file("local.properties").exists()) include("app")
