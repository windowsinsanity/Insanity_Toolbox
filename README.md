# Insanity Toolbox

Insanity Toolbox is a Windows 11 utility for Insanity Pro Superlite. It runs on x64 with .NET Framework 4.8.

## Build locally

On Windows, run build.ps1 in PowerShell from the repository folder. The default local version is v1.0. To build a different version, pass -Release v1.1. Open the executable in bin and keep its companion files together.

## Releases

Push a version tag such as v1.1 to build and publish a ZIP and its SHA-256 file through GitHub Actions. The workflow uses the tag for the displayed version and Windows file metadata.

    git tag v1.1
    git push origin v1.1

Toolbox checks the latest published release on startup and offers a link when a newer version is available. You can also check manually under **About Toolbox**. Private releases require Git Credential Manager to be signed in with access to this repository. Toolbox uses that sign-in for the GitHub API request without storing its own copy of the credential. Release installation is manual.
