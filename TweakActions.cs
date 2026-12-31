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

 void Targets(){
  var list=Stack();
  Place(list,T("Network adapter    /    050 and 149",14,accent,true));
  Place(list,T(nicLabel==""?"Choose an adapter before changing TCP preferences.":nicLabel+"    "+chosenNic,13,TextColor,false,true)).Margin=M(0,8,0,10);
  var nic=Place(list,Btn("Select adapter",()=>{}));nic.Click+=(s,e)=>{Window.GetWindow(nic).Close();PickTarget(false);};
  Place(list,T("Game executable    /    070",14,accent,true)).Margin=M(0,22,0,7);
  Place(list,T(chosenGame==""?"Select a local .exe. This does not launch the game.":chosenGame,13,TextColor,false,true)).Margin=M(0,0,0,10);
  var game=Place(list,Btn("Choose EXE",()=>{}));game.Click+=(s,e)=>{Window.GetWindow(game).Close();PickTarget(true);};
  Place(list,T("To restore a change, pick the same target again. Presets never include file paths or adapter IDs.",12.5,Muted,false,true)).Margin=M(0,18,0,5);
  var disk=Btn("Inspect drive type",()=>{});disk.Click+=(s,e)=>{Window.GetWindow(disk).Close();StorageInfo();};
  Dialog("Targets & hardware",list,Buttons(disk),590,400);
 }
 void PickTarget(bool game){
  if(game){
   var file=new OpenFileDialog{Filter="Windows programs|*.exe",CheckFileExists=true,Multiselect=false};
   if(test||file.ShowDialog(this)!=true)return;
   if(!Change.IsGame(file.FileName)||new DriveInfo(Path.GetPathRoot(file.FileName)).DriveType==DriveType.Network)throw new IOException("Choose an executable on a local drive.");
   SetTarget(true,file.FileName,Path.GetFileName(file.FileName));
  }else{
   var nics=NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.NetworkInterfaceType!=NetworkInterfaceType.Loopback&&x.NetworkInterfaceType!=NetworkInterfaceType.Tunnel&&Regex.IsMatch(x.Id,@"^\{?[a-fA-F0-9-]{36}\}?$")).OrderByDescending(a=>a.OperationalStatus==OperationalStatus.Up).ToList();
   if(nics.Count==0){Info("No matching network adapter found.");return;}
   Choices("Which adapter should the TCP settings use?",nics.Select(x=>x.Name+"   ·   "+x.OperationalStatus),i=>SetTarget(false,nics[i].Id,nics[i].Name),nics.FindIndex(x=>string.Equals(chosenNic,x.Id,StringComparison.OrdinalIgnoreCase)));
  }
 }
 void SetTarget(bool game,string path,string name){
  var affected=tweaks.Where(x=>game?x.rule.game:x.rule.adapter).ToArray();
  if(affected.Any(x=>x.pending)&&!Ask("Clear pending changes for this target and choose another one? Other pending settings will stay selected."))return;
  if(game)chosenGame=path;else{chosenNic=path;nicLabel=name;}
  foreach(var old in affected){
   elements.Remove(old);var updated=new Change(old.rule,path);updated.Load();tweaks[old.rule.id-1]=updated;
  }
  FocusRules(false);Status("Selected "+name);
 }
 void StorageInfo(){
  Work("Checking storage…",async()=>{
   string drives="",limits="";
   try{drives=await Run(ps,PSArgs("$ErrorActionPreference='Stop'; Get-PhysicalDisk | Select-Object FriendlyName,MediaType,BusType | Format-Table -AutoSize | Out-String"),false,18);}catch{drives="Physical disk details unavailable.";}
   try{
    var info=await Run(Tool("powercfg.exe"),"/qh SCHEME_CURRENT SUB_DISK");
    var groups=Regex.Split(info,@"(?im)(?=^\s*Power Setting GUID:)").Where(t=>t.IndexOf("NVMe",StringComparison.OrdinalIgnoreCase)>=0);
    limits=string.Join("\n",groups);if(limits=="")limits="No NVMe power entries were reported by name.";
   }catch{limits="Power settings unavailable.";}
   Inspect("Storage & NVMe idle settings",new[]{drives,limits});
  });
 }
 void GuardInfo(){
  Work("Reading device security…",async()=>{
   string statusText=await Run(ps,PSArgs("$ErrorActionPreference='Stop'; $g=Get-CimInstance -Namespace root\\Microsoft\\Windows\\DeviceGuard -ClassName Win32_DeviceGuard; 'VBS status  ' + $g.VirtualizationBasedSecurityStatus; 'Memory Integrity running  ' + ($g.SecurityServicesRunning -contains 2)"));
   Inspect("Device security",new[]{statusText,"\nVBS    0 = off      1 = enabled but inactive      2 = running"});
  });
 }
 void InspectRule(Change x){
  var r=x.rule;var inner=Stack();
  Place(inner,T(r.category+"   /   "+r.scope+"   /   "+r.risk,13,accent,true,true));
  Place(inner,T(r.note,14,TextColor,false,true)).Margin=M(0,9,0,14);
  string target=r.adapter?nicLabel:r.game?chosenGame:"";
  string detail=x.scope+"\n\nCurrent\n"+x.ValuesText(x.now)+(x.original==null?"":"\n\nSaved original\n"+x.ValuesText(x.original));
  if(!r.check&&x.next!=null)detail+="\n\nRequested when on\n"+x.ValuesText(x.next);
  if(!r.check&&x.off!=null&&!x.restore)detail+="\n\nReset values without a backup\n"+x.ValuesText(x.off);
  if(r.native)detail=NativeInfo(r.id)+"\n\n"+x.Summary();
  var box=Field(detail,"Current values and scope");box.TextWrapping=TextWrapping.Wrap;box.IsReadOnly=true;box.FontFamily=new FontFamily("Consolas");box.Padding=new Thickness(12);
  Place(inner,box);Place(inner,T(x.Summary()+(target==""?"":"   /   "+target),13,secondary,true,true)).Margin=M(0,12,0,6);
  string note=r.native?"Use the switch on the card. Each change requires confirmation and is separate from presets and Review & apply.":r.check?"This entry is outside batch changes. Windows tools have their own controls.":x.dirty?"The value differs from the saved change. Review the original before making any further changes.":x.alreadyDefault?"The tweak value already matches the Windows 11 Pro reference.":x.reset?"Turning this off stages the reset values shown above and saves the current values for Restore.":r.op=="service"?"Changes service startup only. No process will be stopped.":"Windows or device policy can ignore a preference. A sign-out or restart may be needed.";
  Place(inner,T(note,13,Muted,false,true));
  var opts=new List<Button>();
  Action<string,Action> action=(label,run)=>{var b=Btn(label,()=>{});b.Click+=(s,e)=>{Window.GetWindow(b).Close();try{run();}catch(Exception ex){Error(ex);}};opts.Add(b);};
  if(!x.locked)action(x.pending?"Unstage":x.restore?"Stage restore":x.reset?"Stage reset":"Stage change",()=>Stage(x,x.pending?x.active:!x.active));
  if(r.adapter||r.game)action(r.game?"Choose EXE":"Choose adapter",()=>PickTarget(r.game));
  if(x.dirty)action("Forget backup",()=>{if(Ask("Forget only the saved original for "+x.label+"? The current setting stays unchanged. This cannot be undone.")){x.Remember(null);ResetView(false);}});
  switch(r.id){
   case 16:case 17:case 71:case 72:case 73:case 74:action("Graphics settings",()=>Open("ms-settings:display-advancedgraphics"));action("DirectX",()=>Open(Tool("dxdiag.exe")));break;
   case 31:case 93:action("Performance Options",()=>Open(Tool("SystemPropertiesPerformance.exe")));break;
   case 59:action("Task Manager",()=>Open(Tool("Taskmgr.exe")));break;
   case 61:action("Local security policy",()=>Open(Tool("secpol.msc")));break;
   case 68:action("Go to 013",()=>JumpRule("013"));break;
   case 75:case 76:action("Check running state",GuardInfo);action("Device security",()=>Open("windowsdefender://devicesecurity"));break;
   case 77:case 78:action("Power & Sleep",()=>Go("Power & Sleep"));action("Check sleep states",()=>Work("Checking power…",async()=>Inspect("Sleep states",new[]{await Run(Tool("powercfg.exe"),"/a")})));break;
   case 79:case 82:action("Drive & power details",StorageInfo);action("Power options",()=>Open(Tool("powercfg.cpl")));break;
   case 85:action("Data usage",()=>Open("ms-settings:datausage"));break;
   case 119:action("Go to 118",()=>JumpRule("118"));action("Taskbar",()=>Open("ms-settings:taskbar"));break;
   case 133:action("Windows Security",()=>Open("windowsdefender://threat"));break;
   case 155:action("Device security",()=>Open("windowsdefender://devicesecurity"));action("System information",()=>Open(Tool("msinfo32.exe")));break;
  }
  if(r.op=="service")action("Services",()=>Open(Tool("services.msc")));
  if(r.group==3)action("Accessibility",()=>Open("ms-settings:easeofaccess-keyboard"));
  if(!admin&&r.machine&&(!r.check||r.native))action("Open as admin",ElevateTweaks);
  Dialog(x.label,inner,Buttons(opts.ToArray()),680,495);
 }
 void JumpRule(string id){groupPick=-1;modePick=0;keyword.Text=id;filterText=id;FocusRules();}

}
