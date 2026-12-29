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

 bool mini,dim,onTop=true;
 List<double> history=new List<double>();
 TextBlock[] readings;
 System.Windows.Shapes.Polyline chart;
 void ToggleWidget(){
  if(widget!=null){widget.Close();return;}
  var wa=SystemParameters.WorkArea;
  widget=new Window{Title="Insanity Monitor",Width=264,SizeToContent=SizeToContent.Height,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Background=B(PanelBg),Left=test?-5000:wa.Right-285,Top=test?-5000:wa.Top+28,ShowActivated=!test};
  widget.Closed+=(s,e)=>{widget=null;history.Clear();readings=null;chart=null;};
  BuildMonitor();widget.Show();Live();
 }
 void UpdateMonitor(){StorePrefs();if(widget!=null)BuildMonitor();}
 void BuildMonitor(){
  widget.Topmost=onTop&&!test;widget.Opacity=dim?.85:1;
  var p=Stack();var h=Place(p,Cols(-1,0,0));Place(h,T("INSANITY   /   LIVE",12,accent,true));
  Place(h,Glyph(mini?0xE740:0xE73F,mini?"Full monitor":"Compact monitor",()=>{mini=!mini;UpdateMonitor();}),1);
  Place(h,Glyph(0xE8BB,"Close monitor",()=>widget.Close()),2);
  h.Background=Brushes.Transparent;h.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed&&widget!=null)widget.DragMove();};
  readings=new TextBlock[8];string[] labels={"CPU","Memory","GPU 3D","Disk read","Disk write","System drive","Download","Upload"};
  var all=Place(p,Stack());all.Margin=M(0,6,0,13);
  for(int i=0;i<labels.Length;i++){
   if(mini&&i>=3&&i<=5)continue;
   var row=Place(all,Cols(-1,0));row.Height=mini?23:27;
   Place(row,T(labels[i],13,Muted));readings[i]=Place(row,T("—",13,i<3?accent:i>5?secondary:TextColor,true),1);
   if(i==0&&!mini){
    var graph=new Canvas{Height=40,Width=218,ClipToBounds=true};
    for(int y=10;y<40;y+=10)Place(graph,new System.Windows.Shapes.Line{X1=0,X2=218,Y1=y,Y2=y,Stroke=B(Line)});
    chart=Place(graph,new System.Windows.Shapes.Polyline{Stroke=Blend(accent,secondary),StrokeThickness=2,StrokeLineJoin=PenLineJoin.Round});
    Place(all,Box(graph,"#0C101A",4,6,null)).Margin=M(0,4,0,6);
   }
   if(i==2||i==5)Place(all,Box(null,Line,0,0,null)).Height=1;
  }
  Place(p,Btn("Open toolbox",RestoreApp,true));widget.Content=Box(p,PanelBg,15,0,accent);
  RenderMonitor();
 }
 void RenderMonitor(){
  if(widget==null||readings==null)return;
  string free="—";try{free=Bytes(drive.AvailableFreeSpace)+" free";}catch{}
  string[] values={cpu<0?"—":cpu.ToString("0")+"%",memory.load+"%",gpuUsage,diskIn,diskOut,free,Bytes(rx)+"/s",Bytes(tx)+"/s"};
  for(int i=0;i<values.Length;i++)if(readings[i]!=null)readings[i].Text=values[i];
  if(!mini&&chart!=null)chart.Points=new PointCollection(history.Select((v,i)=>new Point((40-history.Count+i)*217.0/39,39-.38*v)));
 }

}
