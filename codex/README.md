# Insanity Toolbox handoff

Give Codex this folder after a Windows reinstall or when starting a new chat about Toolbox. It explains what to recover and where to make changes.

## Project

Insanity Toolbox is a standalone Windows 11 x64 desktop utility for **Windows 11 - Insanity Pro**. It uses C# and WPF on .NET Framework 4.8. The dashboard reports the running PC. Other pages cover apps, drivers, network diagnostics, cache cleanup, and staged Windows tweaks. About Toolbox contains the local guide and update controls.

The canonical source is the private [windowsinsanity/Insanity_Toolbox repository](https://github.com/windowsinsanity/Insanity_Toolbox). GitHub Actions builds and publishes the Toolbox ZIP. The [release page](https://github.com/windowsinsanity/Insanity_Toolbox/releases) is the source for published downloads. The refreshed **v1.0** ZIP and the main PC build were verified against source commit [17d5f38](https://github.com/windowsinsanity/Insanity_Toolbox/commit/17d5f38). The next regular release is **v1.1**.

- [Project map](PROJECT_MAP.md) groups the main source files by feature.
- [Change history](CHANGE_HISTORY.md) records what was implemented, fixed and tested.
- [Build and release guide](BUILD_AND_RELEASE.md) covers rebuilding, tests, publishing and changelogs.
- [Where to pick up next](NEXT.md) lists suggested next steps and a checklist for future changes.
- [Local user guide](../bin/Readme.txt) is the same guide opened by **About Toolbox → Local help**.

## Recover after reinstalling Windows

1. Sign in to the GitHub account that has access to the private repo. Use Git Credential Manager for the Toolbox updater on this machine.
2. Clone the repo and use its latest main branch for future work.

       git clone https://github.com/windowsinsanity/Insanity_Toolbox.git
       cd Insanity_Toolbox

3. For everyday use, grab the ZIP from GitHub Releases, extract it into a writable folder, and run Insanity Toolbox.exe from that folder. For development, build from the clone. See the build guide for both paths.
4. Start Codex in the clone and ask it to read AGENTS.md and this folder before working on a fix or feature. Describe what you want changed and whether the same-version ZIP should be refreshed or a new release should be created.

## What is backed up

The repo holds the Toolbox source, Insanity logo, icon generator, required build assets, user guide, tests, and GitHub release workflow. Those tracked files survive a reinstall once pushed. Published ZIP files are on GitHub Releases.

- The Windows ISO, NTLite working files, VM disks, and old local test folders are separate. Back up any of those you want to keep.
- Toolbox appearance, presets, logs, and Toolbox-managed portable apps live under %LOCALAPPDATA%\Insanity Toolbox. The Downloads page tracks app installs and uninstalls through WinGet. Shortcuts and extracted apps are local to the machine.
- Some tweak originals, adapter DNS backups, and the update policy backup are stored in the registry under SOFTWARE\Insanity Toolbox in the relevant Windows user or machine hive. Use the app’s restore controls on the original installation before removing active changes. Avoid importing old registry settings into a clean Windows installation unless you know what they do.
- Keep credentials, logs, PC reports, user data, downloaded third-party packages, and Windows images out of the repo.

## Preferences for future changes

- Follow the existing Insanity branding. The white logo and animated theme-aware banners are intentional. The numbered console was retired.
- Start with the requested change, preserve working behavior, and keep the Toolbox version on the current release unless the user asks for a version change.
- Validate the actual button or page when practical. Pushing a source fix to main and publishing a release are separate actions.
