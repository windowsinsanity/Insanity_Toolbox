param(
 [Parameter(Mandatory)][Guid]$Adapter,
 [Parameter(Mandatory)][ValidateSet('Cloudflare','Google','Quad9','AdGuard','Automatic','Restore')][string]$Choice,
 [ValidateSet('IPv4','IPv6','Both')][string]$Family='IPv4',
 [switch]$Preview
)
$ErrorActionPreference='Stop'
$presets=@{
 Cloudflare=@('1.1.1.1,1.0.0.1','2606:4700:4700::1111,2606:4700:4700::1001')
 Google=@('8.8.8.8,8.8.4.4','2001:4860:4860::8888,2001:4860:4860::8844')
 Quad9=@('9.9.9.9,149.112.112.112','2620:fe::fe,2620:fe::9')
 AdGuard=@('94.140.14.14,94.140.15.15','2a10:50c0::ad1:ff,2a10:50c0::ad2:ff')
 Automatic=@('','')
}
function ConvertTo-InsanityDns([string]$servers,[string]$familyName) {
 $af=if($familyName -eq 'IPv4'){'InterNetwork'}else{'InterNetworkV6'}
 $values=@(foreach($entry in ($servers.Trim() -split '[,;\s]+' | Where-Object {$_})){
  $ip=[ipaddress]$entry
  if([string]$ip.AddressFamily -ne $af){throw "Cannot safely change a mixed $familyName configuration. Review it in Windows Settings."}
  $ip.ToString()
 })
 return [string]($values -join ',')
}
function Read-InsanityStaticDns($item){
 $key=Get-Item -LiteralPath $item.Path
 return ConvertTo-InsanityDns ([string]$key.GetValue('NameServer','')) $item.Family
}
function Set-InsanityDns($item,[string]$servers){
 $matched=Get-NetAdapter -InterfaceIndex $index -ErrorAction Stop
 if([guid]$matched.InterfaceGuid -ne $Adapter){throw 'The network interface changed. Refresh the adapter list.'}
 $nic=Get-DnsClientServerAddress -InterfaceIndex $index -AddressFamily $item.Family -ErrorAction Stop
 if([string]::IsNullOrWhiteSpace($servers)){ $nic | Set-DnsClientServerAddress -ResetServerAddresses -ErrorAction Stop }
 else{ $nic | Set-DnsClientServerAddress -ServerAddresses ($servers -split ',') -ErrorAction Stop }
 for($i=0;$i -lt 8;$i++){
  $now=Read-InsanityStaticDns $item
  if($now -eq $servers){return}
  Start-Sleep -Milliseconds 200
 }
 throw "Windows did not retain the requested $($item.Family) DNS configuration."
}
try{
 $device=@(Get-NetAdapter | Where-Object { [guid]$_.InterfaceGuid -eq $Adapter })
 if($device.Count -ne 1){throw 'The selected network interface is unavailable.'}
 $index=$device[0].ifIndex
 $id=$Adapter.ToString('B')
 $backup="HKLM:\SOFTWARE\Insanity Toolbox\DNS\$id"
 $plan=@(foreach($n in 0,1){
  $protocol=@('IPv4','IPv6')[$n]
  if($Family -ne 'Both' -and $protocol -ne $Family){continue}
  $branch=@('Tcpip','Tcpip6')[$n]
  $path="HKLM:\SYSTEM\CurrentControlSet\Services\$branch\Parameters\Interfaces\$id"
  if(!(Test-Path -LiteralPath $path)){throw "$protocol is unavailable for this adapter."}
  $item=[pscustomobject]@{Path=$path;Family=$protocol;Field=@('Original','Original6')[$n];Before='';After='';Saved=$false}
  $item.Before=Read-InsanityStaticDns $item
  if(Test-Path -LiteralPath $backup){$item.Saved=$null -ne (Get-Item -LiteralPath $backup).GetValue($item.Field,$null)}
  if($Choice -eq 'Restore'){
   if(!$item.Saved){throw "No $protocol DNS backup exists for this adapter."}
   $item.After=ConvertTo-InsanityDns ([string](Get-Item -LiteralPath $backup).GetValue($item.Field)) $protocol
  }else{$item.After=ConvertTo-InsanityDns $presets[$Choice][$n] $protocol}
  $item
 })
 if($Preview){$plan|Select-Object Family,After;return}
 if($Choice -ne 'Restore'){
  if(!(Test-Path -LiteralPath $backup)){[void](New-Item -Path $backup -Force)}
  foreach($item in $plan){
   if(!$item.Saved){[void](New-ItemProperty -LiteralPath $backup -Name $item.Field -PropertyType String -Value $item.Before)}
   if($null -eq (Get-Item -LiteralPath $backup).GetValue($item.Field,$null)){throw 'The adapter backup could not be verified.'}
  }
 }
 $done=New-Object System.Collections.Stack
 try{
  foreach($item in $plan){
   if($item.Before -eq $item.After){continue}
   if((Read-InsanityStaticDns $item) -ne $item.Before){throw 'DNS changed since the preview. Refresh and retry.'}
   $done.Push($item)
   Set-InsanityDns $item $item.After
  }
  foreach($item in $plan){if((Read-InsanityStaticDns $item) -ne $item.After){throw "DNS verification failed for $($item.Family)."}}
 }catch{
  $why=$_.Exception.Message
  foreach($item in $done){try{Set-InsanityDns $item $item.Before}catch{$why+=" Review $($item.Family) manually. Its backup is still available."}}
  throw $why
 }
 if($Choice -eq 'Restore'){foreach($item in $plan){Remove-ItemProperty -LiteralPath $backup -Name $item.Field}}
 exit 0
}catch{
 if($Preview){throw}
 Add-Type -AssemblyName PresentationFramework
 [void][Windows.MessageBox]::Show($_.Exception.Message,'Insanity Toolbox')
 exit 1
}
