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

 static void Expect(bool value,string message){if(!value)throw new Exception(message);}
 void Capture(string name){CaptureView(name,canvas);}
 void CaptureView(string name,FrameworkElement canvas){
  canvas.UpdateLayout();int w=(int)Math.Ceiling(canvas.ActualWidth),h=(int)Math.Ceiling(canvas.ActualHeight);
  var shot=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);shot.Render(canvas);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(shot));using(var stream=File.Create(Path.Combine(preview,name+".png")))encoder.Save(stream);
 }
 async Task RunTests(){
  try{
   Sample();Go("Dashboard");await Task.WhenAll(RefreshPC(),DetectWinGet());Sample();var list=new List<string>();
   list.Add(ManagerState+"  "+Winget);
   foreach(string name in pages){
    Go(name);await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);UpdateLayout();
    Expect(body.Children.Count>0,"Empty "+name);
    list.Add(name+"  "+body.Children.Count+" elements    "+scroll.ScrollableHeight+" extra height");
    Capture(name);
    if(name=="Windows & Gaming")VerifyTweaks(list);
   }
   await TestDiagnostics(list);
   await VerifyDashboardBanner(list);
   var help=ReadHelpSections(FileAt("Readme.txt"));
   Expect(help.Length==6&&help.All(section=>section.Lines.Count>0)&&help.Any(section=>section.Title=="Toolbox updates"),"Current Local Help sections");
   await TestCacheScan(list);
   Expect(NewReleaseTag("{\"tag_name\":\"v.1.1\",\"draft\":false,\"prerelease\":false}","v1.0")=="v.1.1","New release version");
   Expect(NewReleaseTag("{\"tag_name\":\"v1.0.0\",\"draft\":false,\"prerelease\":false}","v1.0")==null,"Equivalent release version");
   Expect(NewReleaseTag("{\"tag_name\":\"v1.1\",\"draft\":false,\"prerelease\":true}","v1.0")==null,"Skip prereleases");
   releaseStatus=UpToDateMessage;
   CaptureUpdatePreview("Toolbox up to date",ShowReleaseStatus());
   availableRelease="v1.1";
   availableChangelog="- Example update from GitHub Releases.\n- The Install button shows when a verified ZIP is available.";
   availableAssetId=1;
   CaptureUpdatePreview("Toolbox update available",ShowUpdate());
   availableRelease=null;availableChangelog=null;availableAssetId=0;
   ProgressBar splashProgress;
   TextBlock splashStatus;
   var splash=CreateStartupWindow(out splashProgress,out splashStatus);
   ShowStartupUpdateResult(splashStatus,new ToolboxRelease{Tag="v1.1"});
   Expect(splashStatus.Text=="Update v.1.1 available","Startup release label");
   splashProgress.Value=75;
   CaptureUpdatePreview("Startup update available",splash);
   if(Environment.GetCommandLineArgs().Contains("--live-release-check")){
    var remoteRelease=await FetchNewRelease(Version,lifetime.Token);
    list.Add("GitHub release check from "+Version+" -> "+(remoteRelease??"no newer release"));
   }
   await TestPortablePackage();
   list.Add("PASS · portable ZIP extraction / shortcut / zone marking / checksum mismatch / ZIP traversal");
   var removalPackage=driverPackages.Single();
   var removalRoot=Path.Combine(preview,"portable-removal-"+Guid.NewGuid().ToString("N"));
   var removalFolder=Path.Combine(removalRoot,removalPackage.Shortcut+" "+removalPackage.Sha256.Substring(0,12)+" 01234567");
   var removalLauncher=Path.Combine(removalFolder,removalPackage.Launcher);
   Directory.CreateDirectory(Path.GetDirectoryName(removalLauncher));
   File.WriteAllText(removalLauncher,"portable removal test");
   var readOnlyFile=Path.Combine(Path.GetDirectoryName(removalLauncher),".nofileverify");
   File.WriteAllText(readOnlyFile,"");
   File.SetAttributes(readOnlyFile,FileAttributes.ReadOnly|FileAttributes.Hidden|FileAttributes.System);
   var readOnlyFolder=Directory.CreateDirectory(Path.Combine(removalFolder,"Data","Update","dbxmas.exe"));
   File.SetAttributes(readOnlyFolder.FullName,readOnlyFolder.Attributes|FileAttributes.ReadOnly|FileAttributes.Hidden|FileAttributes.System);
   var ownedLink=CreatePortableShortcut(removalRoot,removalLauncher,removalPackage.Shortcut);
   var otherLink=CreatePortableShortcut(removalRoot,Tool("cmd.exe"),removalPackage.Shortcut);
   await Task.Run(()=>RemovePortableCopies(removalRoot,removalRoot,removalPackage));
   Expect(!Directory.Exists(removalFolder)&&!File.Exists(ownedLink)&&File.Exists(otherLink),"Portable removal must preserve unrelated shortcuts");
   File.Delete(otherLink);
   Directory.Delete(removalRoot);
   list.Add("PASS · portable removal scoped to Toolbox-managed paths");
   if(TestingDriverDownload){
    Go("Drivers");
    foreach(var package in driverPackages){
     Expect((string)package.Install.Content=="Install","Portable publisher Install button");
     package.Install.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,package.Install));
     Expect(activePortablePackage==package,"Install button did not start "+package.Title);
     var timer=Stopwatch.StartNew();
     while(portableJob!=null){
      if(timer.Elapsed.TotalSeconds>150) throw new TimeoutException("Waiting for "+package.Title);
      await Task.Delay(100);
     }
     Expect(package.Status.StartsWith("Ready."),package.Status);
     Expect(Directory.GetFiles(Path.Combine(preview,"Portable Apps"),Path.GetFileName(package.Launcher),SearchOption.AllDirectories).Length>0
      && Directory.GetFiles(preview,package.Shortcut+"*.lnk").Length>0,"Missing launcher or shortcut for "+package.Title);
     list.Add("PASS · Driver publishers Install downloaded the portable archive, verified and extracted "+package.Title+" and created a shortcut");
    }
    Capture("Driver package installation");
   }
   foreach(var cat in Apps.Select(a=>a.Split('|')[0]).Distinct().Concat(new[]{"Windows Apps"})){
    category=cat;Go("App Library");int expected=cat=="Windows Apps"?2:Apps.Count(a=>a.Split('|')[0]==cat);Expect(body.Children.OfType<Border>().Count()==expected,"Missing apps "+cat);
    if(cat=="Windows Apps")Capture("Catalog");
   }
   Expect(Apps.All(a=>ValidId(a.Split('|')[2]))&&!ValidId("x --force"),"ID validator");
   var removalReported=new TaskCompletionSource<bool>();
   int removalChecks=0;
   Func<Task<bool>> checkRemoval=()=>++removalChecks==1?Task.FromResult(true):removalReported.Task;
   var removal=WaitForRemoval(checkRemoval,CancellationToken.None,TimeSpan.Zero);
   Expect(!removal.IsCompleted,"Uninstall must wait while the app is still installed");
   removalReported.SetResult(false);
   Expect(await removal,"Uninstall verified after the app disappeared");
   using(var stopped=new CancellationTokenSource()){
    stopped.Cancel();
    Expect(!await WaitForRemoval(()=>Task.FromResult(true),stopped.Token,TimeSpan.FromSeconds(1)),"Still installed after stop waiting");
   }
   var appJob=new Job{id="Mozilla.Firefox",name="Firefox",op="install",source="winget",phase="Working",transfer="Downloading 65%"};
   queue.Add(appJob);Go("Downloads");UpdateLayout();
   Expect(appJob.DownloadBar.IsVisible&&appJob.DownloadBar.Value==65&&!appJob.InstallTrack.IsVisible,"Measured download bar");
   appJob.transfer="Installing…";UpdateQueue();UpdateLayout();
   Expect(!appJob.DownloadBar.IsVisible&&appJob.InstallTrack.IsVisible,"Installer activity bar");
   appJob.phase="Completed";UpdateQueue();
   Expect(appJob.DownloadBar.IsVisible&&appJob.DownloadBar.Value==100&&!appJob.InstallTrack.IsVisible,"Completed download bar");
   Expect(appJob.QueueIcon.Text=="\uE73E","Completed queue check mark");
   Capture("Completed Download");
   queue.Remove(appJob);Go("Downloads");
   Expect(Prefs().Select(p=>p.key).Distinct().Count()==22,"Preference keys");
   bool invalid=false;try{Domain("-help");}catch{invalid=true;}Expect(invalid,"Domain validation");
   Expect(!ValidDataFolder(Environment.SystemDirectory),"Protected paths");
   var fake=Path.Combine(preview,"fixtures");Directory.CreateDirectory(fake);
   var path=Path.Combine(fake,"example.inf");File.WriteAllText(path,"Test=Install,PCI\\DEMO");Expect(FindInf(fake,new[]{new Device{Name="Demo",Ids=new[]{"PCI\\DEMO"}}}).Length==1,"INF matching");
   Expect(Scan(fake).Count==0,"Recently created files must be skipped");
   var tempFixture=Path.Combine(fake,Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(Path.Combine(tempFixture,"NLTmpMnt_wt"));
   var oldTemp=DateTime.UtcNow.AddDays(-2);
   foreach(var item in new[]{"eligible.tmp","locked.tmp",@"NLTmpMnt_wt\mount.tmp"}){
    var candidate=Path.Combine(tempFixture,item);
    File.WriteAllText(candidate,"cache fixture");
    File.SetCreationTimeUtc(candidate,oldTemp);
    File.SetLastWriteTimeUtc(candidate,oldTemp);
   }
   File.WriteAllText(Path.Combine(tempFixture,"recent.tmp"),"recent");
   using(var locked=File.OpenRead(Path.Combine(tempFixture,"locked.tmp"))){
    Expect(Scan(tempFixture,true).Select(j=>Path.GetFileName(j.path)).SequenceEqual(new[]{"eligible.tmp"}),"Temp scan age, lock and NTLite exclusions");
    Expect(Scan(tempFixture).Count==0,"Other caches retain seven-day cutoff");
   }
   Expect(!WebSource(new Uri("http://example.com/download.msi")),"File policy");
   string target=Path.Combine(fake,Guid.NewGuid().ToString("N")+".zip");byte[] fixture=Encoding.ASCII.GetBytes("Insanity offline test");
   try{
    using(var data=new MemoryStream(fixture))await SaveTransfer(data,fixture.Length,target,CancellationToken.None,x=>{});
    Expect(File.ReadAllBytes(target).SequenceEqual(fixture),"Transfer integrity");
    bool blocked=false;try{using(var data=new MemoryStream(fixture))await SaveTransfer(data,fixture.Length+1,target+".bad",CancellationToken.None,x=>{});}catch(IOException){blocked=true;}
    Expect(blocked&&!File.Exists(target+".bad"),"Incomplete transfer");
    list.Add("PASS · offline transfer integrity / truncated stream / HTTPS and filename checks");
   }finally{if(File.Exists(target))File.Delete(target);}
   Go("Dashboard");search.Text="WinRAR";Expect(firstMatch=="App Library","App lookup");Follow(firstMatch);Expect(category=="Archives","Archive category");
   search.Text="Xbox PC App";Follow(firstMatch);Expect(category=="Windows Apps","Store category");
   search.Text="Graphics Drivers";Expect(firstMatch=="Drivers","Graphics driver search");Follow(firstMatch);
   Expect(graphicsDriversTab,"Graphics driver tab");
   graphicsAdapters=await Task.Run(()=>ReadGraphicsAdapters());
   Go("Drivers");Capture("Graphics Drivers");
   graphicsDriversTab=false;
   foreach(string term in new[]{"DNS lookup","Download speed","Full speed test","Adapter DNS"}){
    search.Text=term;Expect(firstMatch=="Internet & DNS","Network search "+term);Follow(firstMatch);
    Expect(netTab==(term=="DNS lookup"?1:term=="Adapter DNS"?2:0),"Network tab "+term);
   }
   search.Text="2099";Expect(firstMatch=="Accounts & Updates","Account lookup");search.Clear();results.Visibility=Visibility.Collapsed;
   search.Text="transparency";Expect(firstMatch=="Windows & Gaming","Preference lookup");Follow(firstMatch);Expect(cards.Children.Count==1&&tweaks[33].rule.Match(filterText),"Filtered preferences");
   Expect(pages.Length==icons.Length&&icons.Length==keywords.Length&&driverPackages.Length==1&&Apps.Select(s=>s.Split('|')[2]).Distinct().Count()==24,"App catalog");
   Go("Dashboard");ToggleWidget();for(int i=0;i<20&&countersBusy;i++)await Task.Delay(150);Sample();UpdateMeters();widget.UpdateLayout();
   CaptureView("Monitor",(FrameworkElement)widget.Content);
   mini=true;BuildMonitor();widget.UpdateLayout();Expect(readings[4]==null&&readings[0]!=null,"Compact monitor");
   ToggleWidget();Expect(widget==null,"Close monitor");mini=false;
   theme=1;Build();Go("Settings");Capture("Theme");
   theme=0;Build();Width=950;Height=640;await Task.Delay(160);Go("Dashboard");Capture("Small");Go("Windows & Gaming");Capture("SmallTweaks");
   list.Add("PASS · native app / navigation / data / inputs / filters / INF / cache");
   File.WriteAllLines(Path.Combine(preview,"result.txt"),list);Application.Current.Shutdown(0);
  }catch(Exception ex){Fail(ex);Application.Current.Shutdown(1);}
 }
 void CaptureUpdatePreview(string name,Window window){
  var view=(FrameworkElement)window.Content;
  var size=new Size(window.Width,window.Height);
  view.Measure(size);
  view.Arrange(new Rect(size));
  CaptureView(name,view);
  window.Close();
 }

}
