param([string]$Release='v1.0')
$ErrorActionPreference='Stop'
if($Release -cnotmatch '^v\.?(?<major>[0-9]{1,4})\.(?<minor>[0-9]{1,4})(?:\.(?<patch>[0-9]{1,4}))?$'){throw 'Use a release tag such as v1.0 or v1.1.2.'}
$parts=@([int]$Matches.major,[int]$Matches.minor)
if($Matches.patch){$parts+=@([int]$Matches.patch)}
$version=if($parts.Length -eq 3 -and $parts[2] -eq 0){$parts[0..1] -join '.'}else{$parts -join '.'}
$assemblyVersion=(@($parts)+@(0,0,0,0))[0..3] -join '.'
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=@('System','System.Core','Microsoft.VisualBasic','System.ServiceProcess','System.Xml','System.Management','System.Drawing','System.Windows.Forms','System.Net.Http','System.Web.Extensions','System.IO.Compression','System.IO.Compression.FileSystem','System.Xaml','WPF\PresentationFramework','WPF\PresentationCore','WPF\WindowsBase','WPF\UIAutomationTypes')|ForEach-Object{ '/reference:'+(Join-Path $fw "$_.dll") }
$extractorHash='FE66E92B57B88A80585D50E194572B33EDDE4A4AF8A0D33E83801F9FA37E8A4E'
if((Get-FileHash -LiteralPath '7zr.exe' -Algorithm SHA256).Hash -ne $extractorHash){throw 'Bundled extractor checksum mismatch'}
$stamp=Join-Path ([IO.Path]::GetTempPath()) ('InsanityVersion-'+[Guid]::NewGuid()+'.cs')
$notes=Join-Path 'release-notes' "v$version.md"
$notesResource=@()
if(Test-Path -LiteralPath $notes){$notesResource+=('/resource:'+$notes+',InstalledChangelog')}
try{
 @"
using System.Reflection;
[assembly: AssemblyTitle("Insanity Toolbox v$version")]
[assembly: AssemblyVersion("$assemblyVersion")]
[assembly: AssemblyFileVersion("$assemblyVersion")]
[assembly: AssemblyInformationalVersion("$version")]
partial class Toolbox { const string Version="v$version"; }
"@ | Set-Content -LiteralPath $stamp -Encoding UTF8
 & (Join-Path $fw 'csc.exe') /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ '/out:bin\Insanity Toolbox.exe' '/win32icon:bin\Insanity Toolbox.ico' /resource:Theme.xaml,Theme /resource:7zr.exe,PortableExtractor /resource:Insanity_Logo_Blink.gif,StartupLogo /resource:ApplyUpdate.ps1,ApplyUpdateScript /win32manifest:app.manifest @refs @notesResource *.cs $stamp
 if($LASTEXITCODE){throw 'Compile failed'}
}finally{if(Test-Path -LiteralPath $stamp){Remove-Item -LiteralPath $stamp}}
