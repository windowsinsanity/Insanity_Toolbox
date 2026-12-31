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

 const string profileHeader="Insanity Toolbox v1.0 / Tweaks";
 string profileFolder{get{return Path.Combine(Data,"Presets");}}
 static string[] ToProfile(Change[] items){
  return new[]{profileHeader}.Concat(items.Where(c=>!c.rule.check&&!c.needsTarget&&c.bad==null&&!c.dirty&&(c.pending?!c.active:c.active)).Select(c=>c.rule.code)).ToArray();
 }
 static HashSet<int> ParseProfile(string[] lines){
  if(lines.Length<2||lines.Length>156||lines[0]!=profileHeader)throw new InvalidDataException("Select a v1.0 tweak preset. Use Desktop · 22 to load the earlier preference files.");
  var valid=new HashSet<int>();
  foreach(string line in lines.Skip(1)){
   int code;
   if(!Regex.IsMatch(line,@"^[0-9]{3}$")||!int.TryParse(line,out code)||code<1||code>155||catalog[code-1].check||!valid.Add(code))
     throw new InvalidDataException("Only distinct switch IDs from this version are allowed.");
  }
  return valid;
 }
 void LoadProfile(string path){
  if(new FileInfo(path).Length>8192)throw new InvalidDataException("This preset is too large.");
  var ids=ParseProfile(File.ReadAllLines(path));
  if(pendingCount>0&&!Ask("Replace this preview with the selected preset? Windows will stay unchanged."))return;
  foreach(var x in tweaks)x.pending=ids.Contains(x.rule.id)&&!x.locked&&!x.active;
  var unavailable=tweaks.Where(c=>ids.Contains(c.rule.id)&&!c.active&&c.locked).Select(c=>c.label+"   ·   "+c.Summary()).ToArray();
  elements.Clear();groupPick=-1;modePick=pendingCount>0?1:0;filterText="";keyword.Text="";FocusRules();
  Status(ids.Count+" selected   /   "+pendingCount+" pending   /   "+unavailable.Length+" unavailable");
  if(unavailable.Length>0)Inspect("Skipped preset entries",new[]{"Pick missing targets, then load the preset again.\n"}.Concat(unavailable));
 }
 void SaveProfile(bool external){
  var lines=ToProfile(tweaks);
  if(lines.Length<=1){Info("Choose one or more switches first.");return;}
  string path;
  if(external){
   var dlg=new SaveFileDialog{Filter="Insanity tweaks|*.txt",FileName="Insanity tweaks.txt",OverwritePrompt=true};
   if(dlg.ShowDialog(this)!=true)return;path=dlg.FileName;
  }else{
   var input=new TextBox{MaxLength=60};var section=Stack();Place(section,T("Name this selection of "+(lines.Length-1)+" switches.",13,Muted)).Margin=M(0,0,0,9);Place(section,input);
   string entered=null;var save=Btn("Save preset",()=>{},true);save.IsDefault=true;
   save.Click+=(s,e)=>{entered=input.Text.Trim();Window.GetWindow(save).Close();};
   Dialog("Save preset",section,Buttons(save),460,208);
   if(entered==null)return;
   if(!Regex.IsMatch(entered,@"^[\p{L}\d][\p{L}\d _\-]{0,59}$")||Regex.IsMatch(entered,@"^(CON|AUX|PRN|NUL|COM[0-9]|LPT[0-9])$",RegexOptions.IgnoreCase))throw new IOException("Use a name beginning with a letter or number, followed by letters, digits, spaces, hyphens or underscores.");
   Directory.CreateDirectory(profileFolder);path=Path.Combine(profileFolder,entered+".txt");
   if(File.Exists(path)&&!Ask("Replace the saved preset "+entered+"?"))return;
  }
  if(File.Exists(path)&&Reparse(path))throw new IOException("Select a regular file.");
  File.WriteAllLines(path,lines,Encoding.UTF8);Status("Saved "+(lines.Length-1)+" selections to "+Path.GetFileName(path));
 }
 void Profiles(){
  var list=Stack();Place(list,T("Save on switches across every category, including your preview. Loading stages those IDs only. Unlisted settings stay unchanged.",13.5,TextColor,false,true)).Margin=M(0,0,12,7);
  Place(list,T("Choose the adapter or game first for 050, 070 and 149. Individual Windows switches and checks are excluded. Review the proposed settings before applying.",12.5,Muted,false,true)).Margin=M(0,0,10,15);
  string[] files=Directory.Exists(profileFolder)?Directory.GetFiles(profileFolder,"*.txt").OrderBy(n=>n).ToArray():new string[0];
  if(files.Length==0)Place(list,T("No named presets yet.",13,accent,true));
  foreach(string f in files){
   var row=Cols(-1,0,0);Place(row,T(Path.GetFileNameWithoutExtension(f),13,TextColor,true));
   var load=Place(row,Btn("Load",()=>{}),1);load.Margin=M(5);load.Click+=(s,e)=>{Window.GetWindow(load).Close();LoadProfile(f);};
   var del=Place(row,Btn("Delete",()=>{}),2);del.Click+=(s,e)=>{Window.GetWindow(del).Close();if(Ask("Delete this named preset?\n"+Path.GetFileName(f))){File.Delete(f);Profiles();}};
   Place(list,Box(row,PanelBg,10)).Margin=M(0,0,6,7);
  }
  var local=Btn("Save as…",()=>{},true);local.Click+=(s,e)=>{Window.GetWindow(local).Close();SaveProfile(false);};
  var import=Btn("Import…",()=>{});import.Click+=(s,e)=>{Window.GetWindow(import).Close();var dlg=new OpenFileDialog{Filter="Insanity tweaks|*.txt"};if(dlg.ShowDialog(this)==true)LoadProfile(dlg.FileName);};
  var export=Btn("Export…",()=>{});export.Click+=(s,e)=>{Window.GetWindow(export).Close();SaveProfile(true);};
  Dialog("Tweak presets   /   "+files.Length+" saved",list,Buttons(local,import,export),580,396);
 }
 void PreviewRestore(){
  var restore=tweaks.Where(x=>x.restore&&!x.locked).ToArray();
  if(restore.Length==0){Info("No matching originals for this account, PC or selected targets. Choose the same network adapter or game if needed.");return;}
  if(!Ask("Preview restoring "+restore.Length+" original settings for the current account, PC and selected targets? This replaces the current preview only."))return;
  foreach(var x in tweaks)x.pending=restore.Contains(x);
  elements.Clear();groupPick=-1;modePick=1;filterText="";keyword.Text="";FocusRules();
 }
 void ReviewTuning(){
  var pending=tweaks.Where(x=>x.pending&&!x.locked).ToArray();if(pending.Length==0)return;
  var content=Stack();bool elevated=pending.Any(x=>x.rule.machine)&&!admin;
  int dangerous=pending.Count(x=>!x.restore&&new[]{"Experimental","Data loss","Service","Policy","Advanced"}.Contains(x.rule.risk));
  Place(content,T("Review the exact values below. Reset uses the Windows 11 Pro reference or clears the individual override. Toolbox saves the current values so you can undo a reset. A restart or sign-out may be required.",13,TextColor,false,true)).Margin=M(0,0,8,10);
  if(elevated)Place(content,T("PC-wide entries require an administrator session. Save a preset or remove these entries to continue here.",13,"#FFBE83",true,true)).Margin=M(0,0,8,10);
  foreach(var x in pending){
   var p=Stack();Place(p,T(x.action+"   "+x.label,14,accent,true,true));
   Place(p,T(x.rule.note,13,TextColor,false,true)).Margin=M(0,4,0,8);
   Place(p,T(x.rule.risk+"   /   "+x.scope,12,Muted,false,true));
   Place(p,T(x.Diff(),12.5,secondary,true,true)).Margin=M(0,4);
   Place(content,Box(p)).Margin=M(0,0,7,9);
  }
  var ok=Btn(elevated?"Open as admin":"Apply "+pending.Length,()=>{},true);var cancel=Btn("Back",()=>{});
  cancel.Click+=(s,e)=>Window.GetWindow(cancel).Close();
  bool confirmed=false;ok.Click+=(s,e)=>{confirmed=true;Window.GetWindow(ok).Close();};
  var bottom=Stack();if(dangerous>0&&!elevated){
   ok.IsEnabled=false;var ack=Cols(0,-1);Place(ack,Switch(false,on=>ok.IsEnabled=on));Place(ack,T("I reviewed the risks of "+dangerous+" advanced, experimental, service or policy changes.",12.5,"#FFCA96",true,true),1).Margin=M(10);Place(bottom,ack).Margin=M(0,0,0,10);
  }
  Place(bottom,Buttons(cancel,ok));Dialog("Review   /   "+pending.Length+" pending",content,bottom,740,590);
  if(!confirmed||test)return;if(elevated){ElevateTweaks();return;}
  if(!Ask("Apply these "+pending.Length+" reviewed changes now? Save open work first. This will not restart your PC."))return;
  string log=string.Join(", ",pending.Select(x=>x.action+" "+x.rule.code));
  try{ApplyRules(pending);Log("Tweak changes "+log);}
  finally{modePick=0;ResetView(false);}
  Status("Verified "+pending.Length+" changes. Sign out or restart to refresh Windows.");
 }

}
