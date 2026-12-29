using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls;

partial class Toolbox {
 sealed class HelpSection {
  public string Title;
  public readonly List<string> Lines=new List<string>();
 }

 static HelpSection[] ReadHelpSections(string path) {
  var sections=new List<HelpSection>();
  HelpSection current=null;
  foreach(string line in File.ReadLines(path)){
   if(line.StartsWith("## ",StringComparison.Ordinal)){
    current=new HelpSection{Title=line.Substring(3).Trim()};
    sections.Add(current);
   }else if(current!=null&&!string.IsNullOrWhiteSpace(line)){
    current.Lines.Add(line.Trim());
   }
  }
  return sections.ToArray();
 }

 void ShowLocalHelp() {
  string guide=FileAt("Readme.txt");
  var sections=ReadHelpSections(guide);
  var content=Stack();
  Place(content,T("Insanity Toolbox "+Version,23,TextColor,true)).Margin=M(0,1,0,4);
  Place(content,T("Features, updates and recovery",13,Muted)).Margin=M(0,0,0,13);
  var navigation=Place(content,new WrapPanel());
  var panel=Stack();
  Place(content,Box(panel,PanelBg,16,11)).Margin=M(0,9,0,0);
  var tabs=new List<Button>();
  Action<int> choose=i=>{
   var section=sections[i];
   panel.Children.Clear();
   Place(panel,T(section.Title,18,TextColor,true)).Margin=M(0,0,0,10);
   foreach(string line in section.Lines){
    if(line.StartsWith("- ",StringComparison.Ordinal)){
     var row=Place(panel,Cols(16,-1));
     Place(row,T("•",13,accent,true));
     Place(row,T(line.Substring(2),13,TextColor,false,true),1);
     row.Margin=M(0,0,0,8);
    }else Place(panel,T(line,13,Muted,false,true)).Margin=M(0,0,0,9);
   }
   for(int j=0;j<tabs.Count;j++){
    if(j==i){tabs[j].Background=Blend(accent,secondary);tabs[j].Foreground=B("#101021");}
    else{tabs[j].ClearValue(Control.BackgroundProperty);tabs[j].ClearValue(Control.ForegroundProperty);}
   }
  };
  for(int i=0;i<sections.Length;i++){
   int index=i;
   var tab=Place(navigation,Btn(sections[i].Title,()=>choose(index)));
   tab.Margin=M(0,0,7,5);
   tabs.Add(tab);
  }
  if(sections.Length>0)choose(0);
  else Place(panel,T("Open the guide file to read Local Help.",13,Muted,false,true));
  Dialog("Local Help",content,Buttons(Btn("Open guide file",()=>Open(guide))),730,550);
 }
}
