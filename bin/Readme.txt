# Insanity Toolbox

Local guide for Windows 11 - Insanity Pro

## Getting started

Keep the Toolbox files together and launch Insanity Toolbox.exe. The app opens once per Windows session. Launch it again to restore the existing window.

- Dashboard shows the running Windows build, system hardware, live performance and missing drivers.
- Search with Ctrl + K. Press Enter to open the first match or Esc to clear the search.
- Monitor opens the floating performance panel. The title-bar refresh button reloads system information and rechecks App Installer.
- Settings changes the theme, interface size and desktop options. Dashboard and About Toolbox share the theme and follow the Windows animation preference.

## Toolbox updates

Select Check for updates beside Monitor or open About Toolbox. When an update is available, open the notice to review its version and changelog, then select Install.

- The installer verifies the release ZIP, replaces the Toolbox files and restarts the app. Keep the installation folder writable for in-app updates.
- Private releases require Git Credential Manager to be signed in to GitHub with access to the release repository.
- Finish active downloads and review pending tweaks before installing an update.

## Apps and drivers

Use Install beside an app in App Library, then follow its progress in Downloads. Windows Apps contains Microsoft Store and Xbox PC App.

- WinGet actions depend on Microsoft App Installer and the installed WinGet version. Paid software requires its own license.
- Downloads shows queued apps, download progress when available, and installation status.
- Graphics Drivers shows your graphics hardware and links to official AMD, NVIDIA, and Intel tools.
- Driver Booster Portable downloads, extracts and creates a desktop shortcut. Its Uninstall button removes the Toolbox-managed copies and shortcuts.
- To use an offline driver package, choose its extracted INF folder. Review the hardware matches before approving installation with PnPUtil.

## Windows tools

- Internet & DNS measures download, upload, HTTPS latency and jitter. DNS lookup shows resolved addresses on request and can compare response times from public resolvers.
- Adapter DNS lets you choose IPv4, IPv6 or both. Toolbox saves the previous configuration when applying a change. Use Restore previous DNS for the same adapter and address family.
- Accounts & Updates can rename a local account without renaming its profile folder. The optional update policy can be undone with Restore policy. A managed policy can take precedence.
- Cache Cleanup scans Temp files older than 24 hours and other cache files older than seven days. It skips files in use, linked paths, and NTLite mount folders. Use Preview files to inspect the results, then choose Clean on the category you want to recycle.
- Event Logs displays recent warnings and errors. Power & Sleep shows available modes, and Compact OS reports Windows compression or manages an approved data folder.
- Right-click Menu adds an optional desktop submenu. Remove it before moving or deleting the Toolbox folder.

## Tweaks and recovery

Review each change before applying it. The toolbox includes staged tweaks, individual Windows controls and read-only diagnostics.

- Find a setting by name or number in Windows & Gaming. Select Details to see where it applies and what value will change.
- Stage changes, then use Review & apply. The Admin button restarts Toolbox with administrator approval. Some Windows changes take effect after sign-out or restart.
- Turning off a tweak that was already on stages a reset. Review the Windows 11 Pro reference value or the override being cleared. Toolbox saves the previous value so you can undo the reset. A setting marked Windows default already matches the reference.
- Use Restore to preview saved originals. Some changes depend on the active power plan, selected adapter or selected game; pick the same target when restoring.
- About This PC can export a report. Review device details and addresses before sharing it.
- Open About Toolbox → Activity and preferences to find logs and local settings. Undo active changes before removing backups.

## Requirements

Windows 11 x64 with .NET Framework 4.8 and Windows PowerShell 5.1. Some pages also require Windows management services, App Installer, Store components or performance counters.

Portable archive extraction uses Igor Pavlov's public-domain 7zr.exe from the LZMA SDK 26.06. See https://www.7-zip.org/sdk.html.
