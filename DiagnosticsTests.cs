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

 static bool runNetworkTests{get{return test&&Environment.GetCommandLineArgs().Contains("--network-test");}}
 static IEnumerable<DependencyObject> ChildrenOf(DependencyObject obj){
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++){
   var child=VisualTreeHelper.GetChild(obj,i);yield return child;
   foreach(var c in ChildrenOf(child))yield return c;
  }
 }
 void TestButton(string label){
  Expect(test&&new[]{"Look up","Ping","Run test","Start test","Stop","Check Compact OS","Check modes","Go to 013","Go to 118","Scan sizes"}.Contains(label),"Unexpected test request");
  UpdateLayout();var btn=ChildrenOf(body).OfType<Button>().SingleOrDefault(x=>AutomationProperties.GetName(x)==label||string.Equals(x.Content as string,label));
  Expect(btn!=null,"Missing button "+label);
  Expect(btn.IsEnabled,label+" disabled");btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,btn));
 }
 async Task TestCacheScan(List<string> list){
  Go("Cache Cleanup");
  TestButton("Scan sizes");
  var progress=ChildrenOf(body).OfType<ProgressBar>().Single();
  Expect(progress.Visibility==Visibility.Visible&&busyMessage!=null,"Visible cache scan progress");
  Expect(progress.IsIndeterminate==SystemParameters.ClientAreaAnimation,"Cache scan sweep follows Windows animation settings");
  Capture("Cache Cleanup Scanning");
  await WaitTest();
  await Task.Delay(200);
  Expect(!progress.IsIndeterminate&&progress.Value==progress.Maximum&&ChildrenOf(body).OfType<TextBlock>().Any(t=>t.Text=="Scan complete"),"Completed cache scan");
  Capture("Cache Cleanup Complete");
  list.Add("PASS · cache scan progress and completion");
 }
 async Task WaitTest(){
  var wait=Stopwatch.StartNew();
  while(netCancel!=null||busyMessage!=null){if(wait.Elapsed.TotalSeconds>42)throw new TimeoutException("Pending toolbox action");await Task.Delay(60);}
  await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
 }
 async Task TestDiagnostics(List<string> list){
  await TestSpeedMotion(list);
  Expect(Domain("https://WWW.MICROSOFT.com/support?q=ignored")=="www.microsoft.com","Domain normalization");
  foreach(var rejected in new[]{"-bad.com","a..com","127.0.0.1","x.invalid;dir","-x.example","localhost","https://u:p@dns.example/"}){bool invalid=false;try{Domain(rejected);}catch{invalid=true;}Expect(invalid,"Invalid domain "+rejected);}
  for(int i=0;i<4;i++){Expect(ProviderName(dns4[i])==providers[i]&&ProviderName(dns6[i])==providers[i],"Provider names");foreach(var ip in dns4[i].Concat(dns6[i]))IPAddress.Parse(ip);}
  netTab=1;Go("Internet & DNS");Capture("DNS lookup");netTab=2;Go("Internet & DNS");Capture("Adapter DNS");netTab=0;
  Go("Windows & Gaming");modePick=12;FocusRules();
  foreach(var x in tweaks.Where(y=>y.rule.native)){
   var live=await x.reading;
   list.Add(x.label+"   "+live.Label);
   Expect(!x.pending&&x.locked,"Native settings cannot be applied in bulk");
  }
  await Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);Capture("Windows switches");
  Expect(ChildrenOf(cards).OfType<CheckBox>().Count()==4,"Visible native switches");
  JumpRule("068");TestButton("Go to 013");Expect(filterText=="013","DVR routing");
  JumpRule("119");TestButton("Go to 118");Expect(filterText=="118","Widgets routing");
  if(!runNetworkTests)return;
  list.Add("TLS defaults   "+ServicePointManager.SecurityProtocol);
  netTab=1;Go("Internet & DNS");
  TestButton("Look up");await WaitTest();list.Add("Lookup   "+status.Text);
  Expect(status.Text.StartsWith("Resolved "),"DNS lookup: "+status.Text);Capture("Website result");
  TestButton("Ping");await WaitTest();list.Add("Ping   "+status.Text);
  TestButton("Run test");await WaitTest();
  var results=ChildrenOf(body).OfType<TextBlock>().Select(x=>x.Text).Where(t=>t.EndsWith(" ms")||t.EndsWith(" ms *")||t.Contains("of 4 replied"));
  list.Add("DNS comparison   "+string.Join("  ",results));Capture("Provider results");netTab=0;
  Go("Compact OS");TestButton("Check Compact OS");await WaitTest();
  Go("Power & Sleep");TestButton("Check modes");await WaitTest();
  string compact=await Run(Tool("compact.exe"),"/CompactOS:query");list.Add("Compact OS   "+Cut(compact.Replace("\r","").Replace("\n"," "),122));
  var sleep=await Run(Tool("powercfg.exe"),"/a");Expect(sleep.Length>20,"powercfg /a");
  list.Add("Sleep states, devices "+Devices().Length+", desktop apps "+Installed().Length);
  foreach(var source in new[]{"Application","System"})using(var log=new EventLog(source))list.Add(source+" log readable  "+log.Entries.Count+" entries");
  var registered=await Run(ps,PSArgs("$ErrorActionPreference='Stop'; (Get-AppxPackage | Measure-Object).Count"));list.Add("Appx readable  "+registered);
  File.WriteAllLines(Path.Combine(preview,"diagnostics.txt"),list);
  downSeconds=upSeconds=3;Go("Internet & DNS");
  TestButton("Start test");await WaitTest();var report=lastSpeed;
  Expect(report.phase=="Complete"&&report.latency>0&&report.down>0&&report.up>0&&report.transferred<=24000000&&speeds.Count==1,"Speed test: "+speedNote);
  Expect(report.downloads.Count>0&&report.uploads.Count>0,"Recorded throughput for both phases");
  list.Add("Live speed test completed  "+report.location+"    "+Metric(report.latency)+" ms  /  "+Metric(report.jitter)+" ms  /  "+Metric(report.down)+" down  /  "+Metric(report.up)+" up  /  "+report.transferred+" bytes");
  await Task.Delay(200);
  var completedGauge=ChildrenOf(body).OfType<MeterArc>().Single();
  Expect((double)completedGauge.GetValue(MeterArc.RateProperty)==report.down,"Final gauge matches the measured download result");
  Capture("Speed results");
  TestButton("Start test");await Task.Delay(90);TestButton("Stop");await WaitTest();
  Expect(lastSpeed.phase=="Stopped"&&speeds.Count==1,"Stop button");
  list.Add("Speed cancellation passed");
  File.WriteAllLines(Path.Combine(preview,"diagnostics.txt"),list);
 }

 async Task TestSpeedMotion(List<string> list){
  Go("Internet & DNS");
  var dial=ChildrenOf(body).OfType<MeterArc>().Single();
  var plot=ChildrenOf(body).OfType<RatePlot>().Single();
  var sample=new SpeedReport{phase="Download",down=30};
  sample.downloads.Add(new SpeedTick{seconds=.2,value=30});
  dial.Update(sample);plot.Update(sample);
  var x=RatePlot.TimeX(.2,0,12,500);
  sample.down=122;
  sample.downloads.Add(new SpeedTick{seconds=.4,value=122});
  dial.Update(sample);plot.Update(sample);
  if(SystemParameters.ClientAreaAnimation){
   await Task.Delay(65);
   var displayed=(double)dial.GetValue(MeterArc.RateProperty);
   Expect(displayed>30&&displayed<122,"Gauge eases instead of jumping ("+displayed+")");
  }
  await Task.Delay(220);
  Expect((double)dial.GetValue(MeterArc.RateProperty)==122&&x==RatePlot.TimeX(sample.downloads[0].seconds,0,12,500),"Gauge ends at measured rate; plotted time is stable");
  Go("Internet & DNS");
  list.Add("PASS · speed gauge easing and fixed sample positions");
 }

}
