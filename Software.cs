using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Globalization;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Web.Script.Serialization;
using System.Net.Http;
using System.Windows.Automation;

partial class Toolbox {

 string Winget,managerVersion;
 bool canDownload,probing;
 bool HasWinget{get{return !string.IsNullOrEmpty(Winget);}}
 string ManagerState{get{return probing?"Checking App Installer…":HasWinget?"WinGet "+managerVersion+(canDownload?"  ·  Can download without installing":"  ·  For standalone downloads, use publisher links."):"WinGet unavailable. Use publisher links in App Library.";}}
 async Task DetectWinGet(){
  if(probing||processing)return;
  probing=true;
  try{
   string exe=null,ver=null;
   var paths=new List<string>();
   try{
    string package=(await Run(ps,PSArgs("(Get-AppxPackage -Name Microsoft.DesktopAppInstaller | Select-Object -First 1).InstallLocation"),false,10)).Trim();
    var directory=new DirectoryInfo(package);
    if(directory.Parent!=null&&string.Equals(directory.Parent.FullName,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"WindowsApps"),StringComparison.OrdinalIgnoreCase)&&Regex.IsMatch(directory.Name,@"^Microsoft\.DesktopAppInstaller_[\d.]+_(?:x64|x86|arm64|neutral)__8wekyb3d8bbwe$",RegexOptions.IgnoreCase))paths.Add(Path.Combine(package,"winget.exe"));
   }catch{}
   paths.Add(Path.Combine(Local,@"Microsoft\WindowsApps\winget.exe"));
   foreach(string file in paths.Where(File.Exists)){
    try{string v=await Run(file,"--version",false,6);if(Regex.IsMatch(v,@"^v?\d+\.\d+[\w.\-]*$")){exe=file;ver=v;break;}}catch{}
   }
   bool download=false;
   if(exe!=null)try{download=(await Run(exe,"download --help",false,7)).Contains("--download-directory");}catch{}
   Winget=exe;managerVersion=ver;canDownload=download;
  }finally{
   probing=false;
   if(page=="App Library"||page=="Downloads")Go(page);
  }
 }
 static string[] Apps={
 "Browsers|Chrome|Google.Chrome|https://www.google.com/chrome/|Google Chrome",
 "Browsers|Firefox|Mozilla.Firefox|https://www.mozilla.org/firefox/new/|Mozilla Firefox",
 "Browsers|Opera|Opera.Opera|https://www.opera.com/download|Opera",
 "Browsers|Brave|Brave.Brave|https://brave.com/download/|Brave",
 "Browsers|Microsoft Edge|Microsoft.Edge|https://www.microsoft.com/edge/download|Microsoft Edge",
 "Browsers|Vivaldi|Vivaldi.Vivaldi|https://vivaldi.com/download/|Vivaldi",
 "Archives|7-Zip|7zip.7zip|https://www.7-zip.org/download.html|7-Zip",
 "Archives|WinRAR|RARLab.WinRAR|https://www.rarlab.com/download.htm|WinRAR",
 "Runtimes|Visual C++ Redistributable (x64)|Microsoft.VCRedist.2015+.x64|https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist|Microsoft Visual C++ 2015-2022 Redistributable (x64)",
 "Runtimes|Visual C++ Redistributable (x86)|Microsoft.VCRedist.2015+.x86|https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist|Microsoft Visual C++ 2015-2022 Redistributable (x86)",
 "Runtimes|.NET Desktop Runtime 10|Microsoft.DotNet.DesktopRuntime.10|https://dotnet.microsoft.com/download/dotnet|Microsoft Windows Desktop Runtime - 10.",
 "Runtimes|Legacy DirectX|Microsoft.DirectX|https://www.microsoft.com/download/details.aspx?id=8109|@",
 "Media|VLC|VideoLAN.VLC|https://www.videolan.org/vlc/|VLC media player",
 "Media|OBS Studio|OBSProject.OBSStudio|https://obsproject.com/|OBS Studio",
 "Media|HandBrake|HandBrake.HandBrake|https://handbrake.fr/|HandBrake",
 "Media|GIMP|GIMP.GIMP|https://www.gimp.org/downloads/|GIMP",
 "Tools|Notepad++|Notepad++.Notepad++|https://notepad-plus-plus.org/downloads/|Notepad++",
 "Tools|PowerToys|Microsoft.PowerToys|https://github.com/microsoft/PowerToys/releases|PowerToys",
 "Tools|Visual Studio Code|Microsoft.VisualStudioCode|https://code.visualstudio.com/|Microsoft Visual Studio Code",
 "Tools|Git|Git.Git|https://git-scm.com/download/win|Git ",
 "Gaming|Steam|Valve.Steam|https://store.steampowered.com/about/|Steam",
 "Gaming|Epic Games Launcher (Legacy)|EpicGames.EpicGamesLauncher|https://store.epicgames.com/download|Epic Games Launcher",
 "Gaming|Discord|Discord.Discord|https://discord.com/download|Discord",
 "Gaming|GOG Galaxy|GOG.Galaxy|https://www.gog.com/galaxy|GOG GALAXY"
 };
 static string[] Installed(HashSet<string> protectedApps=null){
  var set=new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
  foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})foreach(var path in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"}){
   try{using(var k=hive.OpenSubKey(path)){if(k==null)continue;foreach(var n in k.GetSubKeyNames())try{using(var item=k.OpenSubKey(n)){
    string title=Val(item.GetValue("DisplayName"),"");if(title==""||Convert.ToString(item.GetValue("SystemComponent"))=="1")continue;
    string entry=title+"     "+Val(item.GetValue("DisplayVersion"),"");
    set.Add(entry);
    if(protectedApps!=null&&Convert.ToString(item.GetValue("NoRemove"))=="1")protectedApps.Add(entry);
   }}catch{}}}catch{}
  }return set.ToArray();
 }
 string category="Browsers";string[] installed;
 readonly HashSet<string> protectedLibraryApps=new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
 HashSet<string> installedWindowsApps;
 bool readingWindowsApps;
 async Task<HashSet<string>> ReadWindowsApps(){
  var result=await Run(ps,PSArgs("$ErrorActionPreference='Stop'; Get-AppxPackage | Where-Object { $_.Name -in 'Microsoft.WindowsStore','Microsoft.GamingApp' } | Select-Object -ExpandProperty Name"),false,15);
  return new HashSet<string>(result.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
 }
 static bool MatchesDesktopApp(string entry,string id,string displayPrefix){
  return entry.StartsWith(id=="Microsoft.Edge"?"Microsoft Edge     ":displayPrefix,StringComparison.OrdinalIgnoreCase)||
   (id.StartsWith("Microsoft.VCRedist.")&&entry.StartsWith("Microsoft Visual C++ v14 Redistributable ("+id.Split('.').Last()+")",StringComparison.OrdinalIgnoreCase));
 }
 async void RefreshWindowsApps(){
  if(readingWindowsApps)return;
  readingWindowsApps=true;
  try{
   installedWindowsApps=await ReadWindowsApps();
  }catch(Exception ex){
   installedWindowsApps=null;
   Log("Could not check Windows apps: "+ex.Message);
   Status("Could not check installed Windows apps.");
   return;
  }finally{readingWindowsApps=false;}
  if(page=="App Library"&&category=="Windows Apps")Go(page);
 }
 void LibraryAppRow(string name,string id,string source,bool found,int glyph,bool uninstallBlocked=false){
  var button=Btn(found?"Uninstall":"Install",()=>QueueLibraryApp(name,id,source,found),!found);
  if(found)button.Background=B("#A63146");
  if(uninstallBlocked){
   button.Content="Uninstall unavailable";
   AutomationProperties.SetName(button,"Uninstall unavailable");
   button.IsEnabled=false;
   button.ToolTip="Windows marks this installation as non-removable.";
   ToolTipService.SetShowOnDisabled(button,true);
  }
  Row(name,"",button,glyph);
 }
 void Library(){
  Intro("App Library","Install or uninstall apps.");
  if(installed==null){protectedLibraryApps.Clear();installed=Installed(protectedLibraryApps);}
  Bar(new[]{"Browsers","Archives","Runtimes","Media","Tools","Gaming","Windows Apps"}.Select(n=>Btn(n,()=>{category=n;Go(page);},category==n)).ToArray());
  if(category=="Windows Apps"){
   if(installedWindowsApps==null&&!test&&!readingWindowsApps)RefreshWindowsApps();
   LibraryAppRow("Microsoft Store","9WZDNCRFJBMP","msstore",installedWindowsApps!=null&&installedWindowsApps.Contains("Microsoft.WindowsStore"),0xE71D);
   LibraryAppRow("Xbox PC App","9MV0B5HZVK9Z","msstore",installedWindowsApps!=null&&installedWindowsApps.Contains("Microsoft.GamingApp"),0xE7FC);
   return;
  }
  foreach(string[] a in Apps.Select(t=>t.Split('|')).Where(x=>x[0]==category)){
   string id=a[2];
   var matches=installed.Where(s=>MatchesDesktopApp(s,id,a[4])).ToArray();
   LibraryAppRow(a[1],id,"winget",matches.Length>0,category=="Browsers"?0xE774:0xE71D,matches.Any(protectedLibraryApps.Contains));
  }
 }
 static bool ValidId(string id){return Regex.IsMatch(id,@"^[a-zA-Z0-9][a-zA-Z0-9._+\-]{0,159}$");}
 class Job{public string id,name,op,source,phase="Queued",transfer="";public DateTime started;public string output="";public TextBlock state;public Button cancel;public bool acceptStoreAgreements;
  public ProgressBar DownloadBar;
  public Grid InstallTrack;
  public TextBlock QueueIcon;
  public CancellationTokenSource RemovalCheck;
 }
 static string StoreProgress(string message,string id){
  var match=Regex.Match(message,@"^Progress Update:\s*Item\s*=\s*"+Regex.Escape(id)+@"\s+Progress Stage\s*=\s*(\w+),\s*Completed\s*=\s*(\d+),\s*Total\s*=\s*(\d+)");
  if(!match.Success)return null;
  string stage=match.Groups[1].Value;
  if(stage=="Installing")return "Installing…";
  if(stage!="DownloadingProduct")return null;
  double done,total;
  if(!double.TryParse(match.Groups[2].Value,out done)||!double.TryParse(match.Groups[3].Value,out total)||total<=0)return "Downloading…";
  return "Downloading "+Math.Min(100,Math.Floor(100*done/total)).ToString("0")+"%";
 }
 async Task<string> RunStoreInstall(Job job,string args){
  
  var install=Run(Winget,args,false,3600);
  string since=job.started.ToUniversalTime().ToString("o",CultureInfo.InvariantCulture);
  var query=new EventLogQuery("Microsoft-Windows-Store/Operational",PathType.LogName,
   "*[System[EventID=2006 and TimeCreated[@SystemTime >= '"+since+"']] and EventData[Data[@Name='Function']='InstallQueue2::NotifyWorkProgress']]"){ReverseDirection=true};
  while(await Task.WhenAny(install,Task.Delay(1000))!=install){
   try{
    var status=await Task.Run(()=>{
     using(var reader=new EventLogReader(query)){
      for(int i=0;i<100;i++){using(var record=reader.ReadEvent()){
       if(record==null)break;
       var values=record.Properties;
       if(values.Count==0)continue;
       var value=StoreProgress(Convert.ToString(values[0].Value),job.id);
       if(value!=null)return value;
      }}
     }
     return null;
    });
    if(status!=null){job.transfer=status;UpdateQueue();}
   }catch(EventLogException){break;}catch(UnauthorizedAccessException){break;}
  }
  return await install;
 }
 async Task<string> RunDesktopInstall(Job job,string args){
  Uri download=null;
  var install=Run(Winget,args,false,3600,onLine:line=>{
   line=Regex.Replace(line,@"\x1B\[[0-?]*[ -/]*[@-~]","").Trim();
   Uri uri;
   if(line.StartsWith("Downloading ",StringComparison.OrdinalIgnoreCase)&&
      Uri.TryCreate(line.Substring("Downloading ".Length),UriKind.Absolute,out uri)&&WebSource(uri)){
    download=uri;
    job.transfer="Downloading…";
   }else if(line.StartsWith("Starting package install",StringComparison.OrdinalIgnoreCase)){
    download=null;
    job.transfer="Installing…";
   }else return;
   UpdateQueue();
  });
  while(await Task.WhenAny(install,Task.Delay(1000))!=install){
   var observed=download;
   if(observed==null)continue;
   try{
    string url=observed.AbsoluteUri.Replace("'","''");
    string script="$ErrorActionPreference='Stop'; $url=[uri]'"+url+"'; "+
     "$job=Get-DeliveryOptimizationStatus | Where-Object { $_.SourceURL -and ([uri]$_.SourceURL).AbsoluteUri -ceq $url.AbsoluteUri -and $_.PredefinedCallerApplication -eq 'Windows Package Manager' -and $_.Status -eq 'Downloading' -and $_.FileSize -gt 0 } | Select-Object -First 1; "+
     "if($job){[math]::Min(100,[math]::Floor(100.0*$job.TotalBytesDownloaded/$job.FileSize))}";
    var result=await Run(ps,PSArgs(script),false,5);
    int percent;
    if(!install.IsCompleted&&download==observed&&int.TryParse(result,out percent)&&percent>=0&&percent<=100){
     job.transfer="Downloading "+percent+"%";UpdateQueue();
    }
   }catch(InvalidOperationException){break;}catch(TimeoutException){break;}
  }
  return await install;
 }
 List<Job> queue=new List<Job>();bool processing,paused;TextBlock queueText;ProgressBar progress;string downloadPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Insanity Downloads");
 void QueueLibraryApp(string name,string id,string source,bool uninstall){
  if(source=="msstore"&&installedWindowsApps==null){Info("Check installed Windows apps again before making changes.");RefreshWindowsApps();return;}
  if(!HasWinget){Info(probing?"Checking App Installer. Please try again shortly.":"Install Microsoft App Installer to enable app downloads.");return;}
  if(!ValidId(id))throw new ArgumentException("Invalid catalog ID.");
  if(queue.Any(j=>j.id==id&&(j.phase=="Queued"||j.phase=="Working"))){Go("Downloads");return;}
  if(!Ask(uninstall?"Uninstall "+name+" from this PC?":"Download and install "+name+"?\n\nContinuing accepts the source and package agreements. Windows may ask for administrator approval."))return;
  queue.Add(new Job{id=id,name=name,op=uninstall?"uninstall":"install",source=source,acceptStoreAgreements=!uninstall&&source=="msstore"});
  Go("Downloads");ProcessJobs();
 }
 async Task<bool> IsLibraryAppInstalled(Job job){
  if(job.source=="msstore"){
   var apps=await ReadWindowsApps();
   return apps.Contains(job.id=="9WZDNCRFJBMP"?"Microsoft.WindowsStore":"Microsoft.GamingApp");
  }
  var catalogApp=Apps.Select(row=>row.Split('|')).First(app=>app[2]==job.id);
  return await Task.Run(()=>Installed().Any(entry=>MatchesDesktopApp(entry,job.id,catalogApp[4])));
 }
 static async Task<bool> WaitForRemoval(Func<Task<bool>> isInstalled,CancellationToken token,TimeSpan interval){
  try{
   while(await isInstalled())await Task.Delay(interval,token);
   return true;
  }catch(OperationCanceledException){return false;}
 }
 async Task VerifyRemoval(Job job){
  using(var check=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
   check.CancelAfter(TimeSpan.FromMinutes(10));
   job.RemovalCheck=check;
   job.transfer="Waiting for uninstall…";
   UpdateQueue();
   try{
    if(await WaitForRemoval(()=>IsLibraryAppInstalled(job),check.Token,TimeSpan.FromSeconds(1))){
     job.phase="Completed";
     job.output="Uninstall verified.";
    }else{
     job.phase="Still installed";
     job.output="Windows still lists "+job.name+" as installed. Finish or close its uninstaller before retrying.";
    }
   }finally{job.RemovalCheck=null;}
  }
 }
 void UpdateQueue(){
  if(page!="Downloads"||queueText==null)return;int finished=queue.Count(j=>j.phase!="Queued"&&j.phase!="Working");progress.Maximum=Math.Max(1,queue.Count);progress.Value=finished;
  queueText.Text=finished+" of "+queue.Count+" finished    /    "+queue.Count(j=>j.phase=="Queued")+" queued"+(paused?"    /    Paused after current job":"");
  foreach(var j in queue){
   if(j.state!=null)j.state.Text=j.phase=="Working"&&j.transfer!=""?j.transfer:j.phase;
   if(j.cancel!=null){
    j.cancel.IsEnabled=j.phase=="Queued"||j.RemovalCheck!=null;
    j.cancel.Content=j.RemovalCheck!=null?"Stop waiting":"Cancel";
    j.cancel.ToolTip=j.RemovalCheck!=null?"Stop checking. Close the vendor’s uninstaller separately.":null;
   }
   if(j.QueueIcon!=null){
    bool completed=j.phase=="Completed";
    j.QueueIcon.Text=completed?"\uE73E":"\uE896";
    j.QueueIcon.Foreground=B(completed?"#63DF9A":accent);
   }
   if(j.DownloadBar==null)continue;
   bool installing=j.phase=="Working"&&j.transfer=="Installing…";
   bool downloading=j.phase=="Working"&&j.transfer.StartsWith("Downloading",StringComparison.Ordinal);
   int percent=0;
   bool measured=downloading&&int.TryParse(j.transfer.Substring("Downloading".Length).Trim().TrimEnd('%'),out percent);
   j.DownloadBar.Visibility=downloading||j.phase=="Completed"?Visibility.Visible:Visibility.Collapsed;
   j.DownloadBar.IsIndeterminate=downloading&&!measured&&SystemParameters.ClientAreaAnimation;
   j.DownloadBar.Value=j.phase=="Completed"?100:measured?percent:0;
   j.InstallTrack.Visibility=installing?Visibility.Visible:Visibility.Collapsed;
  }
 }
 async void ProcessJobs(){
  if(processing||test)return;processing=true;activeJobs++;
  try{while(!paused){
   var j=queue.FirstOrDefault(x=>x.phase=="Queued");if(j==null)break;j.phase="Working";j.transfer="Preparing…";j.started=DateTime.Now;UpdateQueue();
   try{
    string cmd=j.op+" --id "+Q(j.id)+" --exact --source "+j.source+" --disable-interactivity --accept-source-agreements";
    if(j.op=="uninstall"){
     j.transfer="Uninstalling…";UpdateQueue();
     j.output=await Run(Winget,cmd+" --interactive",false,3600);
     await VerifyRemoval(j);
    }else{
     cmd+=" --accept-package-agreements --no-upgrade";
     if(!j.acceptStoreAgreements)cmd+=" --silent";
     j.output=j.acceptStoreAgreements?await RunStoreInstall(j,cmd):await RunDesktopInstall(j,cmd);
     j.phase="Completed";
    }
    installed=null;
    if(j.source=="msstore")installedWindowsApps=null;
    if(page=="App Library")Go(page);
   }catch(Exception ex){j.phase="Failed";j.output=ex.Message;}
   Log(j.op+" "+j.id+"  "+j.phase+"\n"+Cut(j.output,2000));UpdateQueue();Status(j.id+"  ·  "+j.phase);
  }}finally{processing=false;activeJobs--;}
 }
 void Downloads(){
  Intro("Downloads","Track apps queued for download and installation.");
  Group("Queue");
  queueText=Add(T("",14,TextColor,true));progress=Add(new ProgressBar{Height=7,Foreground=B(accent),Background=B(Line),BorderThickness=M()});
  Bar(Btn(paused?"Resume queue":"Pause after current",()=>{paused=!paused;Go(page);if(!paused)ProcessJobs();}),Btn("Clear finished",()=>{queue.RemoveAll(j=>j.phase!="Queued"&&j.phase!="Working");Go(page);}),Btn("Open folder",()=>{Directory.CreateDirectory(downloadPath);Open(downloadPath);}),Btn("Activity log",ShowLog));
  if(queue.Count==0)Row("Queue is empty","Choose Install in the App Library.",Btn("Browse apps",()=>Go("App Library"),true),0xE896);
  foreach(var j in queue){
   var p=Stack(true);j.state=Place(p,T(j.phase,13,Muted,true));j.state.Margin=M(0,0,10);
   j.cancel=Place(p,Btn("Cancel",()=>{if(j.phase=="Queued"){j.phase="Cancelled";UpdateQueue();}else if(j.RemovalCheck!=null)j.RemovalCheck.Cancel();}));
   Place(p,Btn("Details",()=>Info(j.output.Length==0?j.phase:Cut(j.output,1600)))).Margin=M(5);
   j.QueueIcon=IconText(0xE896,17,accent);
   Row(j.name??j.id,"",p,0xE896,j.QueueIcon);
   j.DownloadBar=Add(new ProgressBar{Height=5,Maximum=100,Foreground=B(accent),Background=B(Line),BorderThickness=M(),Visibility=Visibility.Collapsed},8);
   j.InstallTrack=Add(new Grid{Height=5,Background=B(Line),ClipToBounds=true,Visibility=Visibility.Collapsed},8);
   var track=j.InstallTrack;
   var motion=new TranslateTransform();
   var sweep=Place(track,new Border{Width=68,Background=B(accent),HorizontalAlignment=HorizontalAlignment.Left,RenderTransform=motion});
   Action refreshSweep=()=>{
    motion.BeginAnimation(TranslateTransform.XProperty,null);
    if(!track.IsVisible||!SystemParameters.ClientAreaAnimation||track.ActualWidth<=0)return;
    motion.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-sweep.Width,track.ActualWidth,TimeSpan.FromMilliseconds(720)){RepeatBehavior=RepeatBehavior.Forever});
   };
   track.SizeChanged+=(s,e)=>refreshSweep();
   track.IsVisibleChanged+=(s,e)=>refreshSweep();
  }UpdateQueue();Note("Pause takes effect after the current job. You can cancel a queued job. WinGet controls active installs.");
 }

 class Device {public string Name;public string[] Ids;}
 static Device[] Devices(){
  using(var q=new ManagementObjectSearcher("SELECT Name, HardwareID, CompatibleID, DeviceID, Present FROM Win32_PnPEntity WHERE ConfigManagerErrorCode = 28")){
   using(var set=q.Get())return set.Cast<ManagementObject>().Where(d=>!(d["Present"] is bool)||((bool)d["Present"])).Select(d=>new Device{Name=Val(d["Name"],Val(d["DeviceID"])),Ids=((d["HardwareID"] as string[])??new string[0]).Concat((d["CompatibleID"] as string[])??new string[0]).ToArray()}).ToArray();
  }
 }
 static string[] FindInf(string folder,Device[] list){
  var ids=new HashSet<string>(list.SelectMany(d=>d.Ids),StringComparer.OrdinalIgnoreCase);var found=new List<string>();
  if(ids.Count!=0)foreach(string path in FilesUnder(folder,"*.inf")){
   try{if(File.ReadLines(path,Encoding.Default).Any(line=>{string s=line.Split(';')[0];return s.IndexOf('=')>=0&&s.Split(',').Skip(1).Any(v=>ids.Contains(v.Trim().Trim('"')));})){found.Add(path);}}catch{}
  }return found.ToArray();
 }
 bool graphicsDriversTab;
 GraphicsAdapter[] graphicsAdapters;
 bool detectingGraphics;
 sealed class GraphicsAdapter{
  public string Name,Version,Vendor;
 }
 static string GraphicsVendor(string deviceId){
  if(deviceId.StartsWith(@"PCI\VEN_1002&",StringComparison.OrdinalIgnoreCase))return "AMD";
  if(deviceId.StartsWith(@"PCI\VEN_10DE&",StringComparison.OrdinalIgnoreCase))return "NVIDIA";
  if(deviceId.StartsWith(@"PCI\VEN_8086&",StringComparison.OrdinalIgnoreCase))return "Intel";
  return "";
 }
 static GraphicsAdapter[] ReadGraphicsAdapters(){
  using(var query=new ManagementObjectSearcher("SELECT Name, DriverVersion, PNPDeviceID FROM Win32_VideoController")){
   query.Options.Timeout=TimeSpan.FromSeconds(8);
   using(var rows=query.Get())return rows.Cast<ManagementObject>().Select(row=>new GraphicsAdapter{
    Name=Val(row["Name"],"Unknown display adapter"),Version=Val(row["DriverVersion"],"Unavailable"),
    Vendor=GraphicsVendor(Val(row["PNPDeviceID"],""))
   }).ToArray();
  }
 }
 async void DetectGraphicsAdapters(){
  detectingGraphics=true;
  try{graphicsAdapters=await Task.Run(()=>ReadGraphicsAdapters());}
  catch(ManagementException){graphicsAdapters=new GraphicsAdapter[0];}
  catch(System.Runtime.InteropServices.COMException){graphicsAdapters=new GraphicsAdapter[0];}
  catch(UnauthorizedAccessException){graphicsAdapters=new GraphicsAdapter[0];}
  finally{detectingGraphics=false;}
  if(page=="Drivers"&&graphicsDriversTab)Go("Drivers");
 }
 void GraphicsVendorRow(string vendor,string family,string tool,string autoPage,string manualPage){
  bool matched=graphicsAdapters!=null&&graphicsAdapters.Any(adapter=>adapter.Vendor==vendor);
  var auto=Btn("Auto-detect drivers",()=>Open(autoPage),matched);
  auto.ToolTip="Open the official "+tool+" download page";
  var manual=Btn("Find driver manually",()=>Open(manualPage));
  var row=Row(vendor,family+"\n"+tool,Buttons(auto,manual),0xE7F4);
  if(matched)row.BorderBrush=B(accent);
 }
 void GraphicsDrivers(){
  Intro("Graphics Drivers","Find drivers for your graphics hardware.");
  var detected=Stack();
  Place(detected,T("Detected on this PC",13,accent,true));
  if(graphicsAdapters==null)Place(detected,T("Detecting graphics hardware…",14,Muted));
  else if(graphicsAdapters.Length==0)Place(detected,T("Graphics hardware could not be identified.",14,Muted));
  else foreach(var adapter in graphicsAdapters){
   var line=Place(detected,Cols(-1,0),0,0);
   Place(line,T(adapter.Name,16,TextColor,true,true));
   Place(line,T("Driver "+adapter.Version,13,Muted),1).Margin=M(12,0,0,0);
   line.Margin=M(0,6,0,0);
  }
  Add(Box(detected),12);
  const string amd="https://www.amd.com/en/support/download/drivers.html";
  GraphicsVendorRow("AMD","Radeon RX / integrated Radeon","AMD Auto-Detect and Install",amd,amd+"#drivers");
  bool workstation=graphicsAdapters!=null&&graphicsAdapters.Any(adapter=>adapter.Vendor=="NVIDIA"&&
   Regex.IsMatch(adapter.Name,@"Quadro|RTX\s+[A-Z]?\d{3,4}\s+Ada|RTX\s+[A-Z]?\d{3,4}\s+Blackwell|\bRTX\s+A\d",RegexOptions.IgnoreCase));
  GraphicsVendorRow("NVIDIA","GeForce RTX / GTX / Quadro",workstation?"NVIDIA App for Enterprise":"NVIDIA App",
   workstation?"https://www.nvidia.com/en-us/software/nvidia-app-enterprise/":"https://www.nvidia.com/en-us/software/nvidia-app/",
   "https://www.nvidia.com/en-us/drivers/");
  GraphicsVendorRow("Intel","Arc / Iris Xe / UHD","Intel Driver & Support Assistant",
   "https://www.intel.com/content/www/us/en/support/detect.html","https://www.intel.com/content/www/us/en/download-center/home.html");
  if(graphicsAdapters==null&&!detectingGraphics&&!test)DetectGraphicsAdapters();
 }
 void Drivers(){
  Bar(Btn("Device drivers",()=>{graphicsDriversTab=false;Go("Drivers");},!graphicsDriversTab),
   Btn("Graphics Drivers",()=>{graphicsDriversTab=true;Go("Drivers");},graphicsDriversTab));
  if(graphicsDriversTab){GraphicsDrivers();return;}
  Intro("Drivers","Check installed devices or match missing drivers to local INF packages.");
  var info=Result("Missing drivers    /    "+PC("Missing drivers")+"\nWindows Update    /    "+UpdateState());var list=Stack();
  Bar(Btn("Scan devices",()=>Work("Reading devices…",async()=>{var devices=await Task.Run(()=>Devices());info.Text=devices.Length+" missing drivers\n"+string.Join("\n",devices.Select(d=>d.Name+"   "+d.Ids.FirstOrDefault()));}),true),
  Btn("Installed drivers",()=>Work("Building inventory…",async()=>{var drivers=await Task.Run(()=>{using(var q=new ManagementObjectSearcher("SELECT DeviceName,DriverProviderName,DriverVersion FROM Win32_PnPSignedDriver"))using(var set=q.Get())return set.Cast<ManagementObject>().Select(x=>Val(x["DeviceName"])+"   /   "+Val(x["DriverProviderName"])+"   /   "+Val(x["DriverVersion"])).OrderBy(n=>n).ToArray();});Inspect(drivers.Length+" installed drivers",drivers);})),
  Btn("Device Manager",()=>Open(Tool("devmgmt.msc"))));
  Row("Offline driver installer","Select a vendor folder. Matches are candidates. Windows validates and ranks them before installing.",Btn("Browse folder",()=>{
   var selected=ChooseFolder("Select a folder with extracted driver packages");if(selected==null)return;list.Children.Clear();
   Work("Scanning driver packages…",async()=>{var found=await Task.Run(()=>FindInf(selected,Devices()));info.Text=found.Length+" matching INF files   /   "+selected;
    foreach(var file in found){string path=file;var b=Place(list,Btn("Review    /    "+path,()=>{
     if(Ask("Request installation through PnPUtil?\n\n"+path+"\n\nContinue only for trusted driver packages."))Work("Installing driver…",async()=>{info.Text=await Run(Tool("pnputil.exe"),"/add-driver "+Q(path)+" /install",true,600);await RefreshPC();});}));
     b.Content=T("Review    /    "+path,13,TextColor,false,true);b.Margin=M(0,0,0,6);}
   });}),0xE8B7);Add(list);
  Group("Driver publishers");
  foreach(var package in driverPackages)PortableDriverRow(package);
 }

}
