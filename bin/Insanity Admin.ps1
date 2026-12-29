param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('DisplayName','RenameAccount','DisableUpdates','RestoreUpdates')]
    [string]$Action,
    [string]$AccountSid,
    [switch]$Graphical
)

$ErrorActionPreference = 'Stop'
$policyPath = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
$statePath = 'HKLM:\SOFTWARE\Insanity Toolbox\Update Policy'
$taskName = 'Insanity Toolbox Restore Automatic Updates'
if ($Graphical) { Add-Type -AssemblyName Microsoft.VisualBasic, PresentationFramework }

function Show-AdminMessage([string]$Message) {
    if ($Graphical) { [void][Windows.MessageBox]::Show($Message, 'Insanity Toolbox') }
    else { Write-Host $Message }
}
$restoreScript = {
    $policyPath = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'
    $statePath = 'HKLM:\SOFTWARE\Insanity Toolbox\Update Policy'
    $taskName = 'Insanity Toolbox Restore Automatic Updates'
    $snapshot = Get-ItemProperty -LiteralPath $statePath -Name PreviousNoAutoUpdate -ErrorAction SilentlyContinue
    if (-not $snapshot) { return }
    $current = Get-ItemProperty -LiteralPath $policyPath -Name NoAutoUpdate -ErrorAction SilentlyContinue
    if ($current.NoAutoUpdate -eq 1) {
        if ($snapshot.PreviousNoAutoUpdate -eq 'Absent') {
            Remove-ItemProperty -LiteralPath $policyPath -Name NoAutoUpdate -ErrorAction Stop
        } else {
            [void](New-ItemProperty -LiteralPath $policyPath -Name NoAutoUpdate -Value ([int]$snapshot.PreviousNoAutoUpdate) -PropertyType DWord -Force -ErrorAction Stop)
        }
    }
    Remove-ItemProperty -LiteralPath $statePath -Name PreviousNoAutoUpdate -ErrorAction Stop
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false -ErrorAction SilentlyContinue
}

function Disable-AutomaticUpdates {
    if (-not (Get-Service wuauserv -ErrorAction SilentlyContinue)) { throw 'Windows Update is absent on this installation.' }
    $expires = [datetime]::new(2099,1,1,0,0,0)
    if ((Get-Date) -ge $expires) { throw 'The requested end date has already passed.' }
    $current = Get-ItemProperty -LiteralPath $policyPath -Name NoAutoUpdate -ErrorAction SilentlyContinue
    $saved = Get-ItemProperty -LiteralPath $statePath -Name PreviousNoAutoUpdate -ErrorAction SilentlyContinue
    if ($saved -and (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue) -and $current.NoAutoUpdate -eq 1) {
        Show-AdminMessage 'The Insanity policy is already active.'
        return
    }
    if ($current.NoAutoUpdate -eq 1 -and -not $saved) {
        throw 'Automatic updates are already disabled by another configuration. Insanity left that policy in place.'
    }
    if (-not $saved -and (Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue)) {
        throw 'A task with the same name already exists. Insanity left it in place.'
    }
    if (-not (Test-Path -LiteralPath $statePath)) { [void](New-Item -Path $statePath -Force) }
    if (-not $saved) {
        $previous = if ($null -eq $current.NoAutoUpdate) { 'Absent' } else { [string]$current.NoAutoUpdate }
        [void](New-ItemProperty -LiteralPath $statePath -Name PreviousNoAutoUpdate -Value $previous -PropertyType String -Force)
    }
    try {
        $taskBody = '$ErrorActionPreference = ''Stop''' + [Environment]::NewLine + $restoreScript.ToString()
        $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($taskBody))
        $taskAction = New-ScheduledTaskAction -Execute (Join-Path $PSHOME 'powershell.exe') -Argument "-NoProfile -NonInteractive -EncodedCommand $encoded"
        $trigger = New-ScheduledTaskTrigger -Once -At $expires
        $settings = New-ScheduledTaskSettingsSet -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
        [void](Register-ScheduledTask -TaskName $taskName -Action $taskAction -Trigger $trigger -Settings $settings -User SYSTEM -RunLevel Highest -Force)
        if (-not (Test-Path -LiteralPath $policyPath)) { [void](New-Item -Path $policyPath -Force) }
        [void](New-ItemProperty -LiteralPath $policyPath -Name NoAutoUpdate -Value 1 -PropertyType DWord -Force)
    } catch {
        & $restoreScript
        throw
    }
    Show-AdminMessage 'Automatic updates are disabled by policy. Restore is scheduled for January 1, 2099. Manual updates remain available. Managed Windows policies can override this setting.'
}

$code = 0
try {
    $principal = [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Administrator approval is required.' }
    switch ($Action) {
        'DisableUpdates' { Disable-AutomaticUpdates }
        'RestoreUpdates' {
            $snapshot = Get-ItemProperty -LiteralPath $statePath -Name PreviousNoAutoUpdate -ErrorAction SilentlyContinue
            if ($snapshot) { & $restoreScript; Show-AdminMessage 'Insanity removed its update override.' }
            else { Show-AdminMessage 'Insanity has no saved update policy to undo.' }
        }
        { $_ -in 'DisplayName','RenameAccount' } {
            $sid = [Security.Principal.SecurityIdentifier]::new($AccountSid)
            $account = Get-LocalUser -SID $sid
            if ([string]$account.PrincipalSource -ne 'Local') { throw 'This action is only for local accounts.' }
            $label = if ($Action -eq 'DisplayName') { 'display name' } else { 'sign-in name' }
            if ($Graphical) {
                $prompt = "Enter a new $label for $($account.Name). The profile folder stays the same."
                $newName = [Microsoft.VisualBasic.Interaction]::InputBox($prompt, 'Insanity Toolbox').Trim()
            } else {
                Write-Host "Local account: $($account.Name)"
                $newName = (Read-Host "New $label (Enter cancels)").Trim()
            }
            if ($newName) {
                $confirmation = "Set the $label to '$newName'?"
                $confirmed = if ($Graphical) { [Windows.MessageBox]::Show($confirmation, 'Insanity Toolbox', 'YesNo', 'Question', 'No') -eq 'Yes' }
                else { (Read-Host "$confirmation [y/N]") -in 'y','yes' }
                if ($confirmed) {
                    if ($Action -eq 'DisplayName') { Set-LocalUser -SID $sid -FullName $newName }
                    else { Rename-LocalUser -SID $sid -NewName $newName }
                    Show-AdminMessage 'Account updated. Sign out and back in to see the new name everywhere.'
                }
            }
        }
    }
} catch {
    $code = 1
    Show-AdminMessage $_.Exception.Message
}
if (-not $Graphical) { [void](Read-Host 'Press Enter to close') }
exit $code
