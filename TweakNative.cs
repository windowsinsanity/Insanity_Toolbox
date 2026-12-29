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

 // These four settings use Windows APIs, never preset values or raw registry substitutions.
 class NativeState {
  public bool on,canChange=true;
  public string detail="";
  public Guid scheme;
  public uint timeout;
  public int original=-1;
  public string Label {get{return (canChange?(on?"On":"Off")+"   ·   ":"")+detail;}}
  public bool SameAs(NativeState s){return on==s.on&&canChange==s.canChange&&scheme==s.scheme&&timeout==s.timeout&&original==s.original;}
 }
 const string nvStore=@"SOFTWARE\Insanity Toolbox\NVMe";
 const string mma=@"$ErrorActionPreference='Stop'; Import-Module ($PSHOME+'\Modules\MMAgent\MMAgent.psd1'); ";
 static readonly Guid diskSub=new Guid("0012ee47-9041-4b5d-9b77-535fba8b1442"), nvIdle=new Guid("d639518a-e56d-4345-8af2-b9f32fb26109");
 [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root,out IntPtr scheme);
 [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr address);
 [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root,ref Guid plan,ref Guid sub,ref Guid item,out uint value);
 [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root,ref Guid plan,ref Guid sub,ref Guid item,uint value);
 [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root,ref Guid plan);
 [DllImport("powrprof.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.U1)]
 static extern bool GetPwrCapabilities([Out] byte[] caps);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)] static extern bool ReadFx(uint action,uint param,out int value,uint flags);
 [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)] static extern bool WriteFx(uint action,uint param,IntPtr value,uint flags);
 static void CheckPower(uint rc){if(rc!=0)throw new System.ComponentModel.Win32Exception((int)rc);}
 static Guid CurrentPlan(){
  IntPtr ptr;CheckPower(PowerGetActiveScheme(IntPtr.Zero,out ptr));
  try{return (Guid)Marshal.PtrToStructure(ptr,typeof(Guid));}finally{LocalFree(ptr);}
 }
 static uint ReadTimeout(Guid plan){
  Guid a=diskSub,b=nvIdle;uint n;
  CheckPower(PowerReadACValueIndex(IntPtr.Zero,ref plan,ref a,ref b,out n));
  if(n>60000)throw new InvalidOperationException("Unexpected NVMe timeout.");
  return n;
 }
 static NativeState GetNvme(){
  using(var searcher=new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage","SELECT BusType FROM MSFT_PhysicalDisk WHERE BusType=17"))
  using(var drives=searcher.Get()){
   if(drives.Count==0)throw new InvalidOperationException("No NVMe drive detected.");
  }
  var live=new NativeState{scheme=CurrentPlan()};live.timeout=ReadTimeout(live.scheme);
  live.on=live.timeout==60000;
  using(var key=Registry.LocalMachine.OpenSubKey(nvStore)){
   var original=key==null?null:key.GetValue(live.scheme.ToString("D"));
   if(original!=null){
    if(!(original is int)||(int)original<0||(int)original>=60000)throw new InvalidDataException("Invalid saved timeout.");
    live.original=(int)original;
   }
  }
  live.detail="AC timeout "+live.timeout+" ms"+(live.original<0?"":"   ·   saved "+live.original+" ms");
  if(live.on&&live.original<0){live.canChange=false;live.detail="On   ·   No saved timeout for this plan";}
  if(!live.on&&live.original>=0&&live.original!=live.timeout){live.canChange=false;live.detail="Timeout changed elsewhere   ·   "+live.detail;}
  return live;
 }
 static void SetTimeout(Guid plan,uint value){
  if(test||!admin||value>60000)throw new InvalidOperationException("Cannot change the power setting.");
  Guid a=diskSub,b=nvIdle;
  if(CurrentPlan()!=plan)throw new InvalidOperationException("Power plan changed. Refresh first.");
  CheckPower(PowerWriteACValueIndex(IntPtr.Zero,ref plan,ref a,ref b,value));
  // Never reactivate a plan that the user has switched away from.
  if(CurrentPlan()==plan)CheckPower(PowerSetActiveScheme(IntPtr.Zero,ref plan));
  if(ReadTimeout(plan)!=value)throw new IOException("Windows did not keep the new timeout.");
 }
 static void ChangeNvme(NativeState before,bool enable){
  if(test||!admin||!before.canChange||before.on==enable||(!enable&&before.original<0))throw new InvalidOperationException("Cannot change the NVMe setting.");
  var plan=before.scheme;string name=plan.ToString("D");
  uint goal=enable?60000u:(uint)before.original;
  using(var key=Registry.LocalMachine.CreateSubKey(nvStore)){
   if(CurrentPlan()!=plan||ReadTimeout(plan)!=before.timeout)throw new InvalidOperationException("Power settings changed. Refresh first.");
   if(enable){key.SetValue(name,(int)before.timeout,RegistryValueKind.DWord);key.Flush();}
   try{SetTimeout(plan,goal);}
   catch(Exception ex){
    try{
     if(ReadTimeout(plan)==goal)SetTimeout(plan,before.timeout);
     if(enable&&ReadTimeout(plan)==before.timeout)key.DeleteValue(name,false);
    }catch(Exception rollback){throw new IOException(ex.Message+" Verify the timeout in Power Options. "+rollback.Message);}
    throw;
   }
   if(!enable)key.DeleteValue(name,false);
  }
 }
 static string NativeInfo(int id){
  switch(id){
   case 59:return "Windows Memory Manager (MMAgent)\nEnabling page combining can reduce RAM use and add CPU work. A restart may be needed.";
   case 77:return "Windows hibernation file (powercfg)\nOff removes the file and prevents hibernation and Fast Startup. On creates a Windows-managed file. A custom size or mode may need to be set again in Power & Sleep.";
   case 82:return "Primary NVMe idle timeout, plugged in\nOn saves this plan's original delay and requests 60 seconds. Off restores its saved delay. Battery settings stay unchanged. Drive and firmware support varies.";
   case 93:return "Windows UI effects (SystemParametersInfo)\nOn permits effects for this account. Off suppresses them. Applications can have additional settings.";
   default:throw new InvalidOperationException("Unknown Windows control.");
  }
 }
 static async Task<NativeState> ReadNative(int id){
  try{
   switch(id){
    case 59:
     var value=(await Run(ps,PSArgs(mma+"(Get-MMAgent).PageCombining"),false,12)).Trim();bool combined;
     if(!bool.TryParse(value,out combined))throw new InvalidOperationException("Page combining unavailable.");
     return new NativeState{on=combined,detail="Windows Memory Manager"};
    case 77:
     // First nine BOOLEAN fields in SYSTEM_POWER_CAPABILITIES include SystemS4 and HiberFilePresent.
     var caps=new byte[256];if(!GetPwrCapabilities(caps))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
     if(caps[6]==0&&caps[8]==0)throw new InvalidOperationException("Hibernation not supported on this PC.");
     return new NativeState{on=caps[8]!=0,detail="Windows hibernation file"};
    case 82:return await Task.Run(()=>GetNvme());
    case 93:
     int effects;if(!ReadFx(0x103E,0,out effects,0))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
     return new NativeState{on=effects!=0,detail="This account"};
    default:throw new InvalidOperationException("Unknown Windows control.");
   }
  }catch(Exception ex){return new NativeState{canChange=false,detail="Unavailable   ·   "+Cut(ex.Message.Split('\n')[0],70)};}
 }
 static async Task ApplyNative(Rule r,NativeState last,bool desired){
  if(test||!r.native||!last.canChange||desired==last.on||r.machine&&!admin)throw new InvalidOperationException("Cannot change this setting.");
  var now=await ReadNative(r.id);
  if(!now.SameAs(last))throw new InvalidOperationException("This setting changed. Check its new state before retrying.");
  switch(r.id){
   case 59:await Run(ps,PSArgs(mma+(desired?"Enable":"Disable")+"-MMAgent -PageCombining"));break;
   case 77:await Run(Tool("powercfg.exe"),"/hibernate "+(desired?"on":"off"));break;
   case 82:await Task.Run(()=>ChangeNvme(now,desired));break;
   case 93:
    if(!WriteFx(0x103F,0,desired?new IntPtr(1):IntPtr.Zero,3))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    break;
   default:throw new InvalidOperationException("Unknown Windows control.");
  }
 }
 CheckBox SystemSwitch(Change x,TextBlock state){
  CheckBox sw=null;
  Action render=()=>{
   var live=x.live;
   state.Text=live==null?"Checking Windows…":live.Label;state.ToolTip=state.Text;
   state.Foreground=B(live==null?Muted:!live.canChange?"#FFBB83":live.on?Green:Muted);
   sw.IsChecked=live!=null&&live.on;sw.IsEnabled=live!=null&&live.canChange;
   sw.ToolTip=live!=null&&live.canChange?"Confirm this change separately":state.Text;
   if(tweaks!=null&&tweaks.Contains(x)&&page=="Windows & Gaming"&&reviewBtn!=null){
    if(modePick==2||modePick==4||modePick==10)DrawRules(false);else Recount();
   }
  };
  sw=Switch(false,desired=>{
   var last=x.live;sw.IsChecked=last!=null&&last.on;
   if(test||last==null||!last.canChange||desired==last.on)return;
   if(x.rule.machine&&!admin){ElevateTweaks();return;}
   if(!Ask((desired?"Turn on ":"Turn off ")+x.rule.title+" now?\n\n"+NativeInfo(x.rule.id)+"\n\nCurrent   "+last.Label+"\nThis change is separate from your staged tweaks."))return;
   Work("Updating "+x.rule.title+"…",async()=>{
    sw.IsEnabled=false;
    Exception failed=null;
    try{await ApplyNative(x.rule,last,desired);}catch(Exception ex){failed=ex;}
    x.live=await (x.reading=ReadNative(x.rule.id));render();
    if(failed!=null)throw failed;
    if(x.live.on!=desired||!x.live.canChange||x.live.scheme!=last.scheme)throw new IOException("Windows did not confirm the requested state. Refresh after restarting or check policy.");
    Status(x.rule.title+"   ·   "+x.live.Label+(x.rule.id==59?"   ·   Restart may be needed":""));
   });
  });
  sw.IsEnabled=false;
  LoadNative(x,render);return sw;
 }
 async void LoadNative(Change x,Action render){
  try{
   if(x.reading==null)x.reading=ReadNative(x.rule.id);
   x.live=await x.reading;
   await Dispatcher.InvokeAsync(render,DispatcherPriority.Background);
  }catch(Exception ex){if(!lifetime.IsCancellationRequested)Log(ex.Message);}
 }

}
