param([switch]$SelfTest, [switch]$DefinitionsOnly, [string]$PreviewPath)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Windows.Forms

$script:Release = 'v1.0'
$script:DataFolder = Join-Path $env:LOCALAPPDATA 'Insanity Toolbox'
$script:LogFile = Join-Path $script:DataFolder 'toolbox.log'
$script:UndoFile = Join-Path $script:DataFolder 'last-tweaks.json'
$script:Busy = $false
$script:Page = ''
$script:DriverFolder = ''
$script:Report = @()
$script:Packages = @(
    @{ Name='Firefox'; Id='Mozilla.Firefox'; Publisher='Mozilla'; Pattern='^Mozilla Firefox' },
    @{ Name='7-Zip'; Id='7zip.7zip'; Publisher='Igor Pavlov'; Pattern='^7-Zip ' },
    @{ Name='Visual C++ Redistributable (x64)'; Id='Microsoft.VCRedist.2015+.x64'; Publisher='Microsoft'; Pattern='^Microsoft Visual C\+\+ .*Redistributable.*\(x64\)' },
    @{ Name='Visual C++ Redistributable (x86)'; Id='Microsoft.VCRedist.2015+.x86'; Publisher='Microsoft'; Pattern='^Microsoft Visual C\+\+ .*Redistributable.*\(x86\)' },
    @{ Name='.NET Desktop Runtime 10 (x64)'; Id='Microsoft.DotNet.DesktopRuntime.10'; Publisher='Microsoft'; Pattern='^Microsoft Windows Desktop Runtime - 10\..*\(x64\)' },
    @{ Name='Legacy DirectX Runtime'; Id='Microsoft.DirectX'; Publisher='Microsoft'; Pattern='' }
)
$script:BrowserPackages = @(
    @{ Name='Chrome'; Id='Google.Chrome'; Publisher='Google'; Pattern='^Google Chrome$'; Url='https://www.google.com/chrome/' },
    @{ Name='Firefox'; Id='Mozilla.Firefox'; Publisher='Mozilla'; Pattern='^Mozilla Firefox'; Url='https://www.mozilla.org/firefox/new/' },
    @{ Name='Opera'; Id='Opera.Opera'; Publisher='Opera'; Pattern='^Opera'; Url='https://www.opera.com/download' },
    @{ Name='Brave'; Id='Brave.Brave'; Publisher='Brave Software'; Pattern='^Brave'; Url='https://brave.com/download/' }
)
$script:ArchivePackages = @(
    @{ Name='7-Zip'; Id='7zip.7zip'; Publisher='Igor Pavlov'; Pattern='^7-Zip '; Url='https://www.7-zip.org/download.html' },
    @{ Name='WinRAR'; Id='RARLab.WinRAR'; Publisher='RARLAB'; Pattern='^WinRAR'; Url='https://www.rarlab.com/download.htm' }
)
$script:ExplorerKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'
$script:Tweaks = @(
    @{ Name='Show file extensions'; Key='HideFileExt'; On=0; Off=1; Default=1 },
    @{ Name='Show hidden files'; Key='Hidden'; On=1; Off=2; Default=2 },
    @{ Name='Open File Explorer to This PC'; Key='LaunchTo'; On=1; Off=2; Default=2 },
    @{ Name='Align the taskbar to the left'; Key='TaskbarAl'; On=0; Off=1; Default=1 }
)

function Write-ToolboxLog($Message) {
    [void][IO.Directory]::CreateDirectory($script:DataFolder)
    Add-Content -LiteralPath $script:LogFile -Encoding UTF8 -Value ('{0:s}  {1}' -f (Get-Date), $Message)
}

function Get-WinGet {
    if ($script:wingetChecked) { return $script:wingetPath }
    $script:wingetChecked = $true
    $candidates = @()
    try {
        $location = (Get-AppxPackage -Name Microsoft.DesktopAppInstaller | Select-Object -First 1).InstallLocation
        if ($location -and (Split-Path $location) -eq (Join-Path $env:ProgramFiles 'WindowsApps') -and (Split-Path $location -Leaf) -like 'Microsoft.DesktopAppInstaller_*__8wekyb3d8bbwe') {
            $candidates += Join-Path $location 'winget.exe'
        }
    } catch {}
    $candidates += Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\winget.exe'
    foreach ($file in $candidates) {
        if (![IO.File]::Exists($file)) { continue }
        try {
            $version = & $file --version 2>$null
            if ($LASTEXITCODE -eq 0 -and $version -match '^v?\d+\.') { $script:wingetPath = $file; return $file }
        } catch {}
    }
}

function Get-InstalledAppNames {
    $locations = @(
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*',
        'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*'
    )
    Get-ItemProperty -Path $locations -Name DisplayName -ErrorAction SilentlyContinue |
        ForEach-Object DisplayName
}

function Get-MissingDriverDevices {
    $devices = Get-CimInstance -ClassName Win32_PnPEntity -Filter 'ConfigManagerErrorCode = 28'
    $devices | Where-Object { $_.Present -ne $false }
}

function Find-DriverCandidates($Folder, $Devices) {
    $hardware = @{}
    foreach ($device in $Devices) {
        foreach ($id in @($device.HardwareID) + @($device.CompatibleID)) {
            if ($id) {
                if (-not $hardware.ContainsKey($id)) { $hardware[$id] = @() }
                $hardware[$id] += $device.Name
            }
        }
    }
    if (-not $hardware.Count) { return }
    foreach ($inf in Get-ChildItem -LiteralPath $Folder -Filter '*.inf' -File -Recurse -ErrorAction SilentlyContinue) {
        $devicesFound = @(
            foreach ($line in Get-Content -LiteralPath $inf.FullName -ErrorAction SilentlyContinue) {
                $statement = ($line -split ';', 2)[0]
                if ($statement -notmatch '^[^=]+=[^,]+,(.+)$') { continue }
                foreach ($candidate in $Matches[1].Split(',')) {
                    $id = $candidate.Trim().Trim('"')
                    if ($hardware.ContainsKey($id)) { $hardware[$id] }
                }
            }
        )
        if ($devicesFound.Count) {
            $deviceNames = ($devicesFound | Sort-Object -Unique) -join ', '
            [pscustomobject]@{ Path=$inf.FullName; Name=$inf.Name; Devices=$deviceNames; Display="$($inf.Name) | $deviceNames" }
        }
    }
}

function Get-TweakSnapshot($Key) {
    $entry = Get-ItemProperty -LiteralPath $script:ExplorerKey -Name $Key -ErrorAction SilentlyContinue
    $value = if ($entry) { $entry.$Key } else { $null }
    [pscustomobject]@{ Key=$Key; Exists=($null -ne $value); Value=$value }
}

function Restore-TweakSnapshot($Snapshot) {
    foreach ($item in $Snapshot) {
        if ($item.Key -notin $script:Tweaks.Key) { continue }
        if ($item.Exists) {
            [void](New-ItemProperty -LiteralPath $script:ExplorerKey -Name $item.Key -Value ([int]$item.Value) -PropertyType DWord -Force)
        } else {
            Remove-ItemProperty -LiteralPath $script:ExplorerKey -Name $item.Key -ErrorAction SilentlyContinue
        }
    }
}

function Get-ServiceSummary($ServiceName) {
    $service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($service) { return [string]$service.Status }
    'Service not detected'
}
