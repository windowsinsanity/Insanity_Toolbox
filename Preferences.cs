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

 const string explorer=@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
 class Preference{
  public string category,name,key,path,description;public int yes,no,standard;public bool initial;public CheckBox control;
  public Preference(string cat,string title,string sub,string value,int on,int off,int def,string hint){category=cat;name=title;path=sub;key=value;yes=on;no=off;standard=def;description=hint;}
  public int? Current(){using(var reg=Registry.CurrentUser.OpenSubKey(path)){if(reg==null||reg.GetValue(key)==null)return null;if(reg.GetValueKind(key)!=RegistryValueKind.DWord)throw new InvalidDataException(key+" has an unexpected type.");return (int)reg.GetValue(key);}}
  public void Write(int? v){using(var reg=Registry.CurrentUser.CreateSubKey(path)){if(v.HasValue)reg.SetValue(key,v.Value,RegistryValueKind.DWord);else reg.DeleteValue(key,false);}}
 }
 static Preference[] Prefs(){
  const string personal=@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",game=@"Software\Microsoft\GameBar";
  return new[]{
   new Preference("Explorer","Show file extensions",explorer,"HideFileExt",0,1,1,"Display extensions such as .exe and .txt."),
   new Preference("Explorer","Show hidden files",explorer,"Hidden",1,2,2,"Keep protected operating system files separate."),
   new Preference("Explorer","Open Explorer to This PC",explorer,"LaunchTo",1,2,2,"Open drives and devices instead of Home."),
   new Preference("Explorer","Show the full path in the title bar",@"Software\Microsoft\Windows\CurrentVersion\Explorer\CabinetState","FullPath",1,0,0,"Show the current folder’s full location."),
   new Preference("Explorer","Show sync provider notifications",explorer,"ShowSyncProviderNotifications",1,0,1,"Control cloud provider messages in File Explorer."),
   new Preference("Explorer","Open folders in a separate process",explorer,"SeparateProcess",1,0,0,"Isolate Explorer windows from the desktop shell."),
   new Preference("Explorer","Show item checkboxes",explorer,"AutoCheckSelect",1,0,0,"Select multiple files with checkboxes."),
   new Preference("Explorer","Show icons instead of thumbnails",explorer,"IconsOnly",1,0,0,"Replace file previews with file-type icons."),
   new Preference("Explorer","Show file size in folder tips",explorer,"FolderContentsInfoTip",1,0,1,"Display size information when hovering over a folder."),
   new Preference("Taskbar","Align taskbar to the left",explorer,"TaskbarAl",0,1,1,"Move Start and pinned apps to the left."),
   new Preference("Taskbar","Show Task View",explorer,"ShowTaskViewButton",1,0,1,"Display the virtual desktop button."),
   new Preference("Taskbar","Taskbar animations",explorer,"TaskbarAnimations",1,0,1,"Animate taskbar buttons where supported."),
   new Preference("Taskbar","Show taskbar across displays",explorer,"MMTaskbarEnabled",1,0,1,"Extend the taskbar onto additional displays."),
   new Preference("Appearance","Dark app mode",personal,"AppsUseLightTheme",0,1,1,"Request dark mode in compatible Windows apps."),
   new Preference("Appearance","Dark Windows mode",personal,"SystemUsesLightTheme",0,1,1,"Use dark mode for Start and the taskbar."),
   new Preference("Appearance","Transparency effects",personal,"EnableTransparency",1,0,1,"Enable translucent surfaces where supported."),
   new Preference("Appearance","Desktop icon label shadows",explorer,"ListviewShadow",1,0,1,"Draw a shadow behind desktop icon labels."),
   new Preference("Gaming","Automatic Game Mode",game,"AutoGameModeEnabled",1,0,1,"Windows preference for recognized games."),
   new Preference("Gaming","Controller opens Game Bar",game,"UseNexusForGameBarEnabled",1,0,1,"Allow the controller button to open Game Bar."),
   new Preference("Gaming","Game capture",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","AppCaptureEnabled",1,0,1,"Allow game recording when Windows capture components are present."),
   new Preference("Gaming","Record in the background",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","HistoricalCaptureEnabled",1,0,0,"Keep recent gameplay available to save."),
   new Preference("Gaming","Include the cursor in captures",@"Software\Microsoft\Windows\CurrentVersion\GameDVR","CursorCaptureEnabled",1,0,1,"Record pointer movement in supported games.")
  };
 }
 string undo{get{return Path.Combine(Data,"desktop-undo.json");}}
 static void ApplySet(Preference[] prefs,Dictionary<string,int?> values,string backup){
  var before=prefs.Where(p=>values.ContainsKey(p.key)).ToDictionary(p=>p.key,p=>p.Current());
  if(before.Count==0)throw new InvalidOperationException("No matching changes were found.");
  if(backup!=null){Directory.CreateDirectory(Path.GetDirectoryName(backup));File.WriteAllText(backup,new JavaScriptSerializer().Serialize(before));}
  try{foreach(var item in prefs.Where(p=>values.ContainsKey(p.key)))item.Write(values[item.key]);}
  catch{foreach(var item in prefs.Where(p=>before.ContainsKey(p.key)))item.Write(before[item.key]);throw;}
 }
 void DesktopPreferences(){
  Intro("Desktop preferences","The original 22 Insanity controls. Review changes before applying.");
  Bar(Btn("‹   All 155 tweaks",()=>Go("Windows & Gaming"),true));
  var prefs=Prefs();var q=Field("","Search preferences");q.MinWidth=175;
  string group="All";var rows=new Dictionary<Preference,Border>();
  Action filter=()=>{foreach(var item in rows)item.Value.Visibility=(group=="All"||group==item.Key.category)&&(item.Key.name+" "+item.Key.description).IndexOf(q.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0?Visibility.Visible:Visibility.Collapsed;};
  var tally=T("No pending changes",12.5,Muted,true);
  Action count=()=>{int n=prefs.Count(p=>p.control.IsChecked!=p.initial);tally.Text=n+" pending across categories";};
  Bar(Hint(q,"Filter preferences"),Btn("Clear search",()=>q.Clear()),tally);q.TextChanged+=(s,e)=>filter();q.ToolTip="Filter preferences";
  var cats=Bar();foreach(string cat in new[]{"All","Explorer","Taskbar","Appearance","Gaming"}){
    var b=Place(cats,Btn(cat,()=>{group=cat;foreach(Button c in cats.Children)c.Background=B((string)c.Content==cat?"#463675":"#202534");filter();}));b.Margin=M(0,0,6,6);if(cat=="All")b.Background=B("#463675");
  }
  var reverse=Btn("Undo last apply",()=>{
    if(!File.Exists(undo))return;var before=new JavaScriptSerializer().Deserialize<Dictionary<string,int?>>(File.ReadAllText(undo));
    if(Ask("Restore the previous values for "+before.Count+" preferences?")){ApplySet(prefs,before,null);File.Delete(undo);Log("Undo desktop preferences");Go(page);Status("Restored previous preferences. Sign out to refresh.");}
  });reverse.IsEnabled=File.Exists(undo);
  Bar(Btn("Review & apply",()=>{
    var changed=prefs.Where(p=>p.control.IsEnabled&&p.initial!=p.control.IsChecked).ToArray();
    if(changed.Length==0){Status("No changes selected.");return;}
    if(!Ask("Apply these changes to your current Windows account?\n\n"+string.Join("\n",changed.Select(p=>p.name+"   →   "+(p.control.IsChecked==true?"On":"Off")))+"\n\nThis will replace the previous undo snapshot. Some changes require signing out."))return;
    ApplySet(prefs,changed.ToDictionary(p=>p.key,p=>(int?)(p.control.IsChecked==true?p.yes:p.no)),undo);
    Log("Saved desktop preferences "+string.Join(", ",changed.Select(p=>p.key)));Go(page);Status("Saved. Sign out and back in to refresh Windows.");
   },true),reverse,Btn("Save preset",()=>SaveText("Insanity preferences.txt",string.Join(Environment.NewLine,prefs.Where(p=>p.control.IsEnabled).Select(p=>p.key+"="+(p.control.IsChecked==true?"1":"0"))))),
   Btn("Load preset",()=>{var dlg=new OpenFileDialog{Filter="Insanity preference list|*.txt"};if(dlg.ShowDialog(this)!=true)return;
    foreach(var line in File.ReadLines(dlg.FileName).Take(100)){var parts=line.Split('=');if(parts.Length!=2||!(parts[1]=="0"||parts[1]=="1"))continue;var item=prefs.FirstOrDefault(p=>p.key==parts[0]);if(item!=null&&item.control.IsEnabled)item.control.IsChecked=parts[1]=="1";}count();Status("Preset loaded for review. No settings have changed.");}),Btn("Reset preview",()=>Go(page)));
  Note("Switches preview changes. Unset preferences use assumed defaults. Windows may ignore unsupported options.");
  int number=0;
  foreach(var p in prefs){bool available=true;int? read=null;try{read=p.Current();}catch{available=false;}
   p.initial=(read??p.standard)==p.yes;p.control=Switch(p.initial,on=>count());p.control.IsEnabled=available;
   rows[p]=Row((++number).ToString("00")+"    "+p.name,p.description+(available?(read==null?"   ·   Default":""):"   ·   Unavailable"),p.control,p.category=="Gaming"?0xE7FC:0xE713);
  }
  q.Text=preferenceFilter;preferenceFilter="";
  Group("More game controls");Bar(Btn("Game Mode",()=>Open("ms-settings:gaming-gamemode")),Btn("Graphics",()=>Open("ms-settings:display-advancedgraphics")),Btn("Captures",()=>Open("ms-settings:gaming-gamedvr")),Btn("Volume mixer",()=>Open("ms-settings:apps-volume")),Btn("DirectX",()=>Open(Tool("dxdiag.exe"))));
 }
 const string menuRoot=@"Software\Classes\DesktopBackground\Shell\InsanityToolbox";
 static string MenuOwner="Insanity.Toolbox.v1";
 static void ShortcutItem(string sub,string title,string path){
  using(var key=Registry.CurrentUser.CreateSubKey(menuRoot+@"\shell\"+sub)){
   key.SetValue("MUIVerb",title);key.SetValue("Icon",Q(path)+",0");using(var cmd=key.CreateSubKey("command"))cmd.SetValue("",Q(path));
  }
 }
 void MenuPage(){
  Intro("Right-click Menu","Add an optional Insanity submenu to the desktop for this user.");
  bool present=false;using(var key=Registry.CurrentUser.OpenSubKey(menuRoot)){if(key!=null){if(!MenuOwner.Equals(key.GetValue("Owner"))){Note("Another application already uses this menu key.");return;}present=true;}}
  Row("Insanity desktop menu",present?"Installed. Look under Show more options on the desktop.":"Adds Toolbox, Task Manager and custom shortcuts. Keeps your standard Windows menu.",Btn(present?"Remove":"Add menu",()=>{
   if(!Ask(present?"Remove the Insanity menu and all its shortcut entries? Files stay in place.":"Add the Insanity submenu for this user? Keep this app folder in place for the shortcut to work."))return;
   if(present)Registry.CurrentUser.DeleteSubKeyTree(menuRoot);else{
    using(var key=Registry.CurrentUser.CreateSubKey(menuRoot)){key.SetValue("Owner",MenuOwner);key.SetValue("MUIVerb","Insanity");key.SetValue("Icon",Q(FileAt("Insanity Toolbox.exe"))+",0");key.SetValue("SubCommands","");}
    ShortcutItem("01Toolbox","Insanity Toolbox",FileAt("Insanity Toolbox.exe"));ShortcutItem("02TaskManager","Task Manager",Tool("taskmgr.exe"));
   }Log("Desktop menu "+(present?"removed":"added"));Go(page);
  },true),0xE8AB);
  if(!present){Note("You can add local applications after enabling the submenu. No shell replacement is needed.");return;}
  Bar(Btn("Add application",()=>{var d=new OpenFileDialog{Filter="Windows application|*.exe"};if(d.ShowDialog(this)!=true)return;
   if(d.FileName.StartsWith(@"\\")||d.FileName.Contains("%"))throw new IOException("Choose a local executable without percent signs in the path.");
   if(Ask("Add this application to the desktop submenu?\n"+d.FileName)){ShortcutItem("App"+Guid.NewGuid().ToString("N"),Path.GetFileNameWithoutExtension(d.FileName),d.FileName);Go(page);}
  },true));
  using(var subs=Registry.CurrentUser.OpenSubKey(menuRoot+@"\shell"))if(subs!=null)foreach(var name in subs.GetSubKeyNames()){
   using(var k=subs.OpenSubKey(name))Row(Val(k.GetValue("MUIVerb")),Val(k.GetValue("Icon")),name.StartsWith("App")?Btn("Remove",()=>{if(Ask("Remove this shortcut?")){Registry.CurrentUser.DeleteSubKeyTree(menuRoot+@"\shell\"+name);Go(page);}}):null,0xE71D);
  }
 }

}
