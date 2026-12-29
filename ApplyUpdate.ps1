param(
 [Parameter(Mandatory)][string]$Installation,
 [Parameter(Mandatory)][string]$Staging,
 [Parameter(Mandatory)][int]$PreviousPid,
 [Parameter(Mandatory)][string]$InstalledVersion,
 [Parameter(Mandatory)][string]$TargetVersion
)
$ErrorActionPreference='Stop'
$files=@('Insanity Toolbox.exe','Insanity Toolbox.ico','Insanity Admin.ps1','DNS.ps1','Readme.txt')
$retired=@('Launch Insanity Toolbox.cmd','Insanity Console.ps1','Console Data.ps1')
$exe=Join-Path $Installation $files[0]
$backup=Join-Path $Staging 'original'
$payload=Join-Path $Staging 'payload'
$log=Join-Path $Staging 'update-result.txt'
$replaced=[Collections.Generic.List[string]]::new()
$installFull=[IO.Path]::GetFullPath($Installation).TrimEnd('\')
$stageFull=[IO.Path]::GetFullPath($Staging).TrimEnd('\')
if((Split-Path -LiteralPath $stageFull) -ne $installFull -or (Split-Path -Leaf $stageFull) -notmatch '^\.insanity-update-[0-9a-f]{32}$' -or $PSScriptRoot -ne $stageFull){
 throw 'Invalid update staging folder.'
}
try {
 $previous=Get-Process -Id $PreviousPid -ErrorAction SilentlyContinue
 if($previous -and !$previous.WaitForExit(25000)){throw 'Toolbox is still running. Close it and try again.'}
 if((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -ne $InstalledVersion){throw 'The installed version changed during the download. Check for updates again.'}
 if((Get-Item -LiteralPath (Join-Path $payload $files[0])).VersionInfo.ProductVersion -ne $TargetVersion){throw 'The downloaded executable has the wrong version.'}
 [void][IO.Directory]::CreateDirectory($backup)
 foreach($name in $files){
  $from=Join-Path $payload $name
  $to=Join-Path $Installation $name
  if(Test-Path -LiteralPath $to){Move-Item -LiteralPath $to -Destination (Join-Path $backup $name)}
  $replaced.Add($name)
  Move-Item -LiteralPath $from -Destination $to
 }
 foreach($name in $retired){
  $to=Join-Path $Installation $name
  if(Test-Path -LiteralPath $to -PathType Leaf){
   Move-Item -LiteralPath $to -Destination (Join-Path $backup $name)
   $replaced.Add($name)
  }
 }
 $updated=Start-Process -FilePath $exe -WorkingDirectory $Installation -PassThru
 $timer=[Diagnostics.Stopwatch]::StartNew()
 while($timer.Elapsed.TotalSeconds -lt 25){
  $updated.Refresh()
  if($updated.HasExited){throw ('The updated Toolbox exited during startup. Exit code '+$updated.ExitCode)}
  if($updated.MainWindowTitle -eq ('Insanity Toolbox v'+$TargetVersion) -and $updated.Responding){break}
  Start-Sleep -Milliseconds 200
 }
 if($updated.MainWindowTitle -ne ('Insanity Toolbox v'+$TargetVersion)){
  [IO.File]::WriteAllText($log,'Files replaced. Toolbox is still running but startup could not be confirmed. Backup retained.')
  exit 2
 }
 [IO.File]::WriteAllText($log,'Installed v'+$TargetVersion+' and confirmed Toolbox restarted.')
}catch {
 $reason=$_.Exception.Message
 foreach($name in $replaced){
  $to=Join-Path $Installation $name
  $old=Join-Path $backup $name
  try {
   if(Test-Path -LiteralPath $to){Remove-Item -LiteralPath $to -Force}
   if(Test-Path -LiteralPath $old){Move-Item -LiteralPath $old -Destination $to}
  }catch{$reason+=' Recovery files retained in '+$backup}
 }
 [IO.File]::WriteAllText($log,$reason)
 if((Test-Path -LiteralPath $exe) -and $replaced.Count -gt 0){
  Start-Process -FilePath $exe -WorkingDirectory $Installation
 }
 Add-Type -AssemblyName PresentationFramework
 [void][Windows.MessageBox]::Show($reason,'Insanity Toolbox update')
 exit 1
}
