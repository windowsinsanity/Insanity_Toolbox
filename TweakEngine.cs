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

 const string savedRules=@"SOFTWARE\Insanity Toolbox\Tweak originals";
 static readonly string[] svcNames={"SysMain","DiagTrack","dmwappushservice","WerSvc","MapsBroker"};
 // Nonempty values from Windows 11 Pro 26300.9457 (SOFTWARE, SYSTEM and Default user).
 // An omitted registry value is unconfigured in that reference image.
 static readonly Dictionary<int,string> referenceOffValues=new Dictionary<int,string>{
  {1,"10"},{2,"20"},{3,"8"},{4,"2"},{5,"Medium"},{6,"Normal"},{7,"2"},
  {18,"1"},{19,"6"},{20,"10"},{21,"10"},{25,"400"},{30,"5000"},{34,"1"},
  {41,"1"},{44,"1"},{45,"0"},{47,"1"},{48,"2"},{53,"0"},{54,"10000"},
  {55,"False"},{60,"0"},{83,"0"},{86,"1"},{87,"31"},{89,"0"},{88,"200000"},
  {91,"100"},{94,"1"},{102,"1"},{110,"1"},{112,"1"},{113,"1"},{114,"1"},
  {143,"499"},{144,"500"},{145,"2000"},{146,"2001"},
  {150,"2"},{151,"2"},{152,"3"},{153,"3"},{154,"delayed-auto"}
 };
 const string fullscreenLayer="DISABLEDXMAXIMIZEDWINDOWEDMODE";
 static readonly Regex fullscreenFlag=new Regex(@"(^|\s)"+fullscreenLayer+@"(?=\s|$)",RegexOptions.IgnoreCase);
 static readonly Regex swapFlag=new Regex(@"(^|;)\s*SwapEffectUpgradeEnable\s*=[^;]*",RegexOptions.IgnoreCase);

 class Change {
  public NativeState live; public Task<NativeState> reading; public Rule rule;public string path,subject,token,bad;public string[] keys,now,next,off,original;
  public bool active,dirty,pending,needsTarget,alreadyDefault;
  public bool restore{get{return original!=null;}}
  public bool locked{get{return needsTarget||bad!=null||rule.check||dirty||alreadyDefault;}}
  public bool reset{get{return active&&!restore;}}
  public string label{get{return rule.code+"   "+rule.title;}}
  public string scope{get{return (rule.machine?"HKLM":"HKCU")+"\\"+path;}}
  public RegistryKey hive{get{return rule.machine?Registry.LocalMachine:Registry.CurrentUser;}}
  public string[] goal{get{return restore?original:active?off:next;}}
  public string action{get{return restore?"Restore original":reset?"Reset tweak":"Apply tweak";}}
  public string Summary(){
   if(needsTarget)return rule.game?"Choose a game":"Choose an adapter";
   if(rule.native)return live==null?"Checking Windows…":live.Label;
   if(bad!=null)return bad;
   if(rule.check)return "Check only";
   if(dirty)return "Changed outside this toolbox";
   if(pending)return restore?"Restore pending":reset?"Reset pending":"Change pending";
   if(restore)return "Saved original";
   if(alreadyDefault)return "Windows default";
   if(active)return "On · can reset";
   return now.All(x=>x==null)?"Not configured":"Ready";
  }
  public Change(Rule r,string target){
   rule=r;path=r.path;keys=r.keys.Split(',');subject=target??"";token=r.code;
   if(r.adapter||r.game){
    needsTarget=subject=="";
    if(!needsTarget){
     if(r.game){if(!IsGame(subject))throw new InvalidDataException("Choose a local .exe file.");keys=new[]{subject};}
     else{Guid id;if(!Guid.TryParse(subject,out id))throw new InvalidDataException("Invalid adapter.");subject=id.ToString("B");path+="\\"+subject;}
     token+=" "+subject;
    }
   }
  }
  public static bool IsGame(string p){return p!=null&&Regex.IsMatch(p,@"^[a-zA-Z]:\\[^:*?""<>|]+\.exe$",RegexOptions.IgnoreCase)&&p.Length<=512&&!p.Contains(@"\..\");}
  public string[] Goal(string[] from){
   string value=from[0];uint bits;
   switch(rule.op){
    case "?":return null;
    case "pair":return new[]{"1","1"};
    case "prompt":
     if(!uint.TryParse(value,out bits))throw new InvalidDataException("No accessibility flags available");
     return new[]{(bits&~12u).ToString()};
    case "unhide":
     if(!uint.TryParse(value,out bits))throw new InvalidDataException("No core-parking attribute");
     return new[]{(bits&~1u).ToString()};
    case "layer":
     if(fullscreenFlag.IsMatch(value??""))return new[]{value};
     return new[]{(string.IsNullOrWhiteSpace(value)?"~":value.TrimEnd())+" "+fullscreenLayer};
    case "swap":
     const string flag="SwapEffectUpgradeEnable=1";
     if(swapFlag.IsMatch(value??""))return new[]{swapFlag.Replace(value,"$1"+flag)};
     return new[]{(value??"")+(string.IsNullOrEmpty(value)||value.EndsWith(";")?"":";")+flag+";"};
    case "service":
     if(value=="delayed-auto")return new[]{"4"};
     if(value!="2"&&value!="3"&&value!="4")throw new InvalidDataException("Service unavailable");
     return new[]{"4"};
    default:return new[]{rule.text?rule.op.Substring(1):uint.Parse(rule.op).ToString()};
   }
  }
  string[] ResetValue(string[] from){
   string value=from[0];
   switch(rule.op){
    case "prompt":return new[]{(uint.Parse(value)|12u).ToString()};
    case "unhide":return new[]{(uint.Parse(value)|1u).ToString()};
    case "layer":
     string layers=fullscreenFlag.Replace(value??"", "").Trim();
     return new[]{layers==""||layers=="~"?null:layers};
    case "swap":
     string flags=string.Join(";",(value??"").Split(';').Where(part=>!swapFlag.IsMatch(part)));
     return new[]{string.IsNullOrWhiteSpace(flags.Trim(';'))?null:flags};
    case "pair":return new string[2];
    default:
     string reference;
     // Explicitly turn Game Mode off. An absent preference can leave it on.
     if(rule.id==15)return new[]{"0"};
     referenceOffValues.TryGetValue(rule.id,out reference);
     return new[]{reference};
   }
  }
  public void Assess(){
   if(rule.check)return;
   next=Goal(now);off=ResetValue(now);
   alreadyDefault=original==null&&Same(now,next)&&Same(now,off);
   active=Same(now,next)&&!alreadyDefault;
   if(original!=null){
    if(original.Length!=keys.Length||original.Any(s=>s!=null&&s.Length>8192))throw new InvalidDataException("Invalid backup");
    var originalOn=Goal(original);
    dirty=!Same(now,Same(original,originalOn)?ResetValue(original):originalOn);
   }
  }
  public string[] Values(){
   using(var key=hive.OpenSubKey(path)){
    if(key==null&&(rule.adapter||rule.op=="service"||rule.id==79))throw new InvalidDataException("Component not present");
    if(rule.id==135)using(var msmq=hive.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\MSMQ"))if(msmq==null)throw new InvalidDataException("MSMQ not installed");
    return keys.Select(k=>{
     object v=key==null?null:key.GetValue(k,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
     if(v==null)return null;
     if(rule.check){
      if(v is byte[])return BitConverter.ToString((byte[])v);
      if(v is int)return unchecked((uint)(int)v).ToString();
      return Convert.ToString(v);
     }
     if(key.GetValueKind(k)!=(rule.text?RegistryValueKind.String:RegistryValueKind.DWord))throw new InvalidDataException("Unexpected value type");
     if(rule.op=="service"&&(int)v==2&&Convert.ToInt32(key.GetValue("DelayedAutoStart",0))==1)return "delayed-auto";
     if(rule.text){
      if(((string)v).Length>8192)throw new InvalidDataException("Value too long to back up");
      return (string)v;
     }
     return unchecked((uint)(int)v).ToString();
    }).ToArray();
   }
  }
  public string[] Backup(){
   using(var key=hive.OpenSubKey(savedRules)){
    object v=key==null?null:key.GetValue(token,null,RegistryValueOptions.DoNotExpandEnvironmentNames);if(v==null)return null;
    if(!(v is string)||((string)v).Length>65536)throw new InvalidDataException("Unreadable backup");
    var saved=new JavaScriptSerializer().Deserialize<string[]>((string)v);
    if(saved==null||saved.Length!=keys.Length)throw new InvalidDataException("Invalid backup");return saved;
   }
  }
  public void Load(){
   if(needsTarget||rule.native)return;
   try{now=Values();if(!rule.check)original=Backup();Assess();}
   catch(Exception ex){bad=Cut(ex.Message,60);}
  }
  public string ValuesText(string[] values){
   if(values==null)return "Unavailable";
   return string.Join("\n",keys.Select((s,i)=>s+"    =    "+(values[i]??"(absent)")));
  }
  public string Diff(){
   return string.Join("\n",keys.Select((s,i)=>s+"    "+(now[i]??"(absent)")+"    →    "+(goal[i]??"(remove value)")));
  }
  public void Remember(string[] data){
   if(test||rule.check||rule.machine&&!admin)throw new InvalidOperationException("Cannot save this backup.");
   using(var key=hive.CreateSubKey(savedRules)){
    if(data==null)key.DeleteValue(token,false);
    else key.SetValue(token,new JavaScriptSerializer().Serialize(data),RegistryValueKind.String);
    key.Flush();
   }
  }
  void Service(string desired){
   string name=svcNames[rule.id-150];
   if(!path.EndsWith("\\"+name)||!(new[]{"2","3","4","delayed-auto"}).Contains(desired))throw new InvalidDataException("Unexpected service request");
   string mode=desired=="4"?"disabled":desired=="3"?"demand":"auto";
   if(desired=="delayed-auto")mode="delayed-auto";
   var info=new ProcessStartInfo(Tool("sc.exe"),"config "+name+" start= "+mode){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=SystemDir,RedirectStandardOutput=true};
   using(var proc=Process.Start(info)){
    string result=proc.StandardOutput.ReadToEnd();proc.WaitForExit();
    if(proc.ExitCode!=0)throw new IOException(name+"  "+result);
   }
  }
  public void Write(string[] data){
   if(test||rule.check||rule.machine&&!admin||needsTarget)throw new InvalidOperationException("Write blocked.");
   if(rule.op=="service"){Service(data[0]);return;}
   using(var key=hive.CreateSubKey(path)){
    for(int i=0;i<keys.Length;i++){
     if(data[i]==null)key.DeleteValue(keys[i],false);
     else if(rule.text)key.SetValue(keys[i],data[i],RegistryValueKind.String);
     else key.SetValue(keys[i],unchecked((int)uint.Parse(data[i])),RegistryValueKind.DWord);
    }
   }
  }
 }
 static bool Same(string[] a,string[] b){return a==null?b==null:b!=null&&a.SequenceEqual(b);}
 static void CommitChanges(Change[] items,Func<Change,string[]> readValues,Func<Change,string[]> readBackup,Action<Change,string[]> save,Action<Change,string[]> write){
  if(items.Length==0||items.Select(c=>c.token).Distinct().Count()!=items.Length)throw new InvalidOperationException("Choose distinct tweaks.");
  var applied=new Stack<Change>();Change current=null;
  try{
   foreach(var item in items){
    current=item;
    if(item.locked||!Same(item.now,readValues(item))||!Same(item.original,readBackup(item)))throw new InvalidOperationException("State changed. Refresh and review again.");
    applied.Push(item);
    if(!item.restore){
     save(item,item.now);
     if(!Same(item.now,readBackup(item)))throw new IOException("The original could not be verified.");
    }
    write(item,item.goal);
    if(!Same(item.goal,readValues(item)))throw new IOException("Windows did not retain the requested value.");
    if(item.restore){save(item,null);if(readBackup(item)!=null)throw new IOException("Could not clear the backup.");}
   }
  }catch(Exception ex){
   var failed=new List<string>();
   foreach(var item in applied){
    try{
     if(!Same(item.now,readValues(item)))write(item,item.now);
     if(!Same(item.now,readValues(item)))throw new IOException();
     save(item,item.original);
    }catch{failed.Add(item.rule.code);}
   }
   throw new IOException((current==null?"":current.label+"\n")+ex.Message+"\n"+(failed.Count>0?"Check these entries manually. Rollback was incomplete for "+string.Join(", ",failed):"No changes retained from this request."),ex);
  }
 }
 static void ApplyRules(Change[] changes){
  if(test||changes.Any(c=>c.rule.machine&&!admin))throw new InvalidOperationException("Open an administrator session before reviewing machine settings.");
  using(var guard=new Mutex(false,@"Local\InsanityToolboxTweaksV1")){
   bool entered=false;
   try{
    try{entered=guard.WaitOne(0);}catch(AbandonedMutexException){entered=true;}
    if(!entered)throw new IOException("Another toolbox is applying changes.");
    CommitChanges(changes,c=>c.Values(),c=>c.Backup(),(c,d)=>c.Remember(d),(c,d)=>c.Write(d));
   }finally{if(entered)guard.ReleaseMutex();}
  }
 }

}
