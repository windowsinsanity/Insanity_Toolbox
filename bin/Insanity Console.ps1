param([switch]$SelfTest)
$ErrorActionPreference = 'Stop'
$runSelfTest = $SelfTest.IsPresent
$core = Join-Path $PSScriptRoot 'Console Data.ps1'
. $core -DefinitionsOnly
$script:Ended = $false
$script:Interactive = -not [Console]::IsOutputRedirected
$Host.UI.RawUI.WindowTitle = "Insanity Toolbox $script:Release"

function Line([string]$Text = '', [ConsoleColor]$Color = 'Gray') {
    if ($script:Interactive) { Write-Host $Text -ForegroundColor $Color }
    else { [Console]::WriteLine($Text) }
}

function Read-Option([string]$Prompt) {
    [Console]::Write("$Prompt > ")
    $value = [Console]::ReadLine()
    if ($null -eq $value) { $script:Ended = $true; return '' }
    $value.Trim()
}

function Confirm-Option([string]$Prompt) { (Read-Option "$Prompt [y/N]") -in 'y','yes' }
function Wait-ForMenu { if (-not $script:Ended) { [void](Read-Option 'Press Enter to return') } }

function Show-Header([string]$Section) {
    if ($script:Interactive) { Clear-Host }
    Line "  INSANITY TOOLBOX  /  $script:Release" Cyan
    Line '  Windows 11 - Insanity Pro Superlite' DarkGray
    Line '  ------------------------------------------------------------' DarkCyan
    Line "  Host: $script:Summary"
    $network = if ([Net.NetworkInformation.NetworkInterface]::GetIsNetworkAvailable()) { 'Network interface active' } else { 'No active network interface' }
    $winget = if (Get-WinGet) { 'WinGet detected' } else { 'WinGet unavailable' }
    Line "  $network  |  $winget" DarkGray
    Line
    if ($Section) { Line "  $Section" Cyan; Line }
}

function Show-MainMenu {
    Show-Header
    Line '  [1] Browsers'
    Line '  [2] Driver Updater'
    Line '  [3] Zips & Other Software'
    Line '  [4] Rename Account / Account Info'
    Line '  [5] Stop Automatic Windows Updates until 2099'
    Line
    Line '  [6] Runtimes & Windows Apps'
    Line '  [7] Tweaks'
    Line '  [8] System Info'
    Line '  [9] Log & Graphical Version'
    Line '  [0] Exit' DarkGray
    Line
}

function Get-SelectedIndices([string]$Answer, [int]$Count) {
    $indices = foreach ($part in ($Answer -split '[,\s]+')) {
        $index = 0
        if (-not [int]::TryParse($part,[ref]$index) -or $index -lt 1 -or $index -gt $Count) {
            throw "Choose numbers from 1 to $Count, separated by spaces or commas."
        }
        $index - 1
    }
    $indices | Select-Object -Unique
}

function Show-AppsMenu([string]$Title, [object[]]$Packages) {
    Show-Header $Title
    $installed = @(Get-InstalledAppNames)
    for ($i=0; $i -lt $Packages.Count; $i++) {
        $p = $Packages[$i]
        $state = if ($p.Pattern -and @($installed -match $p.Pattern).Count) { ' [detected]' } else { '' }
        Line ('  [{0}] {1}{2}' -f ($i+1),$p.Name,$state)
    }
    Line '  [0] Back'
    $manager = Get-WinGet
    if (-not $manager) { Line '  WinGet is unavailable. Official vendor pages will open instead.' Yellow }
    $answer = Read-Option 'Select package numbers'
    if (-not $answer -or $answer -eq '0') { return }
    $queue = @((Get-SelectedIndices $answer $Packages.Count) | ForEach-Object { $Packages[$_] })
    if (-not $manager) {
        $availableLinks = @($queue | Where-Object { $_.Url })
        if (-not $availableLinks.Count) { Show-WindowsMenu; return }
        foreach ($p in $availableLinks) { Start-Process $p.Url }
        return
    }
    foreach ($p in $queue) { Line "  $($p.Name) | $($p.Publisher) | $($p.Id)" }
    if (-not (Confirm-Option 'Install these packages from the WinGet catalog?')) { return }
    foreach ($p in $queue) {
        Write-ToolboxLog "Console WinGet install $($p.Id)"
        & $manager install --source winget --exact --id $p.Id --interactive --no-upgrade
        $code = $LASTEXITCODE
        Write-ToolboxLog ('WinGet exit code 0x{0:X8} for {1}' -f $code,$p.Id)
        if ($code -ne 0) { Line ('  Installer returned 0x{0:X8}.' -f $code) Yellow }
    }
    Wait-ForMenu
}

function Show-BrowsersMenu {
    Show-AppsMenu 'Browsers' $script:BrowserPackages
}

function Show-ArchivesMenu {
    Show-AppsMenu 'Zips & Other Software' $script:ArchivePackages
}

function Show-DriverUpdaterMenu {
    Show-Header 'Driver Updater'
    Line '  [1] Open driver app installers'
    Line '      Driver Booster, Driver Easy and Snappy Driver Installer Lite' DarkGray
    Line '  [4] Install offline driver packages'
    Line '  [0] Back'
    switch (Read-Option 'Select an option') {
        '1' { Start-Process -FilePath (Join-Path $PSScriptRoot 'Insanity Toolbox.exe') -ArgumentList '--drivers' }
        '4' { Show-DriversMenu }
    }
}

function Invoke-AdminMenuAction([string]$Action, [string]$AccountSid) {
    $adminScript = Join-Path $PSScriptRoot 'Insanity Admin.ps1'
    $arguments = @('-NoProfile','-ExecutionPolicy','RemoteSigned','-File',('"' + $adminScript + '"'),'-Action',$Action)
    if ($AccountSid) { $arguments += @('-AccountSid',$AccountSid) }
    $process = Start-Process (Join-Path $PSHOME 'powershell.exe') -ArgumentList $arguments -Verb RunAs -Wait -PassThru
    try { Write-ToolboxLog "Administrator action $Action returned $($process.ExitCode)." }
    finally { $process.Dispose() }
}

function Show-AccountMenu {
    Show-Header 'Rename Account / Account Info'
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    Line "  Signed in as: $($identity.Name)"
    $account = Get-LocalUser -SID $identity.User -ErrorAction SilentlyContinue
    if ($account -and $account.FullName) { Line "  Display name: $($account.FullName)" }
    Line
    Line '  [1] Change the local account display name'
    Line '  [2] Rename the local account sign-in name'
    Line '  [3] Open Windows account settings'
    Line '  [0] Back'
    switch (Read-Option 'Select an option') {
        { $_ -in '1','2' } {
            if (-not $account -or [string]$account.PrincipalSource -ne 'Local') {
                throw 'Use Windows account settings for Microsoft, work or school accounts.'
            }
            $action = if ($_ -eq '1') { 'DisplayName' } else { 'RenameAccount' }
            Invoke-AdminMenuAction $action $identity.User.Value
        }
        '3' { Start-Process 'ms-settings:yourinfo' }
    }
}

function Show-UpdateMenu {
    Show-Header 'Stop Automatic Windows Updates until 2099'
    if (-not (Get-Service wuauserv -ErrorAction SilentlyContinue)) {
        Line '  Windows Update is absent on this installation. There is no automatic update service to configure.'
        Wait-ForMenu
        return
    }
    $policy = Get-ItemProperty 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU' -Name NoAutoUpdate -ErrorAction SilentlyContinue
    if ($policy.NoAutoUpdate -eq 1) { Line '  The current policy disables automatic Windows Updates.' Yellow }
    Line '  [1] Yes - disable automatic updates until January 1, 2099'
    Line '  [2] No  - undo the Insanity policy, if applied'
    Line '  [0] Back'
    Line '  Manual updates remain available. Other management policies may override this setting.' DarkGray
    switch (Read-Option 'Select an option') {
        '1' {
            if (Confirm-Option 'This delays automatic security fixes. Apply this policy?') {
                Invoke-AdminMenuAction 'DisableUpdates'
            }
        }
        '2' {
            if (Confirm-Option 'Restore the previous Insanity update setting?') {
                Invoke-AdminMenuAction 'RestoreUpdates'
            }
        }
    }
}

function Show-RuntimesMenu {
    Show-Header 'Runtimes & Windows Apps'
    Line '  [1] Visual C++, .NET and legacy DirectX'
    Line '  [2] Microsoft Store, App Installer and WebView2'
    Line '  [0] Back'
    switch (Read-Option 'Select an option') {
        '1' { Show-AppsMenu 'Runtimes' @($script:Packages | Where-Object Publisher -eq Microsoft) }
        '2' { Show-WindowsMenu }
    }
}

function Show-ToolsMenu {
    Show-Header 'Log & Graphical Version'
    Line '  [1] View Log'
    Line '  [2] Open graphical version'
    Line '  [0] Back'
    switch (Read-Option 'Select an option') {
        '1' {
            if (Test-Path -LiteralPath $script:LogFile) {
                Start-Process (Join-Path $env:SystemRoot 'System32\notepad.exe') -ArgumentList ('"' + $script:LogFile + '"')
            } else { Line '  A log is created after an installation request or preference change.'; Wait-ForMenu }
        }
        '2' {
            Start-Process -FilePath (Join-Path $PSScriptRoot 'Insanity Toolbox.exe')
        }
    }
}

function Show-DriversMenu {
    Show-Header 'Offline Drivers'
    $devices = @(Get-MissingDriverDevices)
    if (-not $devices.Count) { Line '  Windows reports no present devices with a missing driver.'; Wait-ForMenu; return }
    foreach ($device in $devices) { Line "  - $($device.Name)" }
    $defaultFolder = Join-Path $PSScriptRoot 'Drivers'
    Line '  Enter a folder with extracted vendor INF files, or 0 to return.'
    if (Test-Path -LiteralPath $defaultFolder -PathType Container) { Line '  Press Enter to scan the bundled Drivers folder.' }
    $answer = Read-Option 'Driver folder'
    if ($script:Ended -or $answer -eq '0') { return }
    $folder = if ($answer) { [Environment]::ExpandEnvironmentVariables($answer.Trim('"')) } else { $defaultFolder }
    if (-not (Test-Path -LiteralPath $folder -PathType Container)) { throw 'The driver folder does not exist.' }
    $matchesFound = @(Find-DriverCandidates $folder $devices)
    if (-not $matchesFound.Count) { Line '  No INF files list matching device IDs.' Yellow; Wait-ForMenu; return }
    for ($i=0; $i -lt $matchesFound.Count; $i++) { Line ('  [{0}] {1}' -f ($i+1),$matchesFound[$i].Display) }
    $answer = Read-Option 'Select driver numbers (0 to return)'
    if (-not $answer -or $answer -eq '0') { return }
    $queue = @((Get-SelectedIndices $answer $matchesFound.Count) | ForEach-Object { $matchesFound[$_] })
    foreach ($driver in $queue) { Line "  $($driver.Path)" }
    if (-not (Confirm-Option 'Ask Windows to validate and install these driver packages?')) { return }
    foreach ($driver in $queue) {
        Write-ToolboxLog "Console PnPUtil add driver $($driver.Path)"
        $pnpArguments = @('/add-driver',('"' + $driver.Path + '"'),'/install')
        try {
            $process = Start-Process (Join-Path $env:SystemRoot 'System32\pnputil.exe') -ArgumentList $pnpArguments -Verb RunAs -Wait -PassThru
            try {
                $result = $process.ExitCode
                Write-ToolboxLog "PnPUtil exit code $result for $($driver.Name)"
                if ($result -eq 0) { Line "  Completed: $($driver.Name)" Green }
                elseif ($result -eq 3010) { Line "  Restart required: $($driver.Name)" Yellow }
                else { Line "  Windows returned $result for $($driver.Name)." Yellow }
            } finally { $process.Dispose() }
        } catch {
            Write-ToolboxLog $_.Exception.Message
            Line "  Driver request failed or was cancelled: $($driver.Name)" Yellow
        }
    }
    Wait-ForMenu
}

function Show-WindowsMenu {
    Show-Header 'Windows Apps'
    $store = if (Get-AppxPackage Microsoft.WindowsStore -ErrorAction SilentlyContinue) { 'detected' } else { 'not detected' }
    $viewer = if (@((Get-InstalledAppNames) -match '^Microsoft Edge WebView2 Runtime').Count) { 'detected' } else { 'not detected' }
    Line "  Microsoft Store: $store  |  WebView2: $viewer"
    Line
    $links = @(
        @{ Name='Windows Installed apps / repair'; Target='ms-settings:appsfeatures' },
        @{ Name='Microsoft App Installer instructions'; Target='https://learn.microsoft.com/windows/package-manager/winget/#install-winget' },
        @{ Name='Microsoft WebView2 download'; Target='https://developer.microsoft.com/microsoft-edge/webview2/#download' },
        @{ Name='Mozilla Firefox download'; Target='https://www.mozilla.org/firefox/new/' },
        @{ Name='7-Zip download'; Target='https://www.7-zip.org/download.html' },
        @{ Name='Visual C++ downloads'; Target='https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist' },
        @{ Name='.NET downloads'; Target='https://dotnet.microsoft.com/download/dotnet' },
        @{ Name='Legacy DirectX download'; Target='https://www.microsoft.com/download/details.aspx?id=8109' }
    )
    for ($i=0; $i -lt $links.Count; $i++) { Line ('  [{0}] {1}' -f ($i+1),$links[$i].Name) }
    Line '  [0] Back'
    $answer = Read-Option 'Open option'
    if (-not $answer -or $answer -eq '0') { return }
    $ids = @(Get-SelectedIndices $answer $links.Count)
    if ($ids.Count -ne 1) { throw 'Choose one link.' }
    Start-Process $links[$ids[0]].Target
}

function Show-TweaksMenu {
    Show-Header 'Tweaks'
    for ($i=0; $i -lt $script:Tweaks.Count; $i++) {
        $tweak = $script:Tweaks[$i]
        $old = Get-TweakSnapshot $tweak.Key
        $value = if ($old.Exists) { $old.Value } else { $tweak.Default }
        $state = if ($value -eq $tweak.On) { 'On' } else { 'Off' }
        Line ('  [{0}] {1} [{2}]' -f ($i+1),$tweak.Name,$state)
    }
    if (Test-Path -LiteralPath $script:UndoFile) { Line '  [U] Undo last apply' }
    Line '  [0] Back'
    $answer = Read-Option 'Toggle one preference'
    if (-not $answer -or $answer -eq '0') { return }
    if ($answer -eq 'u') {
        if (-not (Test-Path -LiteralPath $script:UndoFile)) { throw 'No saved changes to undo.' }
        if (-not (Confirm-Option 'Restore the preferences saved before the last apply?')) { return }
        Restore-TweakSnapshot @(Get-Content -LiteralPath $script:UndoFile -Raw | ConvertFrom-Json)
        Remove-Item -LiteralPath $script:UndoFile
        Write-ToolboxLog 'Console restored previous preferences.'
    } else {
        $ids = @(Get-SelectedIndices $answer $script:Tweaks.Count)
        if ($ids.Count -ne 1) { throw 'Select one preference at a time.' }
        $tweak = $script:Tweaks[$ids[0]]
        $old = Get-TweakSnapshot $tweak.Key
        $value = if ($old.Exists) { $old.Value } else { $tweak.Default }
        $target = if ($value -eq $tweak.On) { $tweak.Off } else { $tweak.On }
        $state = if ($target -eq $tweak.On) { 'On' } else { 'Off' }
        if (-not (Confirm-Option "Set '$($tweak.Name)' to $state?")) { return }
        [void][IO.Directory]::CreateDirectory($script:DataFolder)
        try {
            if (-not (Test-Path -LiteralPath $script:ExplorerKey)) { [void](New-Item -Path $script:ExplorerKey -Force) }
            [void](New-ItemProperty -LiteralPath $script:ExplorerKey -Name $old.Key -Value $target -PropertyType DWord -Force)
            $old | ConvertTo-Json -Depth 3 | Set-Content -LiteralPath $script:UndoFile -Encoding UTF8
        } catch { Restore-TweakSnapshot @($old); throw }
        Write-ToolboxLog "Console applied preference $($old.Key)."
    }
    Line '  Preferences saved. Some changes appear after signing out and back in.' Green
    Wait-ForMenu
}

function Get-ConsoleSystemReport {
    $drive = Get-PSDrive -Name $env:SystemDrive.TrimEnd(':')
    $missing = @(Get-MissingDriverDevices)
    @(
        "Toolbox: $script:Release"
        "Windows: $script:Summary"
        "Architecture: $($script:OS.OSArchitecture)"
        ('System drive free space: {0:N1} GB' -f ($drive.Free / 1GB))
        "Windows Update service: $(Get-ServiceSummary 'wuauserv')"
        "Defender Antivirus service: $(Get-ServiceSummary 'WinDefend')"
        "Devices missing drivers: $($missing.Count)"
        foreach ($device in $missing) { '  {0} | {1}' -f $device.Name,($device.HardwareID -join ', ') }
    )
}

function Show-SystemMenu {
    Show-Header 'System Info'
    $report = @(Get-ConsoleSystemReport)
    foreach ($line in $report) { Line "  $line" }
    Line
    Line '  [1] Open Device Manager'
    Line '  [2] Export system report'
    Line '  [0] Back'
    switch (Read-Option 'Select an option') {
        '1' { Start-Process 'devmgmt.msc' }
        '2' {
            $picker = New-Object Microsoft.Win32.SaveFileDialog
            $picker.FileName = 'insanity-system-report.txt'
            $picker.Filter = 'Text files (*.txt)|*.txt'
            if ($picker.ShowDialog()) {
                @('Insanity Toolbox system report',"Generated $(Get-Date -Format s)",'') + $report |
                    Set-Content -LiteralPath $picker.FileName -Encoding UTF8
                Line "  Saved to $($picker.FileName)" Green
                Wait-ForMenu
            }
        }
    }
}

$script:OS = Get-CimInstance Win32_OperatingSystem
$build = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$script:Summary = "$($script:OS.Caption) $($build.DisplayVersion) | Build $($script:OS.BuildNumber).$($build.UBR)"
if ($runSelfTest) {
    Show-MainMenu
    if ((@(Get-SelectedIndices '1,3 1' 5) -join ',') -ne '0,2') { throw 'Selection test failed.' }
    $rejected = $false
    try { [void](Get-SelectedIndices '6' 5) } catch { $rejected = $true }
    if (-not $rejected -or @(Get-ConsoleSystemReport).Count -lt 7) { throw 'Console self-test failed.' }
    Line 'PASS: numbered menu, selection and system report'
    return
}
while (-not $script:Ended) {
    Show-MainMenu
    try {
        switch (Read-Option 'Select an option') {
            '1' { Show-BrowsersMenu }
            '2' { Show-DriverUpdaterMenu }
            '3' { Show-ArchivesMenu }
            '4' { Show-AccountMenu }
            '5' { Show-UpdateMenu }
            '6' { Show-RuntimesMenu }
            '7' { Show-TweaksMenu }
            '8' { Show-SystemMenu }
            '9' { Show-ToolsMenu }
            '0' { $script:Ended = $true }
            '' {}
            default { Line '  Choose a listed option.' Yellow; Wait-ForMenu }
        }
    } catch { Line "  $($_.Exception.Message)" Yellow; Wait-ForMenu }
}
