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

 void VerifyTweaks(List<string> list){
  Expect(test,"Test mode required");
  Expect(catalog.Select(r=>r.id).SequenceEqual(Enumerable.Range(1,155)),"Missing or duplicated IDs");
  Expect(catalog.Select(r=>r.group).Distinct().Count()==19&&catalog[72].group==2,"Category mismatch");
  Expect(catalog.Select(r=>r.path+"\\"+r.keys).Distinct(StringComparer.OrdinalIgnoreCase).Count()==155,"Duplicate target");
  Expect(tweaks.Count(x=>x.rule.check)==17,"Check controls");
  Expect(tweaks.Count(x=>x.needsTarget)==3,"Target guards");
  Expect(tweaks.Where(x=>x.bad!=null).All(x=>x.locked),"Unsupported state must be locked");
  list.Add("Live read-only probe   "+tweaks.Count(x=>x.active)+" already set / "+tweaks.Count(x=>x.bad!=null)+" unavailable / "+tweaks.Count(x=>!x.locked)+" selectable");
  foreach(var c in tweaks.Where(x=>x.bad!=null))list.Add(c.rule.code+" "+c.bad);
  Expect(tweaks[69].needsTarget,"Game choice required on startup");
  var rows=catalog.Where(r=>!r.check).Select(r=>{
   var item=new Change(r,r.game?@"C:\Test Game\Play.exe":r.adapter?"{33043fab-f3b6-49a8-9680-36163c71ee09}":null);
   item.now=new string[item.keys.Length];switch(r.op){
    case "prompt":item.now[0]="510";break;
    case "unhide":item.now[0]="3";break;
    case "layer":item.now[0]="~ HIGHDPIAWARE";break;
    case "swap":item.now[0]="Keep=1;SwapEffectUpgradeEnable=0;Test=0;";break;
    case "service":item.now[0]=r.id==154?"delayed-auto":"3";break;
   }
   item.Assess();item.pending=true;return item;
  }).ToArray();
  Expect(rows.Length==138&&rows.All(x=>!x.locked&&x.next.Length==x.keys.Length),"Valid writable state");
  foreach(var x in rows){
   if(!x.rule.text)foreach(var n in x.goal)uint.Parse(n);
   Expect(Same(x.Goal(x.next),x.next),"Repeat switch "+x.rule.code);
  }
  Expect(rows.First(x=>x.rule.id==69).next[0]=="Keep=1;SwapEffectUpgradeEnable=1;Test=0;","Preserve unrelated DirectX flags");
  Expect(rows.First(x=>x.rule.id==70).next[0]=="~ HIGHDPIAWARE DISABLEDXMAXIMIZEDWINDOWEDMODE","Preserve game flags");
  Expect(rows.First(x=>x.rule.id==22).next[0]=="498","Sticky Keys mask");
  Expect(rows.First(x=>x.rule.id==79).next[0]=="2","Processor mask");
  Expect(rows.First(x=>x.rule.id==50).next.Length==2&&!Change.IsGame(@"\\network\share\game.exe")&&!Change.IsGame(@"C:\Demo.cmd"),"Target validation");
  var working=rows.ToDictionary(x=>x.token,x=>x.now);
  var backups=rows.ToDictionary(x=>x.token,x=>(string[])null);
  var codec=new JavaScriptSerializer();
  Action<Change,string[]> saver=(x,v)=>backups[x.token]=v==null?null:codec.Deserialize<string[]>(codec.Serialize(v));
  Action<Change,string[]> writer=(x,v)=>working[x.token]=v;
  Func<Change,string[]> read=x=>working[x.token],saved=x=>backups[x.token];
  bool failed=false;
  try{
   CommitChanges(rows,read,saved,saver,(x,v)=>{writer(x,v);if(x.rule.id==149&&Same(v,x.next))throw new IOException("Simulated failure");});
  }catch(IOException){failed=true;}
  Expect(failed&&rows.All(x=>Same(read(x),x.now)&&saved(x)==null),"Transactional rollback");
  CommitChanges(rows,read,saved,saver,writer);
  var undoable=rows.Select(x=>{var back=new Change(x.rule,x.subject){now=read(x),original=saved(x)};back.Assess();return back;}).ToArray();
  Expect(undoable.All(x=>x.active&&x.restore&&!x.locked),"Original values captured");
  CommitChanges(undoable,read,saved,saver,writer);
  Expect(rows.All(x=>Same(read(x),x.now)&&saved(x)==null),"Exact restoration");

  var resetCases=new Dictionary<int,string[]>{
   {1,new[]{"10"}},{4,new[]{"2"}},{5,new[]{"Medium"}},{15,new[]{"0"}},
   {22,new[]{"510"}},{50,new string[2]},{69,new[]{"Keep=1;Test=0;"}},
   {70,new[]{"~ HIGHDPIAWARE"}},{71,new string[1]},{79,new[]{"3"}},{154,new[]{"delayed-auto"}}
  };
  var preconfigured=rows.Where(x=>resetCases.ContainsKey(x.rule.id)).Select(x=>{
   var current=new Change(x.rule,x.subject){now=x.next};current.Assess();
   working[current.token]=current.now;return current;
  }).ToArray();
  Expect(preconfigured.All(x=>x.active&&x.reset&&!x.locked&&Same(x.goal,resetCases[x.rule.id])),"Preconfigured tweaks can be reset");
  CommitChanges(preconfigured,read,saved,saver,writer);
  var undoResets=preconfigured.Select(x=>{
   var current=new Change(x.rule,x.subject){now=read(x),original=saved(x)};current.Assess();return current;
  }).ToArray();
  Expect(undoResets.All(x=>!x.active&&x.restore&&!x.dirty&&!x.locked),"Resets preserve exact original values");
  CommitChanges(undoResets,read,saved,saver,writer);
  Expect(preconfigured.All(x=>Same(read(x),x.now)&&saved(x)==null),"Undo resets exactly");
  var stock=new Change(catalog[2],null){now=new[]{"8"}};stock.Assess();
  Expect(stock.alreadyDefault&&!stock.active&&stock.locked&&stock.Summary()=="Windows default","Stock GPU value is not an active tweak");

  Expect(ParseProfile(ToProfile(rows)).Count==138,"Preset round trip");
  foreach(string val in new[]{"000","invalid","HKCU\\Evil","155","075","156","017","133","001,002"}){
   bool invalid=false;try{ParseProfile(new[]{profileHeader,val});}catch(InvalidDataException){invalid=true;}Expect(invalid,"Rejected preset ID "+val);
  }
  var previewItem=tweaks.FirstOrDefault(x=>!x.locked);
  if(previewItem!=null){
   Stage(previewItem,!previewItem.active);Expect(pendingCount==1,"Pending toggle");
   ReviewTuning();Expect(pendingCount==1,"No automatic apply");
   modePick=1;FocusRules();
   Expect(cards.Children.Count==1,"Show staged changes");Stage(previewItem,previewItem.active);Expect(pendingCount==0,"Undo preview");
  }
  ClearFilter();Expect(cards.Children.Count==155,"Visible count");
  modePick=5;FocusRules();Expect(cards.Children.Count==13,"Check-only count");
  modePick=12;FocusRules();Expect(cards.Children.Count==4&&tweaks.Where(VisibleRule).All(x=>x.rule.native&&x.rule.check),"Individual switches");
  modePick=13;FocusRules();Expect(cards.Children.Count==17,"Entries outside presets");
  ClearFilter();Expect(StateCounts().Length==14&&modePick==0,"State filter counts");
  var conflict=new Change(catalog[33],null){now=new[]{"1"},original=new[]{"1"}};conflict.Assess();Expect(conflict.dirty&&conflict.locked,"External changes are protected");
  foreach(var x in tweaks.Where(c=>c.rule.check))InspectRule(x);
  var protectedIds=new[]{17,61,73,75,76,133,155};Expect(protectedIds.All(id=>catalog[id-1].check),"Sensitive IDs excluded");
  var testNic=NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(a=>a.NetworkInterfaceType!=NetworkInterfaceType.Loopback&&a.OperationalStatus==OperationalStatus.Up);
  if(testNic!=null){
   SetTarget(false,testNic.Id,testNic.Name);
   Expect(!tweaks[49].needsTarget&&!tweaks[148].needsTarget&&tweaks[49].path==tweaks[148].path,"Per-adapter target");
   list.Add("Adapter targets   "+tweaks[49].Summary()+" / "+tweaks[148].Summary());
  }
  SetTarget(true,FileAt("Insanity Toolbox.exe"),"Test");Expect(!tweaks[69].needsTarget&&tweaks[69].keys[0]==FileAt("Insanity Toolbox.exe"),"Game target path");
  chosenGame="";chosenNic="";nicLabel="";ReadRules();elements.Clear();
  for(int i=0;i<19;i++){
   groupPick=i;Expect(tweaks.Count(VisibleRule)==catalog.Count(r=>r.group==i),"Group "+i);
  }
  JumpRule("070");Expect(cards.Children.Count==1&&tweaks[69].needsTarget,"Target EXE");
  JumpRule("155");Expect(cards.Children.Count==1&&tweaks[154].locked,"Security readonly");
  ClearFilter();
  list.Add("PASS   155 distinct topics / 19 groups / 138 in-memory apply and restore tests / rollback / preset validation / 4 individual controls / 13 checks");
 }

}
