# What has changed

This is the project history for the next Codex session. The update dialog reads available-version notes from GitHub Releases and the installed-version changelog from the executable’s embedded resource.

## Current baseline

- The latest published version is **v1.0**. See the [release](https://github.com/windowsinsanity/Insanity_Toolbox/releases/tag/v1.0) for the ZIP, SHA-256 file, initial-release changelog, and source commit. Local v1.0 test builds can be ahead of the published ZIP.
- The v1.0 release tag identifies the original baseline. The current v1.0 ZIP was built from newer source. Read the release description for the ZIP’s build commit, or clone main for ongoing development.
- A temporary v1.1 release verified startup detection, the hosted changelog, download and checksum verification, file replacement, and restart in an isolated copy. The temporary release and tag were removed. The [hosted dry run](https://github.com/windowsinsanity/Insanity_Toolbox/actions/runs/52806138271) then selected **v1.1**, built and packaged it, and skipped publishing. GitHub still lists **v1.0** as latest.

## Implemented and fixed

| Area | What’s in the current build | Useful commits |
| --- | --- | --- |
| GitHub releases | GitHub Actions builds a portable ZIP and SHA-256 file. Manual runs can pick the next version automatically, accept release notes and run in dry-run mode. | c8cfef3, 285a9fa |
| In-app update | Check for updates sits beside Monitor. The compact dialog shows the installed changelog or the newer GitHub release notes and Install. The app verifies the ZIP, replaces its files and restarts. | 17d5f38 |
| Startup and desktop | A second launch restores the existing window. Close exits Toolbox. The five-second splash begins the GitHub check and shows the result at or after 70%. A newer version appears in green. | 17d5f38 |
| Dashboard and About | Both share brighter theme-colored waves and glow. The white logo looks left, right, then blinks in a four-second loop when Windows animations are enabled. Crimson, 90% interface scaling and a 928 × 759 window are the defaults. | 17d5f38 |
| Local Help and cleanup | Local Help is a themed guide. Cache Cleanup animates the scan and has one confirmed Clean button per category. Temp uses a 24-hour cutoff, other caches use seven days, and open files and NTLite mount folders are skipped. | Current v1.0 refresh |
| App Library and Downloads | Each catalog app has an Install button. Installed apps offer a confirmed uninstall when Windows allows it. Store and Xbox PC App use the Microsoft Store WinGet source. The queue shows app names, progress when available, and a green check on success. Uninstall waits for Windows to stop listing the app. | 17d5f38 |
| Drivers | Device drivers offers Driver Booster Portable as the sole portable tool. It supports opening installed copies and deleting managed folders and matching shortcuts after confirmation, including read-only files and folders. Graphics Drivers detects display adapters and links to official AMD, NVIDIA, and Intel tools. | 17d5f38 |
| Windows and network tools | The app includes staged Windows tweaks, four direct Windows controls, DNS lookups and comparisons, per-adapter DNS handling, and a live speed test with Stop. The speed gauge now eases between samples. Chart points retain their time positions and the final average is kept out of the live trace. | c8cfef3, 48d6da7 |

Windows & Gaming can reset supported tweaks that are already on at startup. Off stages a Windows 11 Pro reference value or clears the individual override. Review shows the exact edits, and applying saves the prior state for Restore. Values already matching the reference are labeled Windows default. The v1.0 self-test covered apply, reset, undo, and rollback. The main-PC test opened and canceled the reset preview for tweak 001 with the live registry value unchanged.

## How to keep this current

After a meaningful change, add a short entry with what changed from the user’s point of view, the commit, how it was tested, and any remaining limitation. For release work, record the version and whether the ZIP was published, refreshed at the same version, or tested and removed. Keep machine-specific diagnostics in local notes, outside the repo.
