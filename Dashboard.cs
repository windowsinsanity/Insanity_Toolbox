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

 static object Read(string path,string key,object def=null){try{return Registry.GetValue(path,key,def)??def;}catch{return def;}}
 const string NT=@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
 static string[] Query(string cls,string prop,string filter=""){
  try{using(var q=new ManagementObjectSearcher("SELECT "+prop+" FROM "+cls+(filter==""?"":" WHERE "+filter))){q.Options.Timeout=TimeSpan.FromSeconds(8);using(var rows=q.Get())return rows.Cast<ManagementObject>().Select(r=>Val(r[prop],"")).Where(v=>v!="").ToArray();}}catch{return new string[0];}
 }
 static string W(string cls,string prop){return Val(Query("Win32_"+cls,prop).FirstOrDefault());}
 static string JoinRows(string[] arr){return Val(string.Join("  •  ",arr.Distinct()));}
 Dictionary<string,string> pc=new Dictionary<string,string>();
 static string OsBuild(){return Val(Read(NT,"CurrentBuild"))+"."+Val(Read(NT,"UBR"));}
 static string OsName(){var name=W("OperatingSystem","Caption").Replace("Microsoft ","");return name=="Unavailable"?Val(Read(NT,"ProductName")):name;}
 static Dictionary<string,string> ReadPC(){
  var dict=new Dictionary<string,string>();
  dict["Windows"]=OsName();dict["Build"]=OsBuild();dict["Version"]=Val(Read(NT,"DisplayVersion"));
  dict["Processor"]=W("Processor","Name");dict["Graphics"]=JoinRows(Query("Win32_VideoController","Name"));
  var ram=Query("Win32_PhysicalMemory","ConfiguredClockSpeed");var m=MemInfo();
  dict["Memory"]=Bytes(m.total)+(ram.Length>0?"  ·  "+ram.Length+" modules  ·  "+ram.First()+" MT/s":"");
  dict["Mainboard"]=W("BaseBoard","Product");dict["BIOS"]=W("BIOS","SMBIOSBIOSVersion");
  dict["System drive"]=new DriveInfo(Path.GetPathRoot(SystemDir)).Name+"    "+Bytes(new DriveInfo(Path.GetPathRoot(SystemDir)).TotalSize);
  dict["Time zone"]=TimeZoneInfo.Local.DisplayName;
  var networks=Adapters();var primary=networks.FirstOrDefault();
  dict["Network"]=primary==null?"Offline":primary.Name;
  dict["DNS"]=primary==null?"Offline":ProviderName(NameServers(primary,true).Length>0?NameServers(primary,true):NameServers(primary,false));
  try{dict["Missing drivers"]=Devices().Length.ToString();}catch{dict["Missing drivers"]="Unavailable";}
  try{using(var plans=new ManagementObjectSearcher(@"root\cimv2\power","SELECT ElementName FROM Win32_PowerPlan WHERE IsActive=TRUE"))
   using(var rows=plans.Get())dict["Power plan"]=Val(rows.Cast<ManagementObject>().First()["ElementName"]);}catch{dict["Power plan"]="Unavailable";}
  dict["Windows Update"]=UpdateState();dict["Architecture"]=Environment.Is64BitOperatingSystem?"64-bit":"32-bit";
  dict["Session"]=admin?"Administrator":"Standard user";return dict;
 }
 string PC(string k){return pc.ContainsKey(k)?pc[k]:"Reading…";}
 bool reading;
 async Task RefreshPC(){
  if(reading)return;reading=true;try{Status("Reading system information…");pc=await Task.Run(()=>ReadPC());if(page=="Dashboard"||page=="About This PC")Go(page);Status("System information refreshed  ·  "+DateTime.Now.ToShortTimeString());}
  catch(Exception ex){if(test)throw;Status("Limited hardware information");Log(ex.Message);}finally{reading=false;}
 }
 [StructLayout(LayoutKind.Sequential)]struct Memory{public uint length,load;public ulong total,available,pagefile,freepage,virt,freevirt,extended;}
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref Memory m);
 [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
 [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
 static Memory MemInfo(){Memory info=new Memory();info.length=(uint)Marshal.SizeOf(info);GlobalMemoryStatusEx(ref info);return info;}
 long prevIdle,prevTotal,lastRx,lastTx;double cpu=-1,rx,tx,when;
 string gpuUsage="—",diskIn="—",diskOut="—";bool countersBusy;
 Memory memory;DriveInfo drive=new DriveInfo(Path.GetPathRoot(SystemDir));
 void Sample(){
  long idle,k,u;if(GetSystemTimes(out idle,out k,out u)){if(prevTotal>0&&k+u>prevTotal)cpu=Math.Max(0,Math.Min(100,100.0*(1.0-(double)(idle-prevIdle)/(k+u-prevTotal))));prevTotal=k+u;prevIdle=idle;}
  memory=MemInfo();try{var stats=Adapters().Select(n=>n.GetIPStatistics()).ToArray();long r=stats.Sum(n=>n.BytesReceived),t=stats.Sum(n=>n.BytesSent);double now=GetTickCount64()/1000.0;
  if(when>0&&now>when){rx=Math.Max(0,(r-lastRx)/(now-when));tx=Math.Max(0,(t-lastTx)/(now-when));}
  when=now;lastRx=r;lastTx=t;}catch{}
 }
 class Meter{public TextBlock label;public Border bar;public Grid track;public void Set(string text,double percent){label.Text=text;double f=Math.Max(0,Math.Min(1,percent/100));track.ColumnDefinitions[0].Width=new GridLength(f,GridUnitType.Star);track.ColumnDefinitions[1].Width=new GridLength(1-f,GridUnitType.Star);}}
 List<Meter> meters=new List<Meter>();TextBlock uptime;Window widget;
 Border MeterTile(string name,int icon,string color){
  var p=Stack();var a=Place(p,Cols(19,-1));Place(a,IconText(icon,14,color));Place(a,T(name,12.5,Muted,true),1).Margin=M(5);
  var text=Place(p,T("Sampling…",17,TextColor,true));text.Margin=M(1,4,0,9);var line=Cols(-1,-1);var fill=Place(line,Box(null,color,0,3,null));
  Place(p,Box(line,"#2B3142",0,3,null)).Height=5;
  meters.Add(new Meter{label=text,bar=fill,track=line});return Box(p);
 }
 async void Live(){
  if((WindowState==WindowState.Minimized||page!="Dashboard")&&widget==null)return;Sample();UpdateMeters();
  if(widget!=null&&!countersBusy){countersBusy=true;try{
    var result=await Task.Run(()=>{double v;var g=Query("Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine","UtilizationPercentage","Name LIKE '%engtype_3D%'");string reads="—",writes="—";try{using(var q=new ManagementObjectSearcher("SELECT DiskReadBytesPersec, DiskWriteBytesPersec FROM Win32_PerfFormattedData_PerfDisk_PhysicalDisk WHERE Name='_Total'"))
      using(var vals=q.Get())foreach(ManagementObject n in vals){reads=Bytes(Convert.ToDouble(n["DiskReadBytesPersec"]))+"/s";writes=Bytes(Convert.ToDouble(n["DiskWriteBytesPersec"]))+"/s";}}catch{}
     return new[]{g.Length==0?"—":Math.Min(100,g.Sum(n=>double.TryParse(n,out v)?v:0)).ToString("0")+"%",reads,writes};});
    gpuUsage=result[0];diskIn=result[1];diskOut=result[2];if(widget!=null)RenderMonitor();}catch{}finally{countersBusy=false;}}
 }
 void UpdateMeters(){
  string p=cpu<0?"Sampling…":cpu.ToString("0")+"%",r=Bytes(memory.total-memory.available)+" / "+Bytes(memory.total),free="Unavailable";double used=0;
  try{free=Bytes(drive.AvailableFreeSpace)+" free";used=(1-drive.TotalFreeSpace/(double)drive.TotalSize)*100;}catch{}
  if(meters.Count==3){
   meters[0].Set(p,cpu);meters[1].Set(r,memory.load);meters[2].Set(free,used);
   var span=TimeSpan.FromMilliseconds(GetTickCount64());uptime.Text=string.Format("{0}d  {1}h  {2}m",span.Days,span.Hours,span.Minutes);
  }
  if(widget!=null){history.Add(Math.Max(cpu,0));if(history.Count>40)history.RemoveAt(0);RenderMonitor();}
 }
 class Waves:FrameworkElement{
  public string A,E;public ImageSource Mark;protected override void OnRender(DrawingContext dc){
   double w=ActualWidth,h=ActualHeight;dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h),13,13));
   var bg=Blend(A,E,8);dc.DrawRectangle(bg,null,new Rect(0,0,w,h));
   for(int i=0;i<26;i++){double f=i/25.0;var path=new StreamGeometry();using(var g=path.Open()){g.BeginFigure(new Point(w*.42,h*(1.2-f*.13)),false,false);g.BezierTo(new Point(w*.76,h*(1.27-f*.18)),new Point(w*(.54+f*.2),h*(-.5+f*1.75)),new Point(w*1.07,h*(.28-f*.8)),true,false);}var b=Blend("#EDF8FF","#FFFFFF");b.Opacity=.11+.45*Math.Pow(Math.Sin(f*Math.PI),6);dc.DrawGeometry(null,new Pen(b,i%11==0?1.5:.75),path);}
   if(Mark!=null){
    double size=h*1.2;
    dc.PushOpacity(.24);
    dc.DrawImage(Mark,new Rect(w-size-18,(h-size)/2,size,size));
    dc.Pop();
   }
   dc.Pop();
  }
 }

 void Dashboard(){
  Intro("Overview","Windows 11  /  Insanity Pro Superlite");
  var hero=Add(new Grid{Height=107},12);Place(hero,new Waves{A=accent,E=secondary,Mark=Icon});
  var text=Place(hero,Stack());text.Margin=M(22,0,0,0);text.HorizontalAlignment=HorizontalAlignment.Left;
  Place(text,T("T H I S   D E V I C E",10.5,"#262458",true));
  var os=Place(text,T(PC("Windows"),25,"#0E1029",true));os.Margin=M(0,2,0,3);os.MaxWidth=490;os.HorizontalAlignment=HorizontalAlignment.Left;
  Place(text,T(PC("Version")+"     /     "+Environment.MachineName+"     /     "+TimeZoneInfo.Local.StandardName,12.5,"#191B41"));
  var grid=Add(Cols(-1,-1,-1,-1),11);
  var names=new[]{"OS build","Insanity Edition","Architecture","Session"};var data=new[]{PC("Build"),"Superlite",PC("Architecture"),PC("Session")};
  for(int i=0;i<4;i++){var p=Stack();Place(p,T(names[i],12,Muted));Place(p,T(data[i],15,TextColor,true)).Margin=M(0,4);
    var box=Place(grid,Box(p),i);box.Padding=M(14,10,14,11);box.Margin=M(i==0?0:5,0,i==3?0:5);}
  int missing;
  if(int.TryParse(PC("Missing drivers"),out missing)&&missing>0)
   Row(missing==1?"1 device needs a driver":missing+" devices need drivers","Check hardware IDs or match an offline driver folder.",Btn("Review drivers",()=>Go("Drivers"),true),0xE964);
  else Row("Welcome to Insanity Toolbox "+Version,"Choose a theme, adjust the interface or try the live monitor.",Btn("Personalize",()=>Go("Settings"),true),0xE771);
  var info=Stack();var block=Add(Box(info),10);block.Padding=M(16,11,16,13);
  var titlebar=Place(info,Cols(-1,0));Place(titlebar,T("System & hardware",15,TextColor,true));var more=Place(titlebar,Btn("About This PC   ›",()=>Go("About This PC")),1);more.Padding=M(10,5,10,5);more.FontSize=12;
  var hw=Place(info,Cols(-1,1,-1));hw.Margin=M(0,10,0,0);Place(hw,Box(null,Line,0,0,null),1);
  var left=Place(hw,Stack());left.Margin=M(0,0,16);var right=Place(hw,Stack(),2);right.Margin=M(18);
  uptime=Pair(left,"Uptime","—");Pair(left,"Network",PC("Network"));Pair(left,"DNS",string.Join("  •  ",PC("DNS").Split('•').Take(2).Select(v=>v.Trim()))).ToolTip=PC("DNS");Pair(left,"Updates",PC("Windows Update"));
  Pair(right,"CPU",PC("Processor"));Pair(right,"GPU",PC("Graphics"));Pair(right,"RAM",PC("Memory"));Pair(right,"Board",PC("Mainboard"));
  var live=Add(Cols(-1,0),9);Place(live,T("Live performance",15,TextColor,true));Place(live,T("●   LIVE",10.5,Green,true),1);
  var row=Add(Cols(-1,-1,-1),12);
  Place(row,MeterTile("Processor",0xE950,accent)).Margin=M(0,0,6);Place(row,MeterTile("Memory",0xE964,secondary),1).Margin=M(5,0,5);Place(row,MeterTile("System drive",0xEDA2,Green),2).Margin=M(6);
  var shortcuts=Add(Cols(-1,-1,-1,-1),0);
  var dest=new[]{"App Library","Drivers","Cache Cleanup","Internet & DNS"};
  for(int i=0;i<4;i++){string target=dest[i];var b=Place(shortcuts,Btn(target,()=>Go(target),false,icons[Array.IndexOf(pages,target)]),i);b.Height=39;b.Margin=M(i==0?0:5,0,i==3?0:5);}
  UpdateMeters();
 }
 TextBlock Pair(Panel p,string label,string value){var g=Place(p,Cols(75,-1));g.Height=23;Place(g,T(label,12.5,Muted));var v=Place(g,T(value,12.5),1);v.ToolTip=value;return v;}
 void Details(){
  Intro("About This PC","System report for "+Environment.MachineName);
  Bar(Btn("Export report",()=>SaveText("Insanity PC report.txt",string.Join("\r\n",pc.Select(k=>k.Key+"    "+k.Value))),true,0xE74E),Btn("Device Manager",()=>Open(Tool("devmgmt.msc"))),Btn("System information",()=>Open(Tool("msinfo32.exe"))));
  foreach(var kv in pc){var line=Cols(150,-1);Place(line,T(kv.Key,13,Muted));Place(line,T(kv.Value,13,TextColor,true,true),1);var b=Add(Box(line),6);b.Padding=M(14,9,14,9);}
 }
 void SaveText(string filename,string content){var dlg=new SaveFileDialog{FileName=filename,Filter="Text document|*.txt"};if(!test&&dlg.ShowDialog(this)==true){File.WriteAllText(dlg.FileName,content,Encoding.UTF8);Status("Report saved");}}
 void About(){
  Intro("About Toolbox","Insanity Toolbox    /    "+Version);
  var g=Add(new Grid{Height=104});Place(g,new Waves{A=accent,E=secondary,Mark=Icon});var s=Place(g,Stack());s.Margin=M(22);Place(s,T("Insanity Toolbox  "+Version,25,"#0E1029",true));Place(s,T("Windows 11 - Insanity Pro Superlite",14,"#191B41"));
  Row("About This PC","Hardware, storage, Windows build and exportable report.",Btn("View details",()=>Go("About This PC")),0xE7F8);
  Row("Toolbox updates",releaseStatus,Buttons(Btn("Check for updates",async()=>await CheckToolboxRelease(true)),Btn("GitHub releases",OpenReleasePage)),0xE72C);
  Row("Numbered console","Use the original keyboard-driven Insanity menus.",Btn("Open console",()=>Open(FileAt("Launch Insanity Toolbox.cmd"))),0xE756);
  Row("Activity and preferences","View your log, saved settings and preference backups.",Btn("Open folder",()=>{Directory.CreateDirectory(Data);Open(Data);}),0xE8B7);
  Row("Local help","Features, requirements and recovery steps.",Btn("Read guide",()=>Inspect("Insanity Toolbox "+Version,File.ReadLines(FileAt("Readme.txt")))),0xE897);
  Row("Keyboard shortcuts","Ctrl + K   Search tools      •      Enter   Open first result      •      Esc   Dismiss search",null,0xE765);
 }
 string PrefFile{get{return Path.Combine(Data,"appearance.txt");}}
 void LoadPrefs(){
  try{string[] parts=File.ReadAllLines(PrefFile);theme=Math.Max(0,Array.IndexOf(themes,parts[0]));zoom=parts[1]=="110"?1.1:parts[1]=="90"?.9:1;if(parts[2]=="Tray")Tray(true);if(parts.Length>=6){mini=parts[3]=="Small";onTop=parts[4]=="Pinned";dim=parts[5]=="Dim";}}catch{}
 }
 void StorePrefs(){if(test)return;Directory.CreateDirectory(Data);File.WriteAllLines(PrefFile,new[]{themes[theme],((int)Math.Round(zoom*100)).ToString(),tray==null?"Off":"Tray",mini?"Small":"Full",onTop?"Pinned":"Normal",dim?"Dim":"Opaque"});}
 Forms.NotifyIcon tray;
 void RestoreApp(){Show();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();}
 void Tray(bool on){
  if(on&&tray==null){
   tray=new Forms.NotifyIcon{Icon=new System.Drawing.Icon(FileAt("Insanity Toolbox.ico")),Text="Insanity Toolbox "+Version,Visible=true};
   var menu=new Forms.ContextMenuStrip();menu.Items.Add("Open toolbox",null,(s,e)=>RestoreApp());menu.Items.Add("Toggle monitor",null,(s,e)=>ToggleWidget());menu.Items.Add("Settings",null,(s,e)=>{RestoreApp();Go("Settings");});menu.Items.Add("Exit",null,(s,e)=>Close());tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>RestoreApp();
  }else if(!on&&tray!=null){tray.Visible=false;tray.Dispose();tray=null;RestoreApp();}
 }
 void Settings(){
  Intro("Settings","Personalize the toolbox for this Windows account.");
  Group("Accent theme");var deck=Add(Cols(-1,-1,-1,-1));
  for(int i=0;i<4;i++){var id=i;var b=Btn(themes[i],()=>{theme=id;UpdateMonitor();Build();Go("Settings");});var p=Stack();var sw=Place(p,Box(null,accents[i],0,4,null));sw.Width=100;sw.Height=7;sw.Background=Blend(accents[i],ends[i]);Place(p,T((theme==i?"✓  ":"")+themes[i],13,TextColor,true)).Margin=M(0,9);b.Content=p;b.Padding=new Thickness(14);b.Margin=M(0,0,8);b.BorderThickness=new Thickness(1);b.BorderBrush=B(theme==id?accent:Line);Place(deck,b,i);}
  Group("Interface size");Bar(new[]{.9,1.0,1.1}.Select(v=>Btn(v.ToString("P0"),()=>{zoom=v;Scale();StorePrefs();Go("Settings");},v==zoom)).ToArray());
  Note("Scaling adapts to the available screen space.");
  Group("Desktop");
  Row("Floating monitor","Live CPU, GPU, RAM, disk and network readings. Close it to stop extra polling.",Btn("Toggle monitor",ToggleWidget),0xE9D9);
  var options=Bar(Btn(mini?"Compact  ✓":"Compact",()=>{mini=!mini;UpdateMonitor();Go(page);},mini),Btn(onTop?"Always on top  ✓":"Always on top",()=>{onTop=!onTop;UpdateMonitor();Go(page);},onTop),Btn(dim?"85% opacity  ✓":"85% opacity",()=>{dim=!dim;UpdateMonitor();Go(page);},dim));
  options.Margin=M(0,0,0,8);
  Row("Notification area icon","Minimize to the tray while the app is open. This does not add a startup task.",Switch(tray!=null,on=>{Tray(on);StorePrefs();}),0xE74A);
  Row("Reset appearance","Restore default colors, size and tray preference.",Btn("Reset",()=>{theme=0;zoom=1;Tray(false);mini=false;onTop=true;dim=false;UpdateMonitor();Build();Go("Settings");}),0xE72C);
 }

}
