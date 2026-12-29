# Insanity Toolbox

Insanity Toolbox is a Windows 11 utility for Insanity Pro Superlite. It runs on x64 with .NET Framework 4.8.

After reinstalling Windows or starting a new Codex session, see the [project handoff](codex/README.md).

## Build locally

On Windows, run build.ps1 in PowerShell from the repository folder. The default local version is v1.0. To build a different version, pass -Release v1.1. Open the executable in bin and keep its companion files together.

Toolbox runs once per Windows user and session. Opening it again restores the existing window. Shortcuts to a Toolbox page open that page in the running app. The administrator option for machine tweaks restarts Toolbox with approval.

## Releases

Open **Actions → Build and release Toolbox → Run workflow** on main. The workflow selects the next version from Git tags, builds it, and publishes a ZIP and its SHA-256 file. Select **dry_run** to build without creating a tag or release. Add a changelog in the **release_notes** input, or include a matching file in the release-notes folder. GitHub generates notes if neither is supplied.

The sequence is v1.0, v1.1 through v1.5, v2.1 through v2.5, then v3.0 through v3.5, v4.0 through v4.5, and so on. Releases use v3.0-style tags. Toolbox renders an available version as v.3.0 in its update notice.

You can also push an explicit version tag. The build uses the selected tag for the displayed version and Windows file metadata.

    git tag v1.1
    git push origin v1.1

Toolbox checks the latest published release on startup. **Check for updates** sits beside Monitor and becomes an update notice when a newer version is available. Click the notice to read the changelog and choose **Install**. Toolbox verifies the release ZIP against GitHub’s SHA-256 digest, replaces the app files, and restarts. The installation folder must be writable. You can also check manually under **About Toolbox → Check for updates**. Private releases require Git Credential Manager to be signed in with access to this repository. Toolbox uses that sign-in for GitHub API requests without storing its own copy of the credential.
