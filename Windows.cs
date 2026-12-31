using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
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

 int activeJobs;string busyMessage;
 CancellationTokenSource lifetime=new CancellationTokenSource();
 static string ps{get{return Tool(@"WindowsPowerShell\v1.0\powershell.exe");}}
 static string PSArgs(string script){return "-NoLogo -NoProfile -NonInteractive -Command "+Q(script);}
 static async Task<string> ReadProcessOutput(StreamReader reader,Action<string> onLine){
  var result=new StringBuilder();
  string line;
  while((line=await reader.ReadLineAsync())!=null){result.AppendLine(line);onLine(line);}
  return result.ToString();
 }
 static async Task<string> Run(string file,string args,bool elevated=false,int timeout=120,string cwd=null,Action<string> onLine=null){
  if(test&&elevated)throw new InvalidOperationException("Test mode refused elevation.");
  var si=new ProcessStartInfo(file,args){UseShellExecute=elevated,CreateNoWindow=!elevated,WorkingDirectory=cwd??SystemDir,RedirectStandardOutput=!elevated,RedirectStandardError=!elevated};
  if(elevated){si.Verb="runas";si.WindowStyle=ProcessWindowStyle.Hidden;}
  using(var p=Process.Start(si)){
   var stdout=elevated?Task.FromResult(""):onLine==null?p.StandardOutput.ReadToEndAsync():ReadProcessOutput(p.StandardOutput,onLine);var stderr=elevated?Task.FromResult(""):p.StandardError.ReadToEndAsync();
   if(!await Task.Run(()=>p.WaitForExit(timeout*1000))){if(!elevated)try{p.Kill();}catch{}throw new TimeoutException("Timed out waiting for "+Path.GetFileName(file)+". Check the current state before retrying.");}
   string text=((await stdout)+"\n"+(await stderr)).Trim();
   if(file.Equals(Tool("compact.exe"),StringComparison.OrdinalIgnoreCase)&&args.Equals("/CompactOS:query",StringComparison.OrdinalIgnoreCase)&&text.Length>0&&(p.ExitCode==101||p.ExitCode==102))return text;
   if(p.ExitCode!=0&&p.ExitCode!=3010)throw new InvalidOperationException(Path.GetFileName(file)+" returned 0x"+p.ExitCode.ToString("X8")+"\n"+Cut(text,900));
   return p.ExitCode==3010?"Completed. Restart required.":text.Length==0?"Completed.":text;
  }
 }
 async void Work(string msg,Func<Task> task){
  if(busyMessage!=null){Info("Please wait for the current task to finish.");return;}
  activeJobs++;busyMessage=msg;Status(msg);try{await task();Log(msg+" — finished");if(status.Text==msg)Status("Finished");}
  catch(Exception ex){Error(ex);}finally{busyMessage=null;activeJobs--;}
 }
 static string UpdateState(){try{using(var s=new System.ServiceProcess.ServiceController("wuauserv"))return s.Status.ToString();}catch{return "Unavailable";}}
 void Utilities(){
  Intro("Windows Utilities","Open Windows tools and check optional services.");
  Group("Device services");
  string[] ids={"Spooler","WbioSrvc","TabletInputService","WSearch"};string[] names={"Printer spooler","Windows Hello biometrics","Touch keyboard and handwriting","Windows Search"};
  for(int i=0;i<ids.Length;i++){string state="Unavailable";try{using(var svc=new System.ServiceProcess.ServiceController(ids[i]))state=svc.Status.ToString();}catch{}
   Row(names[i],state+"    /    "+ids[i],Btn("Services",()=>Open(Tool("services.msc"))),0xE950);}
  Group("Windows settings");
  Link("Clipboard history","Manage clipboard preferences.","ms-settings:clipboard",0xE77F);
  Link("Startup apps","Review what runs at sign-in.","ms-settings:startupapps",0xE768);
  Link("Installed apps","Repair or uninstall software.","ms-settings:appsfeatures",0xE71D);
  Link("Storage","Review disk usage and temporary files.","ms-settings:storagesense",0xEDA2);
  Link("Search indexing","Review indexed locations and rebuild options.","ms-settings:cortana-windowssearch");
  Link("System Restore","Open the restore wizard.",Tool("rstrui.exe"),0xE777);
  Link("Recovery","Review available recovery options.","ms-settings:recovery",0xE72C);
  Link("Network connections","View available adapters.",Tool("ncpa.cpl"),0xE774);
  Link("Task Manager","Review running applications.",Tool("taskmgr.exe"),0xE9D9);
  Group("Devices and appearance");
  Bar(Btn("Bluetooth",()=>Open("ms-settings:bluetooth")),Btn("Mouse",()=>Open("ms-settings:mousetouchpad")),Btn("Displays",()=>Open("ms-settings:display")),Btn("Wallpaper",()=>Open("ms-settings:personalization-background")),Btn("Taskbar",()=>Open("ms-settings:taskbar")));
 }
 void AdminTask(string action){
  if(!Ask("Request administrator approval for this action?\n\n"+(action=="DisableUpdates"?"Request an automatic update policy until January 1, 2099. This can leave security fixes uninstalled. Manual updates remain available.":action=="RestoreUpdates"?"Remove the Insanity automatic update override.":"A separate dialog will ask for a new local name. The profile folder will stay the same.")))return;
  var args="-NoProfile -STA -ExecutionPolicy RemoteSigned -File "+Q(FileAt("Insanity Admin.ps1"))+" -Graphical -Action "+action+" -AccountSid "+WindowsIdentity.GetCurrent().User.Value;
  Work("Waiting for administrator action",async()=>{await Run(ps,args,true,900);if(page=="Accounts & Updates")Go(page);});
 }
 void Accounts(){
  Intro("Accounts & Updates","Local account tools and Windows servicing status.");
  Group(Environment.UserName);Row("Display name","Change the name shown for your local account.",Btn("Change name",()=>AdminTask("DisplayName")),0xE77B);
  Row("Sign-in name","Rename the local user without moving the profile directory.",Btn("Rename",()=>AdminTask("RenameAccount")),0xE70F);
  Link("Account settings","Microsoft and work accounts are managed in Windows.","ms-settings:yourinfo",0xE77B);
  Group("Windows Update");
  var state=UpdateState();var policy=Val(Read(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU","NoAutoUpdate"),"Default");
  Row("Service  ·  "+state,"Automatic update policy  /  "+(policy=="1"?"Disabled by policy":"No disable policy detected"),Btn("Open Windows Update",()=>Open("ms-settings:windowsupdate")),0xE895);
  if(state!="Unavailable"){
   Row("Pause automatic updates until 2099","Request a pause with scheduled policy restoration on January 1, 2099. Manual updates remain available. Managed policies may override this setting.",Btn("Review pause",()=>AdminTask("DisableUpdates")),0xE769);
  }else Note("The Windows Update service is unavailable on this image.");
  if(Read(@"HKEY_LOCAL_MACHINE\SOFTWARE\Insanity Toolbox\Update Policy","PreviousNoAutoUpdate")!=null)
   Row("Restore policy","Undo the Insanity override.",Btn("Restore",()=>AdminTask("RestoreUpdates")),0xE777);
  Link("Windows edition",PC("Windows")+"   /   "+PC("Version")+"   /   "+PC("Build"),"ms-settings:activation",0xE946);
 }
 void Events(){
  Intro("Event Logs","Read recent Windows warnings and errors. Export a copy to keep for support.");
  var logrows=new List<string[]>();var query=Field("","Filter by source or event ID");var summary=T("Load the System and Application logs to begin.",13,Muted,true);var list=new StackPanel();
  Action draw=()=>{list.Children.Clear();foreach(var item in logrows.Where(x=>x[0].IndexOf(query.Text,StringComparison.OrdinalIgnoreCase)>=0)){
    var line=Btn(item[0],()=>Info(item[0]+"\n\n"+Cut(item[1],3000)));line.HorizontalAlignment=HorizontalAlignment.Stretch;line.HorizontalContentAlignment=HorizontalAlignment.Left;line.Content=T(item[0],12.5);line.Margin=M(0,0,4,5);Place(list,line);}};
  Bar(Btn("Load recent events",()=>Work("Reading Windows logs…",async()=>{
    var result=await Task.Run(()=>{var rows=new List<string[]>();var sums=new List<string>();foreach(var source in new[]{"System","Application"}){
     try{using(var log=new EventLog(source)){int count=log.Entries.Count;sums.Add(source+"   "+count.ToString("N0")+" records");int found=0;
       for(int i=count-1;i>=Math.Max(0,count-800)&&found<25;i--){var entry=log.Entries[i];if(entry.EntryType!=EventLogEntryType.Warning&&entry.EntryType!=EventLogEntryType.Error)continue;
        string message="Details unavailable";try{message=entry.Message;}catch{}
        rows.Add(new[]{entry.TimeGenerated.ToString("yyyy-MM-dd HH:mm")+"    "+source+"    "+entry.EntryType+"    #"+(entry.InstanceId&65535)+"    "+entry.Source,message});found++;}
      }}catch{sums.Add(source+" unavailable");}}
     return Tuple.Create(rows.OrderByDescending(x=>x[0]).ToList(),string.Join("     /     ",sums));});
    summary.Text=result.Item2;logrows=result.Item1;draw();Status(logrows.Count+" recent warnings and errors");
   }),true),Btn("Export events",()=>{if(logrows.Count>0)SaveText("Insanity events.txt",string.Join("\r\n\r\n",logrows.Select(x=>string.Join("\r\n",x))));else Status("Load events first.");}),Btn("Event Viewer",()=>Open(Tool("eventvwr.msc"))));
  Add(summary);Note("Filter by provider, ID or log. Select a row to view its message.");query.TextChanged+=(s,e)=>draw();Add(Hint(query,"Filter by source, log or event ID"));Add(list);
 }
 void Power(){
  Intro("Power & Sleep","Review available power states and change the hibernation mode.");
  var output=Result("Select Check modes to see the available sleep states on this PC.");
  Bar(Btn("Check modes",()=>Work("Checking sleep modes…",async()=>output.Text=await Run(Tool("powercfg.exe"),"/a")),true),Btn("Power options",()=>Open(Tool("powercfg.cpl"))),Btn("Power settings",()=>Open("ms-settings:powersleep")));
  Group("Hibernation");
  string[] names={"Full hibernation","Fast Startup only","Turn hibernation off"};
  string[] desc={"Enable a full hibernation file for saving your session.","Use a reduced hibernation file. Full hibernation becomes unavailable.","Remove the hibernation file and disable Fast Startup."};
  for(int i=0;i<3;i++){var n=i;Row(names[i],desc[i],Btn("Review",()=>{
    if(!Ask(names[n]+"?\n\n"+desc[n]+"\n\nThis may change disk usage. Windows may require a restart."))return;
    Work("Changing hibernation mode…",async()=>{var tool=Tool("powercfg.exe");await Run(tool,n==2?"/hibernate off":"/hibernate on",true);if(n!=2)await Run(tool,n==0?"/h /type full":"/h /type reduced",true);output.Text=await Run(tool,"/a");});}),0xE708);}
  Note("These actions request administrator approval. If a mode is unsupported, check the reported state again.");
 }
 static string ChooseFolder(string prompt){using(var d=new Forms.FolderBrowserDialog{Description=prompt,ShowNewFolderButton=false})return d.ShowDialog()==Forms.DialogResult.OK?d.SelectedPath:null;}
 static bool Reparse(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}
 static bool Plain(string path){var d=new DirectoryInfo(path);while(d!=null){if(Reparse(d.FullName))return false;d=d.Parent;}return true;}
 static IEnumerable<string> FilesUnder(string root,string pattern,bool fail=false,Func<string,bool> skipFolder=null){
  Stack<string> dirs=new Stack<string>();dirs.Push(root);while(dirs.Count>0){string d=dirs.Pop();string[] files;
   try{if(Reparse(d)){if(fail)throw new IOException("The folder contains a linked directory.");continue;}
    files=Directory.GetFiles(d,pattern);foreach(var child in Directory.GetDirectories(d))if(skipFolder==null||!skipFolder(child))dirs.Push(child);
   }catch{if(fail)throw;continue;}
   foreach(string f in files){bool skip=true;try{skip=Reparse(f);}catch{if(fail)throw;}if(!skip)yield return f;else if(fail)throw new IOException("Linked files are unsupported.");}
  }
 }
 static long TreeBytes(string path){return FilesUnder(path,"*",true).Sum(f=>new FileInfo(f).Length);}
 void Compress(){
  Intro("Compact OS","Check Windows compression and manage a selected data folder.");
  var output=Result("Windows compression status has not been checked.");
  Bar(Btn("Check Compact OS",()=>Work("Reading compression…",async()=>output.Text=await Run(Tool("compact.exe"),"/CompactOS:query")),true));
  Group("Folder compression");string path=null;
  var loc=Result("Choose a folder containing your own files on a local NTFS drive.");var report=T("",12.5,Muted,false,true);
  Action<bool> process=compress=>{
   if(path==null){Status("Choose a folder first.");return;}string target=path;
   string op=compress?"Compress":"Uncompress";if(!Ask(op+" the files and subfolders here?\n\n"+target+"\n\nThis can take time. Avoid open files and make sure you have a backup and enough free space."))return;
   Work(op+" folder…",async()=>{await Task.Run(()=>TreeBytes(target));report.Text="Working…";
    string cmd=(compress?"/C /EXE:LZX":"/U /EXE")+" /Q /S:"+Q(target)+" *";
    report.Text=Cut(await Run(Tool("compact.exe"),cmd,false,3600,target),1800);});
  };
  Bar(Btn("Choose folder",()=>{var chosen=ChooseFolder("Choose a data folder");if(chosen==null)return;
   if(!ValidDataFolder(chosen))throw new IOException("Choose a local NTFS data folder outside Windows, Program Files and application data. Root folders and linked paths are excluded.");
   path=chosen;loc.Text=chosen;}),Btn("Compress with LZX",()=>process(true),true),Btn("Uncompress",()=>process(false)));
  Note("Only the selected folder is processed. Windows system compression remains a status check.");Add(report);
 }
 static bool ValidDataFolder(string p){
  if(!Directory.Exists(p)||p.StartsWith(@"\\")||!Plain(p)||new DriveInfo(Path.GetPathRoot(p)).DriveFormat!="NTFS")return false;
  var dir=Path.GetFullPath(p).TrimEnd('\\')+@"\";if(dir==Path.GetPathRoot(p))return false;
  foreach(var reserved in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),Folder}){
   if(string.IsNullOrEmpty(reserved))continue;string guard=reserved.TrimEnd('\\')+@"\";
   if(guard.StartsWith(dir,StringComparison.OrdinalIgnoreCase)||dir.StartsWith(guard,StringComparison.OrdinalIgnoreCase))return false;
  }return true;
 }
class Junk{public string path;public long size,tick;}
 class Bucket{public string name,path,desc;public Button clean;public TextBlock label;public List<Junk> files=new List<Junk>();}
 static bool CacheFileAvailable(string path){
  try{using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))return true;}
  catch(IOException){return false;}
  catch(UnauthorizedAccessException){return false;}
 }
 static List<Junk> Scan(string path,bool temporary=false){
   var files=new List<Junk>();if(!Directory.Exists(path)||!Plain(path))return files;
   var limit=DateTime.UtcNow.AddDays(temporary?-1:-7);
   Func<string,bool> skipMounts=temporary?(Func<string,bool>)(dir=>Regex.IsMatch(Path.GetFileName(dir),@"^NLTmpMnt(?:_wt)?$",RegexOptions.IgnoreCase)):null;
   foreach(string f in FilesUnder(path,"*",skipFolder:skipMounts)){
    try{var fi=new FileInfo(f);if(fi.LastWriteTimeUtc>=limit||fi.CreationTimeUtc>=limit||(fi.Attributes&(FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0)continue;
     if(!CacheFileAvailable(f))continue;
     files.Add(new Junk{path=f,size=fi.Length,tick=fi.LastWriteTimeUtc.Ticks});}catch{}
   }return files;
 }
 static string Local{get{return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);}}
 void Clean(){
  Intro("Cache Cleanup","Scan older local files and review the results before moving anything.");
  var bins=new[]{
   new Bucket{name="Temporary files",path=Path.Combine(Local,"Temp"),desc="Eligible files older than 24 hours. Folders stay in place."},
   new Bucket{name="DirectX shader cache",path=Path.Combine(Local,"D3DSCache"),desc="Games may rebuild their shaders"},
   new Bucket{name="NVIDIA shader cache",path=Path.Combine(Local,@"NVIDIA\DXCache"),desc="DirectX graphics cache"},
   new Bucket{name="AMD shader cache",path=Path.Combine(Local,@"AMD\DxCache"),desc="DirectX graphics cache"},
   new Bucket{name="Crash dumps",path=Path.Combine(Local,"CrashDumps"),desc="Keep these if you are troubleshooting"}};
  var scanPanel=Stack();
  var summary=Place(scanPanel,Cols(0,-1,0));
  var scanIcon=Place(summary,Box(IconText(0xE721,18,accent),"#25263C",9,9,null));
  scanIcon.Margin=M(0,0,12,0);
  var caption=Place(summary,Stack(),1);
  var scanTitle=Place(caption,T("Cache scan",16,TextColor,true));
  var totals=Place(caption,T("Scans Temp files older than 24 hours and other cache files older than 7 days.",12.5,Muted,false,true));
  totals.Margin=M(0,3,0,0);
  var count=Place(summary,T("",12,accent,true),2);
  count.Margin=M(8,0,0,0);
  var meter=Place(scanPanel,new ProgressBar{
   Height=6,Minimum=0,Maximum=bins.Length,Value=0,
   Foreground=Blend(accent,secondary),Background=B("#2A2F44"),Visibility=Visibility.Collapsed
  });
  meter.Margin=M(0,12,0,0);
  System.Windows.Automation.AutomationProperties.SetName(meter,"Cache scan progress");
  Add(Box(scanPanel),12);
  Action sum=()=>totals.Text=Bytes(bins.Sum(b=>b.files.Sum(f=>f.size)))+" found      /      "+bins.Sum(b=>b.files.Count)+" eligible files";
  foreach(var b in bins){
    var controls=Stack(true);
    b.label=Place(controls,T("—",12,Muted));b.label.Margin=M(0,0,15);
    b.clean=Place(controls,Btn("Clean",()=>RecycleCache(b),true));b.clean.IsEnabled=false;
    System.Windows.Automation.AutomationProperties.SetName(b.clean,"Clean "+b.name);
    Row(b.name,b.desc,controls,0xE74D).ToolTip=b.path;
  }
  Button scan=null;
  scan=Btn("Scan sizes",()=>Work("Scanning local caches…",async()=>{
    scan.IsEnabled=false;
    meter.Value=0;
    meter.Visibility=Visibility.Visible;
    meter.IsIndeterminate=SystemParameters.ClientAreaAnimation;
    scanTitle.Text="Scanning local caches";
    scanTitle.Foreground=B(TextColor);
    var started=Stopwatch.StartNew();
    foreach(var b in bins){b.clean.IsEnabled=false;b.files.Clear();b.label.Text="—";}
    try{
     for(int i=0;i<bins.Length;i++){
      var b=bins[i];
      count.Text=i+" / "+bins.Length+" checked";
      totals.Text="Checking "+b.name.ToLowerInvariant()+"…";
      b.label.Text="Scanning…";
      bool temporary=i==0;
      b.files=await Task.Run(()=>Scan(b.path,temporary));
      b.label.Text=Bytes(b.files.Sum(f=>f.size));
      meter.Value=i+1;
     }
     int remaining=1250-(int)started.ElapsedMilliseconds;
     if(remaining>0)await Task.Delay(remaining);
     count.Text=bins.Length+" / "+bins.Length+" checked";
     scanTitle.Text="Scan complete";
     scanTitle.Foreground=B(Green);
     foreach(var b in bins)b.clean.IsEnabled=b.files.Count>0;
     sum();
    }catch{
     scanTitle.Text="Scan interrupted";
     totals.Text="Run the scan again before cleaning.";
     throw;
    }finally{meter.IsIndeterminate=false;scan.IsEnabled=true;}
  }),true,0xE721);
  Bar(scan,Btn("Preview files",()=>{
   if(busyMessage!=null)return;
   var items=bins.Where(b=>b.clean.IsEnabled).SelectMany(b=>b.files).ToArray();
   if(items.Length==0){Status("Scan for eligible files first.");return;}
   Inspect("Eligible files",items.Select(f=>Bytes(f.size)+"     "+f.path));
  }));
  Note("Clean sends eligible files to the Recycle Bin. Files in use, recent files, protected or linked files, and NTLite mount folders are skipped.");
  Link("Windows Disk Cleanup","Review other categories using Windows.",Tool("cleanmgr.exe"),0xEDA2);
 }
 void RecycleCache(Bucket bucket){
    if(busyMessage!=null||bucket.files.Count==0)return;
    var todo=bucket.files;
    if(!Ask("Clean "+bucket.name.ToLowerInvariant()+"?\n\nSend "+todo.Count+" files ("+Bytes(todo.Sum(f=>f.size))+") to the Recycle Bin.\n\n"+bucket.path+"\n\nCancel if Windows offers permanent deletion."))return;
    Work("Recycling selected files…",async()=>{int moved=0,checkedFiles=0;try{
     foreach(var f in todo){
      if(++checkedFiles%8==0)await Task.Delay(5);
      try{
       var fi=new FileInfo(f.path);
       if(!fi.Exists||fi.Length!=f.size||fi.LastWriteTimeUtc.Ticks!=f.tick||!Plain(fi.DirectoryName)||Reparse(f.path)||!CacheFileAvailable(f.path))continue;
       Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f.path,Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
       moved++;
      }catch(IOException ex){Log("Cache file skipped: "+ex.Message);}
       catch(UnauthorizedAccessException ex){Log("Cache file skipped: "+ex.Message);}
     }
    }finally{if(page=="Cache Cleanup")Go(page);Status("Recycled "+moved+" of "+todo.Count+" selected files.");}});
 }
 void Inspect(string name,IEnumerable<string> text){
  var win=new Window{Owner=this,Title=name,Width=Math.Min(Width-30,820),Height=Math.Min(Height-40,540),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=B(Base)};
  var doc=Field(string.Join(Environment.NewLine,text),name);doc.IsReadOnly=true;doc.TextWrapping=TextWrapping.Wrap;doc.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;doc.VerticalContentAlignment=VerticalAlignment.Top;doc.Padding=new Thickness(15);
  win.WindowStyle=WindowStyle.None;
  System.Windows.Shell.WindowChrome.SetWindowChrome(win,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0)});
  var detail=Rows(45,-1);var bar=Place(detail,Cols(-1,0));bar.Background=B(Side);bar.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
  Place(bar,T(name,14,TextColor,true)).Margin=M(16);Place(bar,Glyph(0xE8BB,"Close",win.Close),1);
  Place(detail,doc,0,1);win.Content=Box(detail,Base,1,0);win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};win.ShowDialog();
 }

}
