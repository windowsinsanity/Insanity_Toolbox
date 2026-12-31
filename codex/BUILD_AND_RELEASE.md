# Build, test and release

## Build from a clean clone

Use Windows with .NET Framework 4.8 and Windows PowerShell 5.1 or PowerShell 7. In the repository root:

    .\build.ps1 -Release v1.0

The build checks the bundled extractor’s SHA-256 and writes bin\Insanity Toolbox.exe. The supplied release tag determines the app’s displayed version and executable metadata. The default local build is v1.0.

## Test before shipping

Run a local smoke test from the repository root:

    $exe = (Resolve-Path -LiteralPath 'bin\Insanity Toolbox.exe').Path
    $test = Start-Process -FilePath $exe -ArgumentList '--self-test' -PassThru -Wait
    $test.ExitCode
    Get-Content -LiteralPath 'bin\test-results\result.txt' -Encoding utf8

Exit code 0 means the tests passed. On failure, read bin\test-results\error.txt. Keep local test files out of commits and distributable ZIPs.

- Use --self-test --network-test to exercise the live speed test and DNS diagnostics when network behavior changes.
- Use --self-test --live-release-check to verify the GitHub release lookup with the current account.
- Use --self-test --driver-download-test only when changing the portable download flow. It downloads the configured packages and tests extraction and shortcuts in the test folder without launching them.
- Verify visual changes in the app. Test risky Windows modifications separately and only when authorized.

## Release workflow

Open **Actions → Build and release Toolbox → Run workflow** on main. A normal run selects the next version, builds it, and publishes a ZIP and SHA-256 file. Use **dry_run** to build without creating a tag or release. Supply **release_notes** or add release-notes/<tag>.md for the changelog shown in the app. Pushing an explicit version tag also triggers a release.

The sequence is v1.0, then v1.1–v1.5, v2.1–v2.5, v3.0–v3.5, v4.0–v4.5, and so on. Keep tags in the v1.1 format. The update notice can render the label as v.1.1.

### Write a changelog

Create a Markdown file named after the release tag, such as release-notes/v1.1.md. Commit it to main before dispatching the release workflow. You can also paste notes into **release_notes**. That input overrides the file and is written before compilation so the published notes and embedded installed-version changelog agree. If neither is provided, GitHub generates hosted notes and the build has no embedded changelog.

Use short, concrete bullets under headings like these:

    ## Added
    - Name the new feature and tell the user where to find it.

    ## Changed
    - Describe a visible change users might notice.

    ## Fixed
    - State what was broken and how it behaves now.

Omit empty headings. The workflow passes the notes to GitHub, and the Toolbox update dialog shows the published release body. After publishing, verify the release version, changelog, ZIP and SHA-256 file. If you are testing with a temporary version, remember that a normal release is visible to users until it is removed or replaced.

After the user finishes reviewing an authorized temporary release test, remove its release and tag. Cancel any queued tag-triggered workflow specific to that test. Verify that the previous stable release is latest and the next workflow run selects the expected version.

- For a same-version refresh, keep the published version and tag. Rebuild the same version, verify the ZIP and checksum, and refresh both release assets when the user asks. Record the source commit used for the refreshed ZIP in the release notes.
- Commit and push requested source changes to main. Verify the remote commit and the current release independently. A push to main does not publish a new version by itself.
- The in-app updater uses the latest published GitHub release and verifies the ZIP’s published SHA-256. For the private repo, Git Credential Manager supplies credentials on the user’s PC. Never place tokens in source, release assets or notes.
- Installing a release needs a writable Toolbox folder. Portable desktop tests can use an isolated folder so they leave the user’s everyday copy alone.
- The Windows ISO and NTLite build are separate workflows. Do not include them in Toolbox releases.
