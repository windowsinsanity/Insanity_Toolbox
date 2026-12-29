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

 Change[] tweaks;
 string chosenNic="",nicLabel="",chosenGame="";
 int groupPick=-1,modePick=0;
 string filterText="";
 TextBox keyword;
 ScrollViewer ruleScroll;
 Grid tuneView;
 StackPanel cards;
 TextBlock matches,summary;
 Button catBtn,modeBtn,reviewBtn;
 Dictionary<Change,Border> elements;
 static readonly string[] modes={"All states","Pending","On now","Can restore","Available","Check only","My account","This PC","Experimental","Pick a target","Unavailable","Changed outside","Windows switches","Outside presets"};
 void ReadRules(){
  tweaks=catalog.Select(r=>{
    var x=new Change(r,r.game?chosenGame:r.adapter?chosenNic:null);x.Load();return x;
  }).ToArray();
 }
 bool VisibleRule(Change x){
  if(groupPick>=0&&x.rule.group!=groupPick||!x.rule.Match(filterText))return false;
  switch(modePick){
   case 1:return x.pending;
   case 2:return x.active||x.live!=null&&x.live.on;
   case 3:return x.restore&&!x.locked;
   case 4:return !x.locked||x.live!=null&&x.live.canChange;
   case 5:return x.rule.check&&!x.rule.native;
   case 6:return !x.rule.machine;
   case 7:return x.rule.machine;
   case 8:return x.rule.risk=="Experimental";
   case 9:return x.needsTarget;
   case 10:return x.bad!=null||x.live!=null&&!x.live.canChange;
   case 11:return x.dirty;
   case 12:return x.rule.native;
   case 13:return x.rule.check;
  }return true;
 }
 int pendingCount{get{return tweaks.Count(x=>x.pending);}}
 void Recount(){
  int n=pendingCount;reviewBtn.Content=n==0?"Review & apply":"Review  ·  "+n;reviewBtn.IsEnabled=n>0;
  matches.Text=tweaks.Count(VisibleRule)+" of 155";
  matches.ToolTip="138 staged switches, 4 individual Windows switches and 13 checks.";
  summary.Text=tweaks.Count(x=>!x.locked||x.live!=null&&x.live.canChange)+" available   ·   "+tweaks.Count(x=>x.active||x.live!=null&&x.live.on)+" on   ·   "+tweaks.Count(x=>x.needsTarget)+" need a target   ·   "+tweaks.Count(x=>x.bad!=null||x.live!=null&&!x.live.canChange)+" unavailable   ·   "+n+" pending";
  summary.ToolTip=summary.Text+"\nOn shows a matching value or enabled Windows control. Effects depend on Windows and device support.";
 }
 void FocusRules(bool top=true){
  catBtn.Content=T((groupPick<0?"All categories":((char)('A'+groupPick))+"  ·  "+groupNames[groupPick])+"   ▾",12,TextColor,true);
  catBtn.ToolTip=groupPick<0?"Choose a category":groupNames[groupPick];
  modeBtn.Content=T(modes[modePick]+"   ▾",12,TextColor,true);
  DrawRules(top);
 }
 void DrawRules(bool top){
  var visible=tweaks.Where(VisibleRule).ToArray();
  cards.Children.Clear();
  foreach(var x in visible){
   Border card;if(!elements.TryGetValue(x,out card))elements[x]=card=DrawRule(x);
   Place(cards,card);
  }
  if(visible.Length==0){
   var p=Stack();Place(p,T("No matching tweaks",16,TextColor,true));
   Place(p,T("Try another number or clear the category and state filters.",13,Muted)).Margin=M(0,5,0,15);
   Place(p,Btn("Clear filters",ClearFilter)).HorizontalAlignment=HorizontalAlignment.Left;Place(cards,Box(p));
  }
  Recount();if(top)ruleScroll.ScrollToTop();
 }
 string[] StateCounts(){
  int prev=modePick;
  try{return modes.Select((n,i)=>{modePick=i;return n+"     /     "+tweaks.Count(VisibleRule);}).ToArray();}
  finally{modePick=prev;}
 }
 void ClearFilter(){groupPick=-1;modePick=0;keyword.Text="";filterText="";FocusRules();}
 void Stage(Change item,bool value){
  if(item.locked)return;item.pending=value!=item.active;
  elements.Remove(item);
  if(!VisibleRule(item)){DrawRules(false);return;}
  int pos=Array.IndexOf(tweaks.Where(VisibleRule).ToArray(),item);
  if(pos<0||pos>=cards.Children.Count){DrawRules(false);return;}
  cards.Children.RemoveAt(pos);cards.Children.Insert(pos,elements[item]=DrawRule(item));Recount();
 }
 Border DrawRule(Change x){
  var r=x.rule;var full=Cols(50,-1,0);var id=Place(full,Box(T(r.code,12,accent,true),"#24233C",7,7,null));id.HorizontalAlignment=HorizontalAlignment.Left;id.VerticalAlignment=VerticalAlignment.Top;
  var p=Place(full,Stack(),1);p.Margin=M(0,0,13);
  var titleButton=Place(p,Btn(r.title,()=>InspectRule(x)));titleButton.Background=Brushes.Transparent;titleButton.Padding=M(0);titleButton.HorizontalContentAlignment=HorizontalAlignment.Left;
  titleButton.Content=T(r.title,14,TextColor,true,true);titleButton.ToolTip="Show current values and scope";
  Place(p,T(r.category+"   /   "+(r.machine?"PC":"User")+"   /   "+r.risk,11.8,r.risk=="Data loss"?"#FFAA8D":Muted)).Margin=M(0,3);
  Place(p,T(r.note,12.5,"#C2C9DB",false,true)).Margin=M(0,5,0,6);
  var foot=Place(p,Cols(0,-1));var det=Place(foot,Btn("Details  ›",()=>InspectRule(x)));
  det.FontSize=12;det.Padding=M(0,2,10,2);det.Background=Brushes.Transparent;det.Foreground=B(accent);
  var state=Place(foot,T(x.Summary(),11.8,x.pending?secondary:x.dirty||x.bad!=null?"#FFBB83":x.active?Green:Muted),1);state.ToolTip=x.Summary();
  FrameworkElement right;
  if(x.needsTarget)right=Btn(r.game?"Choose EXE":"Adapter",()=>PickTarget(r.game));
  else if(r.native)right=SystemSwitch(x,state);
  else if(r.id==68||r.id==119)right=Btn(r.id==68?"Go to 013":"Go to 118",()=>JumpRule(r.id==68?"013":"118"));
  else if(r.check)right=Btn("Check",()=>InspectRule(x));
  else if(x.bad!=null||x.dirty)right=Btn("Inspect",()=>InspectRule(x));
  else{var sw=Switch(x.pending?!x.active:x.active,on=>Stage(x,on));sw.IsEnabled=!x.locked;sw.ToolTip=x.Summary();right=sw;}
  AutomationProperties.SetName(right,x.label);Place(full,right,2);right.VerticalAlignment=VerticalAlignment.Top;right.Margin=M(0,1);
  var box=Box(full,x.pending?"#1B2034":PanelBg,14,11,x.pending?accent:Line);box.Margin=M(0,0,8,8);return box;
 }
 void Choices(string heading,IEnumerable<string> labels,Action<int> selected,int initial=-1){
  var stack=Stack();int i=0;
  foreach(string label in labels){
   int index=i++;var b=Place(stack,Btn((initial==index?"✓    ":"      ")+label,()=>{}));b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Margin=M(0,0,0,5);
   b.Background=initial==index?B("#373055"):B(PanelBg);if(initial==index)b.Foreground=B(accent);
   b.Click+=(s,e)=>{Window.GetWindow(b).Close();selected(index);};
  }
  Dialog(heading,stack,null,480,Math.Min(670,88+i*43));
 }
 Window Dialog(string head,FrameworkElement inner,FrameworkElement footer=null,double width=700,double height=490){
  var win=new Window{Owner=this,Title=head,WindowStyle=WindowStyle.None,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=B(Base),Width=Math.Min(width,ActualWidth-14),Height=Math.Min(height,ActualHeight-18),MinHeight=180,MinWidth=340};
  System.Windows.Shell.WindowChrome.SetWindowChrome(win,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0)});
  var box=Rows(48,-1,0);var h=Place(box,Cols(-1,0));h.Background=B(Side);
  Place(h,T(head,15,TextColor,true)).Margin=M(17);Place(h,Glyph(0xE8BB,"Dismiss",win.Close),1);
  h.MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
  Place(box,new ScrollViewer{Content=inner,Margin=M(15,12,8,10),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},0,1);
  if(footer!=null)Place(box,footer,0,2).Margin=M(15,0,10,13);
  win.Content=Box(box,Base,1,0,Line);win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape)win.Close();};
  if(!test)win.ShowDialog();return win;
 }
 static WrapPanel Buttons(params Button[] options){
  var list=new WrapPanel();foreach(var b in options){Place(list,b);b.Margin=M(0,0,7,5);b.Padding=M(11,7,11,7);}return list;
 }
 void ResetView(bool confirm){
  if(confirm&&pendingCount>0&&!Ask("Discard "+pendingCount+" pending changes and reload current values?"))return;
  ReadRules();elements.Clear();FocusRules();Status("Refreshed tweak states.");
 }
 void Preferences(){
  var q=preferenceFilter;preferenceFilter="";
  if(q!=""&&!catalog.Any(r=>r.Match(q))&&Prefs().Any(p=>(p.name+" "+p.description).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)){preferenceFilter=q;DesktopPreferences();return;}
  Intro("Windows & Game Tweaks","155 entries   /   138 staged switches   /   4 Windows switches   /   13 checks");
  ReadRules();elements=new Dictionary<Change,Border>();groupPick=-1;modePick=0;filterText=q;
  body.Margin=M(26,0,15,0);scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Disabled;
  tuneView=Add(Rows(0,0,0,-1),0);
  tuneView.SetBinding(FrameworkElement.HeightProperty,new System.Windows.Data.Binding("ActualHeight"){Source=scroll});
  var top=Place(tuneView,Cols(-1,204,168,38));top.Margin=M(0,0,8,9);
  keyword=Field(q,"Search tweaks");keyword.MaxLength=120;
  Place(top,Hint(keyword,"Search by number, name or registry value")).Margin=M(0,0,8);
  catBtn=Place(top,Btn("All categories",()=>Choices("Categories",new[]{"All categories     /     155"}.Concat(groupNames.Select((n,i)=>((char)(65+i))+"   "+n+"     /     "+catalog.Count(r=>r.group==i))),i=>{groupPick=i-1;FocusRules();},groupPick+1)),1);
  catBtn.Margin=M(0,0,7);catBtn.Padding=M(9,8,9,8);catBtn.FontSize=12.2;
  modeBtn=Place(top,Btn("All states",()=>Choices("Filter by state",StateCounts(),i=>{modePick=i;FocusRules();},modePick)),2);
  Place(top,Glyph(0xE894,"Clear all filters",ClearFilter),3);
  reviewBtn=Btn("Review & apply",ReviewTuning,true);
  var tools=Buttons(reviewBtn,Btn("Presets",Profiles),Btn("Targets",Targets),Btn("Restore",PreviewRestore),Btn("Reset preview",()=>ResetView(true)),
    Btn("Desktop · 22",()=>{if(pendingCount>0&&!Ask("Leave these pending changes and open the original desktop preferences?"))return;body.Children.Clear();body.Margin=M(26,0,23,10);scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;DesktopPreferences();}));
  if(!admin){var raise=Place(tools,Btn("Admin",ElevateTweaks));raise.ToolTip="Restart Toolbox as administrator for machine settings";raise.Padding=M(11,7,11,7);}
  Place(tuneView,tools,0,1);
  var counts=Place(tuneView,Cols(0,-1,0),0,2);counts.Margin=M(0,4,9,10);
  matches=Place(counts,T("",12,accent,true));summary=Place(counts,T("",12,Muted),1);summary.Margin=M(14);
  var refresher=Place(counts,Btn("Refresh states",()=>ResetView(true)),2);refresher.Background=Brushes.Transparent;refresher.FontSize=12;refresher.Padding=M(6,1,6,1);
  cards=new StackPanel();ruleScroll=Place(tuneView,new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},0,3);
  keyword.TextChanged+=(s,e)=>{filterText=keyword.Text.Trim();DrawRules(true);};
  FocusRules();
  foreach(var x in tweaks.Where(c=>c.rule.native&&c.reading==null))LoadNative(x,()=>{if(tweaks!=null&&tweaks.Contains(x))DrawRules(false);});
 }
 void ElevateTweaks(){
  if(test)return;
  if(activeJobs>0){Info("Wait for the current task to complete before restarting Toolbox.");return;}
  if(Ask("Restart Toolbox as administrator?\n\nPending tweak selections will be cleared. You can save them as a preset before restarting.")){
   try{
    using(var elevated=Process.Start(new ProcessStartInfo(FileAt("Insanity Toolbox.exe"),"--tweaks --administrator-restart"){UseShellExecute=true,Verb="runas",WorkingDirectory=Folder})){
     if(elevated!=null)Close();
    }
   }catch(System.ComponentModel.Win32Exception e){
    if(e.NativeErrorCode!=1223)throw;
   }
  }
 }

}
