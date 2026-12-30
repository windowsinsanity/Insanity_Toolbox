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
   if(page=="App Library"||page=="Package Manager"||page=="Downloads")Go(page);
  }
 }
 static string[] Apps={
 "Browsers|Chrome|Google.Chrome|https://www.google.com/chrome/|Google Chrome",
 "Browsers|Firefox|Mozilla.Firefox|https://www.mozilla.org/firefox/new/|Mozilla Firefox",
 "Browsers|Opera|Opera.Opera|https://www.opera.com/download|Opera",
 "Browsers|Brave|Brave.Brave|https://brave.com/download/|Brave",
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
 static string[] StoreItems={"Calculator","Snipping Tool","Sticky Notes","Photos","Microsoft Paint","Windows Camera","Windows Terminal","Windows Notepad","Xbox","OneNote","Microsoft 365","Phone Link","NVIDIA Control Panel","Intel Graphics Command Center","Spotify","Telegram Desktop","WhatsApp"};
 static string[] StoreNames={"Microsoft.WindowsCalculator","Microsoft.ScreenSketch","Microsoft.MicrosoftStickyNotes","Microsoft.Windows.Photos","Microsoft.Paint","Microsoft.WindowsCamera","Microsoft.WindowsTerminal","Microsoft.WindowsNotepad","Microsoft.GamingApp","Microsoft.Office.OneNote","Microsoft.MicrosoftOfficeHub","Microsoft.YourPhone","NVIDIACorp.NVIDIAControlPanel","AppUp.IntelGraphicsExperience","SpotifyAB.SpotifyMusic","TelegramMessengerLLP.TelegramDesktop","5319275A.WhatsAppDesktop"};
 static string BrowserRuntime(string dir,string filename){
  try{
   foreach(var root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Local}){
    string path=Path.Combine(root,"Microsoft",dir,"Application");if(!Directory.Exists(path))continue;
    foreach(string p in new[]{path}.Concat(Directory.GetDirectories(path).OrderByDescending(x=>x))){
     var file=Path.Combine(p,filename);if(File.Exists(file))return Val(FileVersionInfo.GetVersionInfo(file).ProductVersion,"Detected");
    }
   }
  }catch{return "Unavailable";}return "Not found in standard folders";
 }
 static string[] Installed(){
  var set=new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
  foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})foreach(var path in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"}){
   try{using(var k=hive.OpenSubKey(path)){if(k==null)continue;foreach(var n in k.GetSubKeyNames())try{using(var item=k.OpenSubKey(n)){
    string title=Val(item.GetValue("DisplayName"),"");if(title==""||Convert.ToString(item.GetValue("SystemComponent"))=="1")continue;set.Add(title+"     "+Val(item.GetValue("DisplayVersion"),""));}}catch{}}}catch{}
  }return set.ToArray();
 }
 string category="Browsers";HashSet<string> selectedApps=new HashSet<string>();string[] installed;
 void Library(){
  Intro("App Library","Choose software, then review your selection. Use the arrow icons for publisher sites.");
  if(installed==null)installed=Installed();
  Bar(new[]{"Browsers","Archives","Runtimes","Media","Tools","Gaming","Windows Apps"}.Select(n=>Btn(n,()=>{category=n;Go(page);},category==n)).ToArray());
  if(category=="Windows Apps"){
   Row("Microsoft Store & App Installer",ManagerState,Btn("Repair options",()=>Open("ms-settings:appsfeatures")),0xE71D);
   Row("Microsoft Store", "Install the Store app on demand from Microsoft.",
    Btn("Install Microsoft Store",()=>QueuePackages(new[]{"9WZDNCRFJBMP"},"install","msstore","Microsoft Store")),0xE71D);
   Row("Xbox", "Install the Xbox app on demand. Xbox sign-in or Gaming Services may be required.",
    Btn("Install Xbox",()=>QueuePackages(new[]{"9MV0B5HZVK9Z"},"install","msstore","Xbox")),0xE7FC);
   Bar(Btn("App Installer ↗",()=>Open("https://learn.microsoft.com/windows/package-manager/winget/#install-winget")),Btn("WebView2 ↗",()=>Open("https://developer.microsoft.com/microsoft-edge/webview2/#download")),Btn("Local package",()=>{var d=new OpenFileDialog{Filter="Windows app packages|*.msix;*.msixbundle;*.appx;*.appxbundle"};if(d.ShowDialog(this)==true&&Ask("Open this package with Windows App Installer?\n"+d.FileName))Open(d.FileName);}));
   var testState=Result("Edge browser   /   "+BrowserRuntime("Edge","msedge.exe")+"\nWebView2       /   "+BrowserRuntime("EdgeWebView","msedgewebview2.exe"));
   var cards=new List<Button>();
   Bar(Btn("Check installed apps",()=>Work("Reading app registrations…",async()=>{
    string apps=await Run(ps,PSArgs("$ErrorActionPreference='Stop'; Get-AppxPackage | ForEach-Object { $_.Name }"));
    var found=new HashSet<string>(apps.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
    if(found.Count==0||apps=="Completed.")throw new IOException("No package information available.");
    string summary=string.Join("     ",new[]{"Microsoft.WindowsStore","Microsoft.DesktopAppInstaller","Microsoft.GamingApp"}.Select((pkg,i)=>new[]{"Store","App Installer","Xbox"}[i]+(found.Contains(pkg)?"  ✓":"  —")));
    testState.Text=testState.Text.Split('\n')[0]+"\n"+testState.Text.Split('\n')[1]+"\n"+summary;
    for(int k=0;k<cards.Count;k++)cards[k].Content=StoreItems[k]+(found.Contains(StoreNames[k])?"    ✓":"")+"    ↗";
    Status("Checked app registrations for this user.");
   }),true),Btn("Edge ↗",()=>Open("https://www.microsoft.com/edge/download")),Btn("Installed apps",()=>Open("ms-settings:appsfeatures")));
   Group("Store catalog");Note("Search Microsoft’s catalog. Availability depends on your Windows components, region and license.");
   var grid=Add(new System.Windows.Controls.Primitives.UniformGrid{Columns=2});foreach(string label in StoreItems){var b=Place(grid,Btn(label+"    ↗",()=>Open("https://apps.microsoft.com/search?query="+Uri.EscapeDataString(label))));cards.Add(b);b.Margin=M(0,0,7,8);b.Height=38;}return;
  }
  if(!canDownload)Note(ManagerState);
  var count=T("",13,accent,true);Action counter=()=>count.Text=selectedApps.Count+" selected across categories";counter();
  foreach(string[] a in Apps.Select(t=>t.Split('|')).Where(x=>x[0]==category)){
   string id=a[2];var ctrl=Stack(true);var b=Place(ctrl,Glyph(0xE8A7,"Open publisher page",()=>Open(a[3])));b.Margin=M(0,0,10);
   var toggle=Place(ctrl,Switch(selectedApps.Contains(id),on=>{if(on)selectedApps.Add(id);else selectedApps.Remove(id);counter();}));AutomationProperties.SetName(toggle,a[1]);
   bool found=installed.Any(s=>s.StartsWith(a[4],StringComparison.OrdinalIgnoreCase)||
    (id.StartsWith("Microsoft.VCRedist.")&&s.StartsWith("Microsoft Visual C++ v14 Redistributable ("+id.Split('.').Last()+")",StringComparison.OrdinalIgnoreCase)));Row(a[1],id+(found?"   ·   Detected":""),ctrl,category=="Browsers"?0xE774:0xE71D);
  }
  Add(count);
  var install=Btn("Review installs",()=>ReviewApps("install"),true,0xE896);install.IsEnabled=HasWinget;
  var download=Btn("Download only",()=>ReviewApps("download"));download.Visibility=canDownload?Visibility.Visible:Visibility.Collapsed;
  Bar(install,download,Btn("Clear selection",()=>{selectedApps.Clear();Go(page);}),Btn("Save list",()=>SaveText("Insanity app list.txt",string.Join(Environment.NewLine,selectedApps))),Btn("Load list",()=>{var d=new OpenFileDialog{Filter="App list|*.txt"};if(d.ShowDialog(this)==true){var allowed=Apps.Select(s=>s.Split('|')[2]);selectedApps=new HashSet<string>(File.ReadLines(d.FileName).Take(1000).Intersect(allowed));Go(page);}}));
 }
 void ReviewApps(string op){if(selectedApps.Count==0){Status("Select one or more apps first.");return;}if(QueuePackages(selectedApps.ToArray(),op,"winget"))selectedApps.Clear();}
 static bool ValidId(string id){return Regex.IsMatch(id,@"^[a-zA-Z0-9][a-zA-Z0-9._+\-]{0,159}$");}
 void Packages(){
  Intro("Package Manager","Search software, inspect installed programs and review individual changes.");
  Note(ManagerState);
  string source="winget";var src=T("Source   /   WinGet",13,accent,true);
  Bar(Btn("WinGet",()=>{source="winget";src.Text="Source   /   WinGet";}),Btn("Microsoft Store",()=>{source="msstore";src.Text="Source   /   Microsoft Store";}),src);
  var query=Field("","Search term or exact package ID");query.MaxLength=160;Add(Hint(query,"Search by name or exact package ID"));
  var outbox=Field("","Package results");outbox.FontFamily=new FontFamily("Consolas");outbox.IsReadOnly=true;outbox.TextWrapping=TextWrapping.Wrap;outbox.Height=226;outbox.VerticalContentAlignment=VerticalAlignment.Top;outbox.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
  Action local=()=>{installed=Installed();string[] list=installed.Where(x=>x.IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToArray();outbox.Text=list.Length+" installed desktop programs\n\n"+string.Join("\n",list);};
  Action<string> find=op=>{
   string keyword=query.Text.Trim();if(!HasWinget){Status("WinGet unavailable.");return;}
   if(op!="upgrade"&&!Regex.IsMatch(keyword,@"^[\p{L}0-9][\p{L}0-9._+ \-]{0,159}$")){Status("Enter a name or package ID.");return;}
   string cmd=op+(op=="upgrade"?"":op=="show"?" --exact --id "+Q(keyword):" --query "+Q(keyword))+" --source "+source+" --disable-interactivity";
   Work("Reading packages…",async()=>{outbox.Text="Searching…";try{outbox.Text=await Run(Winget,cmd,false,90);}catch(Exception ex){outbox.Text=ex.Message+"\nCheck App Installer and your WinGet source agreements.";}});};
  Bar(Btn("Search",()=>find("search"),true,0xE721),Btn("Installed",local),Btn("Updates",()=>find("upgrade")),Btn("Details",()=>find("show")),Btn("App settings",()=>Open("ms-settings:appsfeatures")));
  query.KeyDown+=(s,e)=>{if(e.Key==Key.Enter)find("search");};Add(outbox);local();
  Note("Use the exact package ID from Search for actions below. WinGet can require a source agreement before first use.");
  if(HasWinget)Bar(new[]{"install","upgrade","download","uninstall"}.Where(action=>action!="download"||canDownload).Select(action=>Btn(CultureInfo.InvariantCulture.TextInfo.ToTitleCase(action),()=>QueuePackages(new[]{query.Text.Trim()},action,source))).ToArray());
  Row("Windows Apps","Browse the Store catalog and check components.",Btn("View catalog",()=>{category="Windows Apps";Go("App Library");}));
 }
 class Job{public string id,name,op,source,phase="Queued",transfer="";public DateTime started;public string output="";public TextBlock state;public Button cancel;public Uri url;public CancellationTokenSource stop;public bool acceptStoreAgreements;}
 static string StoreProgress(string message,string id){
  var match=Regex.Match(message,@"^Progress Update:\s*Item\s*=\s*"+Regex.Escape(id)+@"\s+Progress Stage\s*=\s*(\w+),\s*Completed\s*=\s*(\d+),\s*Total\s*=\s*(\d+)");
  if(!match.Success)return null;
  string stage=match.Groups[1].Value;
  if(stage=="Installing")return "Working";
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
 List<Job> queue=new List<Job>();bool processing,paused;TextBlock queueText;ProgressBar progress;string downloadPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Insanity Downloads");
 bool QueuePackages(string[] ids,string op,string source,string storeApp=null){
  if(!HasWinget){Info("Install App Installer or use the publisher links in App Library.");return false;}
  if(ids.Any(id=>!ValidId(id))){Info("Enter an exact package ID in the search field.");return false;}
  string confirmation=storeApp==null
   ?"Confirm "+op+" via "+source+"?\n\n"+string.Join("\n",ids)+(op=="download"?"\n\nSave to "+downloadPath:"")+"\n\nCheck the publisher and package IDs. Installers may ask for administrator approval."
   :"Install "+storeApp+" from Microsoft?\n\nContinuing accepts Microsoft's Store source and package agreements for this install.";
  if(!Ask(confirmation))return false;
  foreach(var id in ids)queue.Add(new Job{id=id,name=storeApp,op=op,source=source,acceptStoreAgreements=storeApp!=null});Go("Downloads");ProcessJobs();return true;
 }
 void UpdateQueue(){
  if(page!="Downloads"||queueText==null)return;int finished=queue.Count(j=>j.phase!="Queued"&&j.phase!="Working");progress.Maximum=Math.Max(1,queue.Count);progress.Value=finished;
  queueText.Text=finished+" of "+queue.Count+" finished    /    "+queue.Count(j=>j.phase=="Queued")+" queued"+(paused?"    /    Paused after current job":"");
  foreach(var j in queue){if(j.state!=null)j.state.Text=j.phase=="Working"&&j.transfer!=""?j.transfer:j.phase;if(j.cancel!=null)j.cancel.IsEnabled=j.phase=="Queued"||(j.phase=="Working"&&j.stop!=null);}
 }
 async void ProcessJobs(){
  if(processing||test)return;processing=true;activeJobs++;
  try{while(!paused){
   var j=queue.FirstOrDefault(x=>x.phase=="Queued");if(j==null)break;j.phase="Working";j.started=DateTime.Now;UpdateQueue();
   try{
    if(j.url!=null){
     using(j.stop=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
      j.stop.CancelAfter(TimeSpan.FromHours(2));UpdateQueue();
      try{await Fetch(j,j.stop.Token);j.phase="Completed";}catch{if(!j.stop.IsCancellationRequested)throw;j.phase="Cancelled";j.output="Stopped or timed out.";}
     }
     j.stop=null;
    }else{
    string cmd=j.op+" --id "+Q(j.id)+" --exact --source "+j.source+" --disable-interactivity";
    if(j.op=="download"){Directory.CreateDirectory(downloadPath);cmd+=" --download-directory "+Q(downloadPath);}
    if(j.op=="install")cmd+=j.acceptStoreAgreements
     ?" --accept-source-agreements --accept-package-agreements --no-upgrade"
     :" --interactive --no-upgrade";
    j.output=j.acceptStoreAgreements?await RunStoreInstall(j,cmd):await Run(Winget,cmd,false,3600);j.phase="Completed";installed=null;}
   }catch(Exception ex){j.phase="Failed";j.output=(j.url==null?ex.Message:ConnectionProblem(ex));j.stop=null;}
   Log(j.op+" "+j.id+"  "+j.phase+"\n"+Cut(j.output,2000));UpdateQueue();Status(j.id+"  ·  "+j.phase);
  }}finally{processing=false;activeJobs--;}
 }
 void Downloads(){
  Intro("Downloads","Save software files or manage this session’s package jobs.");
  DownloadForm();Group("Queue");
  queueText=Add(T("",14,TextColor,true));progress=Add(new ProgressBar{Height=7,Foreground=B(accent),Background=B(Line),BorderThickness=M()});
  Bar(Btn(paused?"Resume queue":"Pause after current",()=>{paused=!paused;Go(page);if(!paused)ProcessJobs();}),Btn("Clear finished",()=>{queue.RemoveAll(j=>j.phase!="Queued"&&j.phase!="Working");Go(page);}),Btn("Open folder",()=>{Directory.CreateDirectory(downloadPath);Open(downloadPath);}),Btn("Activity log",ShowLog));
  if(queue.Count==0)Row("Queue is empty",canDownload?"Choose Download only from the App Library or enter an exact package ID.":"Select an app in the library and review the install to start.",Btn("Browse apps",()=>Go("App Library"),true),0xE896);
  foreach(var j in queue){
   var p=Stack(true);j.state=Place(p,T(j.phase,13,Muted,true));j.state.Margin=M(0,0,10);
   j.cancel=Place(p,Btn("Cancel",()=>{if(j.phase=="Queued"){j.phase="Cancelled";UpdateQueue();}else if(j.stop!=null)j.stop.Cancel();}));
   Place(p,Btn("Details",()=>Info(j.output.Length==0?j.phase:Cut(j.output,1600)))).Margin=M(5);
   Row(j.name??j.id,j.op+"    /    "+j.source,p,0xE896);
  }UpdateQueue();Note("Pause takes effect after the current job. You can cancel a direct download or a queued job. WinGet controls its active jobs.");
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
 void Drivers(){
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
  if(UpdateState()!="Unavailable")Link("Optional Windows updates","See any driver offers available through Windows.","ms-settings:windowsupdate-optionalupdates");
 }

}
