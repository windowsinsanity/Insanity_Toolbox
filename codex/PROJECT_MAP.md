# Toolbox project map

| Area | Main files | What they do |
| --- | --- | --- |
| App shell | Shell.cs, Theme.xaml, ToolboxInstance.cs, StartupWindow.cs | WPF shell, navigation, search, single-instance activation, and the five-second landscape splash. |
| Branding and appearance | Dashboard.cs, DashboardBanner.cs, Monitor.cs, Insanity_Logo_Blink.gif, New-BrandIcon.ps1 | Theme settings, Dashboard and About banner waves and eye animation, monitoring, and icon generation. |
| Help | LocalHelp.cs, bin/Readme.txt | The themed Local Help dialog and the shipped guide it reads. The guide uses headings starting with two hash signs as section markers. |
| Network tools | Network.cs, AdapterDns.cs, bin/DNS.ps1, SpeedEngine.cs, SpeedView.cs | DNS and adapter controls, measured transfer samples, and the speed-test gauge and chart. SpeedEngine measures throughput. SpeedView animates it without changing the final result. |
| Apps, downloads and drivers | Software.cs, Transfers.cs, PortableDrivers.cs, 7zr.exe | App Library, WinGet queue and progress, installed-app checks, INF matching, graphics driver links, and Driver Booster extraction and removal. Transfers.cs provides shared file-transfer validation. |
| Other Windows tools | Windows.cs, bin/Insanity Admin.ps1 | Cache scan and preview, event logs, power, compression, account actions and update policy. |
| Tweaks | Catalog.cs, TweakEngine.cs, TweakNative.cs, TweakPanel.cs, TweakReview.cs, TweakActions.cs, Preferences.cs | Numbered tweak definitions, staged changes, backups, restore, presets, and the four direct Windows controls. |
| Toolbox updates | ToolboxUpdates.cs, InstallToolboxUpdate.cs, ApplyUpdate.ps1 | Finds newer GitHub releases, shows version and changelog, verifies and stages the package, swaps files, and restarts. |
| Build and publishing | build.ps1, app.manifest, .github/workflows/release.yml, Get-NextReleaseTag.ps1 | Compile the app, stamp the version into the executable, select a release version, and publish artifacts. |
| Tests | Verify.cs, DiagnosticsTests.cs, DashboardBannerTests.cs, TweakTests.cs | UI, theme and animation checks, speed and DNS diagnostics, archives and shortcut checks, and simulated tweak apply and restore. |

## Packaging contract

The current portable ZIP has five files at its root.

- Insanity Toolbox.exe
- Insanity Toolbox.ico
- Insanity Admin.ps1
- DNS.ps1
- Readme.txt

The blinking GIF, standalone extractor, update helper, and any version-matched changelog are embedded in the executable at build time. If you change the five-file list, review the GitHub workflow, the updater’s ZIP validation in InstallToolboxUpdate.cs, and the install and rollback lists in ApplyUpdate.ps1 together.
