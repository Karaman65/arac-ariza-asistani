pluginManagement {
    repositories {
        google {
            content {
                includeGroupByRegex("com\\.android.*")
                includeGroupByRegex("com\\.google.*")
                includeGroupByRegex("androidx.*")
            }
        }
        mavenCentral()
        gradlePluginPortal()
    }
}
plugins {
    id("org.gradle.toolchains.foojay-resolver-convention") version "1.0.0"
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        google()
        mavenCentral()
    }
}

rootProject.name = "AracArizaAsistani"
include(":app")

// Unity 3D modülü (unity/export/unityLibrary). Unity'den dışa aktarılmadıysa uygulama 3D'siz derlenir.
val unityLibraryDir = file("unity/export/unityLibrary")
if (unityLibraryDir.isDirectory) {
    include(":unityLibrary")
    project(":unityLibrary").projectDir = unityLibraryDir
}
