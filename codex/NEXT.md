# Where to pick up next

There are no user-approved feature changes pending in this handoff. The items below are a suggested order when the user asks to continue. Start with their actual request and verify the current repo and release before assuming an old test still applies.

## When preparing the next release

1. Recheck the latest release and existing tags. The successful [dry run](https://github.com/windowsinsanity/Insanity_Toolbox/actions/runs/52806138271) selected v1.1 and built its ZIP with publishing skipped. Run another dry run if the workflow or tag list changes.
2. Write the changelog from the changes that will actually ship. Follow [Build and release](BUILD_AND_RELEASE.md). Avoid advertising proposed work or repeating items users already have in their refreshed v1.0 ZIP.
3. Test the upgrade in an isolated copy of the current five-file v1.0 package. Verify the notice, changelog, download and checksum, restart into the new version, and preserved local settings. Test rollback before changing the installer itself. Do not publish a test release or change the main release until the user authorizes that step.

## Practical fixes to consider

| Priority | Candidate | Where to start |
| --- | --- | --- |
| 1 | Check installation behavior in a fresh Windows VM. Test sign-in for private releases, the five-file package, toolbar update notice and offline launch. | ToolboxUpdates.cs, the published v1.0 ZIP, and the build guide. |
| 2 | Make update recovery clearer if users run Toolbox from a protected folder. Today in-app installation requires a writable folder. The protected-folder case directs users to a manual install. | InstallToolboxUpdate.cs and ApplyUpdate.ps1. |
| 3 | Check the speed gauge and trace on slow, fast and stalled connections if there are new reports of jerky motion. Keep the chart’s timestamp positions and exact final measurements intact. | SpeedEngine.cs, SpeedView.cs, and the network tests. |
| 4 | Verify a future Insanity Windows integration in a disposable VM when the user starts ISO work. Check shortcuts, .NET/WPF, administrator actions, and rollback from a clean Windows install. The ISO and NTLite work are separate from Toolbox. | The five-file Toolbox package and the separately backed-up Windows project. |

## For future feature or bug requests

- Identify the page or action involved and read the matching files in [Project map](PROJECT_MAP.md).
- Reproduce the reported behavior before editing. Keep the fix focused on the user’s request.
- Build and run the relevant test. For a UI change, exercise the normal button or page and check that its layout and theme still work. Label anything that could only be checked locally or in simulation.
- Push completed source changes to the repo when authorized, update [Change history](CHANGE_HISTORY.md) for meaningful changes, and report whether the download was refreshed. Leave the ISO alone unless the user requests ISO work.
