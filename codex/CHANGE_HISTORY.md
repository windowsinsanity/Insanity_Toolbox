# What has changed

This is the internal project history for the next Codex session. The notes shown to users in the update dialog come from GitHub Releases.

## Current baseline

- The latest published version is **v1.0**. The v1.0 download has been refreshed in place. It includes the dashboard animations, matching About banner, themed Local Help, cache scan progress, and smooth speed test.
- The v1.0 release tag identifies the original baseline. The current v1.0 ZIP was built from newer source. Read the release description for the ZIP’s build commit, or clone main for ongoing development.
- A temporary v1.1 release verified that v1.0 detected a new version. A second isolated test verified the changelog, the Install button, the file swap and the restart into v1.1. The temporary releases and tags were removed. The next normal release is v1.1 if the tag list has not changed.

## Implemented and fixed

| Area | What’s in the current build | Useful commits |
| --- | --- | --- |
| GitHub releases | GitHub Actions builds a portable ZIP and SHA-256 file. Manual runs can pick the next version automatically, accept release notes and run in dry-run mode. | c8cfef3, 285a9fa |
| In-app update | Check for updates always appears beside Monitor. A newer release shows its version and changelog with an Install button. The app verifies the ZIP, replaces its files and restarts. The up-to-date dialog matches the app theme. | 285a9fa, 5f6d3f6, 2b2f4b6 |
| Startup and desktop | One Toolbox per user and Windows session. A second launch restores the existing window. The landscape splash uses a five-second teal-to-mint bar and the white logo blinks every two seconds. The desktop icon uses the same logo. | 555ff1b, c186b38, ee66318 |
| Dashboard and About | Both banners share theme-colored backgrounds, moving waves and a glow. The white logo blinks every two seconds when Windows animations are enabled. | f04227b, 90a5720 |
| Local Help and cleanup | Local Help is now a themed guide with current instructions. The numbered console was removed from the app and package. Cache Cleanup reports the current category and animated scan progress, then waits for the user to select and review files. | 90a5720 |
| Driver utilities | The Drivers page has Install buttons for Driver Booster Portable, Driver Easy Portable, and Snappy Driver Installer Lite. The app verifies packages, extracts using the bundled extractor, and creates shortcuts. Testing stopped before launching the utilities. | c8cfef3 |
| Windows and network tools | The app includes staged Windows tweaks, four direct Windows controls, DNS lookups and comparisons, per-adapter DNS handling, and a live speed test with Stop. The speed gauge now eases between samples. Chart points retain their time positions and the final average is kept out of the live trace. | c8cfef3, 48d6da7 |

## How to keep this current

After a meaningful change, add a short entry with what changed from the user’s point of view, the commit, how it was tested, and any remaining limitation. For release work, record the version and whether the ZIP was published, refreshed at the same version, or tested and removed. Keep machine-specific diagnostics in local notes, outside the repo.
