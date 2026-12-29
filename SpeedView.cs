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

 static string Metric(double v){return v<0?"—":v.ToString(v>1000?"N0":"0.0");}
 class MeterArc:FrameworkElement{
  public string violet,cyan;public double rate=-1;public bool up;
  static Point OnCircle(double x,double y,double r,double t){return new Point(x-Math.Cos(t*Math.PI)*r,y-Math.Sin(t*Math.PI)*r);}
  static Geometry Arc(double x,double y,double r,double fraction){
   var line=new StreamGeometry();using(var c=line.Open()){
    c.BeginFigure(OnCircle(x,y,r,0),false,false);
    c.ArcTo(OnCircle(x,y,r,fraction),new Size(r,r),0,false,SweepDirection.Clockwise,true,true);
   }return line;
  }
  static void Print(DrawingContext dc,string text,double x,double y,double size,string color,bool bold=false){
   var f=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.SemiBold:FontWeights.Normal,FontStretches.Normal),size,B(color),1.0);
   dc.DrawText(f,new Point(x-f.Width*.5,y-f.Height*.5));
  }
  protected override void OnRender(DrawingContext dc){
   double x=ActualWidth/2,r=Math.Min(ActualHeight-35,x-12),y=r+16;if(r<=10)return;
   double top=100;while(rate>top)top*=2;
   var pen=new Pen(B("#30384C"),12){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
   dc.DrawGeometry(null,pen,Arc(x,y,r,1));
   for(int i=0;i<21;i++){
    double f=i/20.0;dc.DrawLine(new Pen(B("#7783A0"),i%5==0?1.4:.7),OnCircle(x,y,r-11,f),OnCircle(x,y,r-(i%5==0?17:14),f));
    if(i%5==0){var pt=OnCircle(x,y,r-29,f);Print(dc,(f*top).ToString("0"),pt.X,pt.Y,10.5,Muted);}
   }
   if(rate>0){
    var path=Arc(x,y,r,Math.Max(.001,rate/top));
    var glow=B(up?cyan:violet);dc.PushOpacity(.13);dc.DrawGeometry(null,new Pen(glow,21){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},path);dc.Pop();
    dc.DrawGeometry(null,new Pen(Blend(up?cyan:violet,up?"#68F0E7":"#BFADFF"),12){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},path);
   }
   Print(dc,Metric(rate),x,y-26,rate>=1000?28:35,TextColor,true);
   Print(dc,"Mbps",x,y+3,12,up?cyan:violet,true);
  }
 }
 class RatePlot:FrameworkElement{
  public string a,b;public SpeedReport report;
  protected override void OnRender(DrawingContext dc){
   double w=ActualWidth,h=ActualHeight;if(w<50)return;
   double max=report.downloads.Concat(report.uploads).DefaultIfEmpty(0).Max();
   var total=report.downloads.Count+report.uploads.Count;
   for(int i=0;i<4;i++)dc.DrawLine(new Pen(B("#22293E"),1),new Point(1,5+i*(h-9)/3),new Point(w-2,5+i*(h-9)/3));
   if(total==0||max<=0)return;
   int idx=0;
   foreach(var samples in new[]{report.downloads,report.uploads}){
    string hue=idx==0?a:b;var pen=new Pen(B(hue),2){LineJoin=PenLineJoin.Round};
    Point? prior=null;
    foreach(double v in samples){
     var pt=new Point(4+idx++*(w-10)/Math.Max(1,total-1),h-5-v/max*(h-13));
     if(prior.HasValue)dc.DrawLine(pen,prior.Value,pt);prior=pt;
    }
    if(prior.HasValue)dc.DrawEllipse(B(hue),null,prior.Value,3,3);
   }
  }
 }
 SpeedReport lastSpeed=new SpeedReport();List<SpeedReport> speeds=new List<SpeedReport>();int downSeconds=6,upSeconds=6;
 string speedNote="";
 void SpeedView(){
  var p=Stack();var wrapper=Add(Box(p,PanelBg,17),9);wrapper.Margin=M(0,0,4,9);
  var bar=Place(p,Cols(-1,0));var host=Place(bar,T("",13,Muted,true));var phase=Place(bar,T("",12,Green,true),1);
  var mid=Place(p,Cols(287,-1));mid.Margin=M(0,9,0,8);
  var dial=Place(mid,new MeterArc{Height=160,violet=accent,cyan=secondary});dial.Margin=M(0,0,15);
  var grid=Place(mid,new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Rows=2},1);
  var metrics=new List<TextBlock>();int i=0;
  foreach(var name in new[]{"IDLE LATENCY","JITTER","↓  DOWNLOAD","↑  UPLOAD"}){
   var cell=Stack();var tile=Place(grid,Box(cell,"#0C101C",11,9,null));tile.Margin=M(4,4,2,4);
   Place(cell,T(name,10.8,i<2?Muted:i==2?accent:secondary,true));var pair=Place(cell,Stack(true));pair.Margin=M(0,3);
   metrics.Add(Place(pair,T("—",21,TextColor,true)));Place(pair,T(i++<2?"ms":"Mbps",11,Muted)).Margin=M(6,4);
  }
  metrics[0].ToolTip="Median HTTPS response time after connecting, measured in milliseconds.";
  metrics[1].ToolTip="Mean absolute difference between consecutive latency samples.";
  var plot=Place(p,new RatePlot{Height=65,a=accent,b=secondary,report=lastSpeed});
  var plotLabel=Place(p,Cols(-1,0));plotLabel.Margin=M(0,4,0,12);var summary=Place(plotLabel,T("",12,Muted));var amount=Place(plotLabel,T("",12,Muted),1);
  var start=Btn("Start test",()=>{},true,0xE768);var stop=Btn("Stop",()=>{if(netCancel!=null)netCancel.Cancel();},false,0xE71A);stop.IsEnabled=false;
  var duration=new[]{3,6,10,15,18};
  var down=Btn("",()=>{});var up=Btn("",()=>{});
  Action labels=()=>{down.Content="Download   "+downSeconds+" s   ▾";up.Content="Upload   "+upSeconds+" s   ▾";};labels();
  down.Click+=(s,e)=>Choices("Download duration",duration.Select(z=>z+" seconds"),k=>{downSeconds=duration[k];labels();},Array.IndexOf(duration,downSeconds));
  up.Click+=(s,e)=>Choices("Upload duration",duration.Select(z=>z+" seconds"),k=>{upSeconds=duration[k];labels();},Array.IndexOf(duration,upSeconds));
  var bar2=Place(p,Buttons(start,stop,down,up));bar2.Margin=M(0,0,0,5);
  var notice=Place(p,T("",12,Muted,false,true));var log=Stack();
  Action history=()=>{
   log.Children.Clear();
   if(speeds.Count==0)Place(log,T("Completed tests appear here while the toolbox is open.",12.5,Muted));
   foreach(var result in speeds){
    var line=Cols(-1,-1,-1,-1,-1);
    var values=new[]{result.time.ToString("HH:mm:ss"),"↓  "+Metric(result.down)+" Mbps","↑  "+Metric(result.up)+" Mbps",Metric(result.latency)+" ms idle",Metric(result.jitter)+" ms jitter"};
    for(int n=0;n<values.Length;n++)Place(line,T(values[n],12.3,n==1?accent:n==2?secondary:TextColor,n==1||n==2),n);
    Place(log,Box(line,PanelBg,10,8)).Margin=M(0,0,3,5);
   }
  };
  Action render=()=>{
   var r=lastSpeed;host.Text=r.location+"    /    HTTPS speed test";phase.Text="●   "+r.phase;
   phase.Foreground=B(r.phase=="Failed"?"#FFAD90":r.phase=="Stopped"?Muted:Green);
   metrics[0].Text=Metric(r.latency);metrics[1].Text=Metric(r.jitter);metrics[2].Text=Metric(r.down);metrics[3].Text=Metric(r.up);
   dial.up=r.phase=="Upload";dial.rate=dial.up?r.up:r.down;dial.InvalidateVisual();plot.report=r;plot.InvalidateVisual();
   summary.Text=r.phase=="Ready"?"Live throughput   /   Mbps":r.phase=="Complete"?"Finished   ·   Gauge shows average download":r.phase=="Upload"?"Measuring upload…":r.phase=="Download"?"Measuring download…":r.phase=="Connecting"?"Checking idle latency and jitter…":r.phase;
   amount.Text=r.transferred>0?(r.transferred/1000000.0).ToString("0.0")+" MB transferred":"";
   notice.Text=speedNote==""?"Uses synthetic test data, up to 128 MB each way. Tests follow Windows routing. Results are estimates.":speedNote;
   notice.Foreground=B(speedNote==""?Muted:"#FFC293");
  };
  Group("Recent results");Add(log);history();render();
  start.Click+=async (s,e)=>{
   if(netCancel!=null||test&&!runNetworkTests)return;
   start.IsEnabled=up.IsEnabled=down.IsEnabled=false;stop.IsEnabled=true;
   var report=lastSpeed=new SpeedReport();speedNote="";
   var cts=NewNetJob();int view=generation;
   try{
    await MeasureSpeed(report,downSeconds,upSeconds,test?12000000:128000000,()=>{if(generation==view)render();},cts.Token);
    speeds.Insert(0,report);if(speeds.Count>5)speeds.RemoveAt(5);history();
    if(generation==view)Status("Speed test finished · "+Metric(report.down)+" Mbps down   /   "+Metric(report.up)+" Mbps up");
   }catch(Exception ex){
    bool stopped=cts.IsCancellationRequested;string stage=report.phase;report.phase=stopped?"Stopped":"Failed";
    if(!stopped){speedNote=stage+" failed. "+ConnectionProblem(ex);Log("Speed test "+stage+" · "+ex.GetBaseException().Message);}
    if(generation==view)Status(stopped?"Test stopped":"Speed test incomplete");
   }finally{
    FinishNetJob(cts);start.IsEnabled=up.IsEnabled=down.IsEnabled=true;stop.IsEnabled=false;
    if(generation==view)render();
   }
  };
 }

}
