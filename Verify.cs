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
   if(Environment.GetCommandLineArgs().Contains("--live-release-check")){
    var remoteRelease=await FetchNewRelease(Version,lifetime.Token);
    list.Add("GitHub release check from "+Version+" -> "+(remoteRelease??"no newer release"));
   }
   await TestPortablePackage();
   list.Add("PASS · portable ZIP extraction / shortcut / zone marking / checksum mismatch / ZIP traversal");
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
    category=cat;Go("App Library");Expect(body.Children.Count>4,"Missing apps "+cat);
    if(cat=="Windows Apps")Capture("Catalog");
   }
   Expect(Apps.All(a=>ValidId(a.Split('|')[2]))&&!ValidId("x --force"),"ID validator");
   Expect(Prefs().Select(p=>p.key).Distinct().Count()==22,"Preference keys");
   bool invalid=false;try{Domain("-help");}catch{invalid=true;}Expect(invalid,"Domain validation");
   Expect(!ValidDataFolder(Environment.SystemDirectory),"Protected paths");
   var fake=Path.Combine(preview,"fixtures");Directory.CreateDirectory(fake);
   var path=Path.Combine(fake,"example.inf");File.WriteAllText(path,"Test=Install,PCI\\DEMO");Expect(FindInf(fake,new[]{new Device{Name="Demo",Ids=new[]{"PCI\\DEMO"}}}).Length==1,"INF matching");
   Expect(Scan(fake).Count==0,"Recently created files must be skipped");
   Expect(ValidTarget("Driver-1.2.zip")&&!ValidTarget("../x.exe")&&!ValidTarget("con.exe")&&!ValidTarget("bad.cmd")&&!WebSource(new Uri("http://example.com/download.msi")),"File policy");
   string target=Path.Combine(fake,Guid.NewGuid().ToString("N")+".zip");byte[] fixture=Encoding.ASCII.GetBytes("Insanity offline test");
   try{
    using(var data=new MemoryStream(fixture))await SaveTransfer(data,fixture.Length,target,CancellationToken.None,x=>{});
    Expect(File.ReadAllBytes(target).SequenceEqual(fixture),"Transfer integrity");
    bool blocked=false;try{using(var data=new MemoryStream(fixture))await SaveTransfer(data,fixture.Length+1,target+".bad",CancellationToken.None,x=>{});}catch(IOException){blocked=true;}
    Expect(blocked&&!File.Exists(target+".bad"),"Incomplete transfer");
    list.Add("PASS · offline transfer integrity / truncated stream / HTTPS and filename checks");
   }finally{if(File.Exists(target))File.Delete(target);}
   Go("Dashboard");search.Text="WinRAR";Expect(firstMatch=="App Library","App lookup");Follow(firstMatch);Expect(category=="Archives","Archive category");
   search.Text="Snipping Tool";Follow(firstMatch);Expect(category=="Windows Apps","Store category");
   foreach(string term in new[]{"DNS lookup","Download speed","Full speed test","Adapter DNS"}){
    search.Text=term;Expect(firstMatch=="Internet & DNS","Network search "+term);Follow(firstMatch);
    Expect(netTab==(term=="DNS lookup"?1:term=="Adapter DNS"?2:0),"Network tab "+term);
   }
   search.Text="2099";Expect(firstMatch=="Accounts & Updates","Account lookup");search.Clear();results.Visibility=Visibility.Collapsed;
   search.Text="transparency";Expect(firstMatch=="Windows & Gaming","Preference lookup");Follow(firstMatch);Expect(cards.Children.Count==1&&tweaks[33].rule.Match(filterText),"Filtered preferences");
   Expect(StoreNames.Length==StoreItems.Length&&Apps.Select(s=>s.Split('|')[2]).Distinct().Count()==22,"App catalog");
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

}
