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

 void AdapterPanel(NetworkInterface[] nets){
  if(nets.Length==0){Note("No active adapter. Reconnect and refresh to see your network settings.");return;}
  var chosen=nets.FirstOrDefault(x=>x.Id==adapterId)??nets.First();adapterId=chosen.Id;
  Guid id;if(!Guid.TryParse(chosen.Id,out id)){Note("This adapter does not expose a Windows interface identifier.");return;}
  string backup=@"HKEY_LOCAL_MACHINE\SOFTWARE\Insanity Toolbox\DNS\"+id.ToString("B");
  bool old4=Read(backup,"Original")!=null,old6=Read(backup,"Original6")!=null;
  var ipv4=NameServers(chosen,true);var ipv6=NameServers(chosen,false);
  var card=Stack();Add(Box(card),11);
  Place(card,T("DNS per adapter",16,TextColor,true)).Margin=M(0,0,0,10);
  Func<NetworkInterface,string> title=n=>n.Name+"   ·   "+n.Description+(Gateway(n)?"":"   /   Local link");
  var pick=Place(card,Btn(title(chosen)+"   ▾",()=>Choices("Choose a network adapter",nets.Select(title),j=>{adapterId=nets[j].Id;Go(page);},Array.IndexOf(nets,chosen))));
  pick.HorizontalContentAlignment=HorizontalAlignment.Left;pick.Margin=M(0,0,0,11);
  foreach(bool v4 in new[]{true,false}){
   var set=v4?ipv4:ipv6;var row=Place(card,Cols(70,-1,0));row.Margin=M(1,5,0,5);
   Place(row,T(v4?"IPv4":"IPv6",13,Muted,true));Place(row,T(ProviderName(set),13.5,TextColor,true),1);
   Place(row,T(set.Length>0?set.Length+" server"+(set.Length==1?"":"s"):"",12,Muted),2);
  }
  var reveal=Place(card,Btn("View current DNS addresses",()=>Inspect(chosen.Name+"   /   DNS servers",new[]{"IPv4   ·   "+ProviderName(ipv4)}.Concat(ipv4).Concat(new[]{"","IPv6   ·   "+ProviderName(ipv6)}).Concat(ipv6))));
  reveal.Margin=M(0,9);reveal.HorizontalAlignment=HorizontalAlignment.Left;
  var config=Stack();Add(Box(config),9);Place(config,T("Change DNS",16,TextColor,true));
  var modes=new[]{"IPv4 only","IPv4 + IPv6","IPv6 only"};
  string[] scope={"IPv4","Both","IPv6"};
  string provider=providers[providerIndex];
  var options=Place(config,Buttons(Btn(provider+"   ▾",()=>Choices("DNS provider",providers,i=>{providerIndex=i;Go(page);},providerIndex)),Btn(modes[ipMode]+"   ▾",()=>Choices("Address families",modes,i=>{ipMode=i;Go(page);},ipMode))));
  options.Margin=M(0,10,0,5);
  string candidate=(ipMode==2?"":"IPv4     "+string.Join("     ",dns4[providerIndex]))+(ipMode==1?"\n":"")+(ipMode==0?"":"IPv6     "+string.Join("     ",dns6[providerIndex]));
  Place(config,T(candidate,12.5,secondary,false,true)).Margin=M(0,0,0,10);
  bool restoreReady=ipMode==0?old4:ipMode==2?old6:old4&&old6;
  Action<string> change=choice=>{
   string prompt=choice=="Restore"?"Restore saved DNS":choice=="Automatic"?"Use network-assigned DNS":"Set DNS to "+choice;
   if(!Ask(prompt+" for "+chosen.Name+" ("+modes[ipMode]+")?\n\n"+(choice==provider?candidate+"\n\n":"")+"The first change saves the original configuration for each selected address family. This can briefly interrupt name resolution and requires administrator approval."))return;
   string args="-NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "+Q(FileAt("DNS.ps1"))+" -Adapter "+id.ToString("D")+" -Choice "+choice+" -Family "+scope[ipMode];
   Work("Changing adapter DNS…",async()=>{
    await Run(ps,args,true);await RefreshPC();
    if(page=="Internet & DNS")Go(page);Status("DNS configuration verified for "+chosen.Name);
   });
  };
  var restore=Btn("Restore previous DNS",()=>change("Restore"));restore.IsEnabled=restoreReady;
  Place(config,Buttons(Btn("Apply DNS",()=>change(provider),true),Btn("Automatic DNS",()=>change("Automatic")),restore));
  string saved=old4&&old6?"IPv4 and IPv6 saved":old4?"IPv4 saved":old6?"IPv6 saved":"No saved settings yet";
  Place(config,T(saved+"   ·   Choose the matching address family to restore it.",12,Muted,false,true)).Margin=M(0,6);
  Note("Changes are limited to the selected adapter. Speed and lookup tests use Windows routing.");
 }

}
