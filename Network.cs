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

 static bool Gateway(NetworkInterface nic){try{return nic.GetIPProperties().GatewayAddresses.Any(g=>!IPAddress.IsLoopback(g.Address)&&!g.Address.Equals(IPAddress.Any)&&!g.Address.Equals(IPAddress.IPv6Any));}catch{return false;}}
 static NetworkInterface[] Adapters(){try{return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback&&n.NetworkInterfaceType!=NetworkInterfaceType.Tunnel).OrderByDescending(n=>Gateway(n)).ToArray();}catch{return new NetworkInterface[0];}}
 static readonly string[] providers={"Cloudflare","Google","Quad9","AdGuard"};
 static readonly string[][] dns4={new[]{"1.1.1.1","1.0.0.1"},new[]{"8.8.8.8","8.8.4.4"},new[]{"9.9.9.9","149.112.112.112"},new[]{"94.140.14.14","94.140.15.15"}};
 static readonly string[][] dns6={new[]{"2606:4700:4700::1111","2606:4700:4700::1001"},new[]{"2001:4860:4860::8888","2001:4860:4860::8844"},new[]{"2620:fe::fe","2620:fe::9"},new[]{"2a10:50c0::ad1:ff","2a10:50c0::ad2:ff"}};
 static bool V4(IPAddress a){return a.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork;}
 static string[] NameServers(NetworkInterface n,bool v4){
  try{return n.GetIPProperties().DnsAddresses.Where(a=>V4(a)==v4&&!a.ToString().StartsWith("fec0:0:0:ffff:",StringComparison.OrdinalIgnoreCase)).Select(a=>a.ToString()).Distinct().ToArray();}
  catch{return new string[0];}
 }
 static string ProviderName(string[] addrs){
  if(addrs.Length==0)return "None reported";
  for(int k=0;k<providers.Length;k++)if(addrs.All(a=>dns4[k].Concat(dns6[k]).Contains(a,StringComparer.OrdinalIgnoreCase)))return providers[k];
  return "Network or custom DNS";
 }
 static string Domain(string text){
  string n=text.Trim().TrimEnd('.');Uri uri;
  if((n.StartsWith("https://",StringComparison.OrdinalIgnoreCase)||n.StartsWith("http://",StringComparison.OrdinalIgnoreCase))&&Uri.TryCreate(n,UriKind.Absolute,out uri)&&uri.UserInfo=="")n=uri.IdnHost;
  n=new IdnMapping().GetAscii(n).ToLowerInvariant();IPAddress ip;
  if(n.Length>253||n.IndexOf('.')<1||IPAddress.TryParse(n,out ip)||n.Split('.').Any(label=>label.Length<1||label.Length>63||!Regex.IsMatch(label,@"^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$")))throw new ArgumentException("Enter a website name such as www.microsoft.com.");
  return n;
 }
 int netTab,providerIndex,ipMode;string queryName="www.microsoft.com",adapterId="";
 CancellationTokenSource netCancel;
 CancellationTokenSource NewNetJob(){
  var ctx=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);netCancel=ctx;activeJobs++;return ctx;
 }
 void FinishNetJob(CancellationTokenSource ctx){if(netCancel==ctx)netCancel=null;activeJobs--;ctx.Dispose();}
 void Network(){
  Intro("Internet & DNS","Check connection speed, compare DNS providers or manage an adapter.");
  var header=Add(Cols(0,0,0,-1,0),12);
  var labels=new[]{"Speed test","DNS lookup","Adapter DNS"};
  for(int k=0;k<3;k++){
   int i=k;var btn=Place(header,Btn(labels[k],()=>{if(netTab!=i){netTab=i;Go("Internet & DNS");}},i==netTab),i);btn.Margin=M(0,0,7);
  }
  var nets=Adapters();
  var badge=Place(header,T(nets.Length==0?"Offline":nets[0].Name+"    ·    "+(Gateway(nets[0])?"Gateway detected":"Local link"),12.5,nets.Length==0?Muted:Green,true),3);
  badge.HorizontalAlignment=HorizontalAlignment.Right;badge.ToolTip=nets.Length==0?"No active adapters":nets[0].Description;
  var refresh=Place(header,Glyph(0xE72C,"Refresh adapters",()=>Go("Internet & DNS")),4);refresh.Margin=M(8,0,7);
  if(netTab==0)SpeedView();else if(netTab==1)DnsTests();else AdapterPanel(nets);
 }
 class DnsSample{public string name,result;public double ms=-1;}
 static async Task<DnsSample> ProbeProvider(int index,string domain,CancellationToken token){
  var result=new DnsSample{name=providers[index]};var samples=new List<double>();
  try{
   using(var udp=new System.Net.Sockets.UdpClient(System.Net.Sockets.AddressFamily.InterNetwork)){
    udp.Connect(IPAddress.Parse(dns4[index][0]),53);
    for(int pass=0;pass<3;pass++){
     token.ThrowIfCancellationRequested();
     byte[] id=Guid.NewGuid().ToByteArray();
     var msg=new List<byte>{id[0],id[1],1,0,0,1,0,0,0,0,0,0};
     foreach(string label in Domain(domain).Split('.')){msg.Add((byte)label.Length);msg.AddRange(Encoding.ASCII.GetBytes(label));}
     msg.AddRange(new byte[]{0,0,1,0,1});
     var clock=Stopwatch.StartNew();await udp.SendAsync(msg.ToArray(),msg.Count);
     var response=udp.ReceiveAsync();
     if(await Task.WhenAny(response,Task.Delay(2100,token))!=response){
      token.ThrowIfCancellationRequested();result.result="No reply";break;
     }
     var packet=(await response).Buffer;clock.Stop();
     if(packet.Length<12||packet[0]!=id[0]||packet[1]!=id[1]||(packet[2]&128)==0){result.result="Invalid reply";break;}
     if((packet[2]&2)!=0||(packet[3]&15)!=0||(packet[6]==0&&packet[7]==0)){result.result=(packet[3]&15)==3?"Not found":"No A answer";break;}
     samples.Add(clock.Elapsed.TotalMilliseconds);
    }
   }
  }catch(OperationCanceledException){throw;}catch{result.result="Unavailable";}
  if(samples.Count>0){var ordered=samples.OrderBy(v=>v).ToArray();result.ms=(ordered[(ordered.Length-1)/2]+ordered[ordered.Length/2])/2;result.result=Metric(result.ms)+" ms"+(ordered.Length==3?"":" *");}
  return result;
 }
 static async Task<IPAddress[]> Lookup(string name,CancellationToken token){
  var lookup=Dns.GetHostAddressesAsync(Domain(name));
  if(await Task.WhenAny(lookup,Task.Delay(6500,token))!=lookup){token.ThrowIfCancellationRequested();throw new TimeoutException("No response from your system resolver. Check the adapter DNS tab.");}
  var ips=(await lookup).Distinct().ToArray();if(ips.Length==0)throw new IOException("No matching addresses.");return ips;
 }
 void DnsTests(){
  var block=Stack();Add(Box(block),12);
  Place(block,T("Website lookup",16,TextColor,true));
  Place(block,T("Uses your current Windows DNS settings. Enter a domain or paste a website URL.",12.5,Muted,false,true)).Margin=M(0,4,0,12);
  var line=Place(block,Cols(-1,0,0));var input=Place(line,Field(queryName,"Website or domain"));input.MaxLength=1024;input.TextChanged+=(s,e)=>queryName=input.Text;
  var check=Place(line,Btn("Look up",()=>{},true,0xE721),1);check.Margin=M(8,0,8);
  var ping=Place(line,Btn("Ping",()=>{}),2);
  var strip=Place(block,Cols(-1,0));strip.Margin=M(0,14,0,2);
  var text=Place(strip,T("Ready to check this website.",14,Muted,true,true));text.Margin=M(0,0,10);
  var details=Place(strip,Btn("Show addresses",()=>{}),1);details.Visibility=Visibility.Collapsed;
  var sub=Place(block,T("The time shown includes any local DNS cache.",12,Muted,false,true));sub.Margin=M(0,6,0,0);
  var response=Stack();Add(Box(response),9);
  var top=Place(response,Cols(-1,0));Place(top,T("DNS response test",16,TextColor,true));
  var run=Place(top,Btn("Run test",()=>{},true),1);
  var note=Place(response,T("Compare three IPv4 queries per provider. This sends only the domain to the four providers below.",12.5,Muted,false,true));note.Margin=M(0,4,0,9);
  var area=Place(response,Stack());
  Action<DnsSample[]> draw=list=>{
   area.Children.Clear();double maximum=Math.Max(1,list.Max(r=>r.ms));
   int idx=0;
   foreach(var r in list.OrderBy(x=>x.ms<0?double.MaxValue:x.ms)){
    int j=Array.IndexOf(providers,r.name);
    var row=Cols(110,105,-1,105);Place(row,T(r.name,13,TextColor,true));Place(row,T(dns4[j][0],12,Muted),1);
    double score=Math.Max(0,r.ms/maximum);var ratio=Cols(-Math.Max(.001,score),-Math.Max(.001,1-score));
    if(r.ms>=0)Place(ratio,Box(null,idx==0?Green:accent,0,4,null));
    var bar=Place(row,Box(ratio,Line,0,3,null),2);bar.Height=5;bar.Margin=M(0,0,14);
    var val=Place(row,T(r.result,13,r.ms>=0&&idx==0?Green:Muted,true),3);val.HorizontalAlignment=HorizontalAlignment.Right;
    Place(area,Box(row,"#0D111C",10,7,null)).Margin=M(0,0,0,5);idx++;
   }
  };draw(providers.Select(x=>new DnsSample{name=x,result="—"}).ToArray());
  IPAddress[] addresses=null;string lookedUp="";
  details.Click+=(s,e)=>{if(addresses!=null)Inspect("Website addresses   /   "+lookedUp,new[]{"These addresses belong to the website. Multiple answers are normal for sites that distribute traffic.","","IPv4"}.Concat(addresses.Where(V4).Select(a=>a.ToString()).DefaultIfEmpty("None")).Concat(new[]{"","IPv6"}).Concat(addresses.Where(a=>!V4(a)).Select(a=>a.ToString()).DefaultIfEmpty("None")));};
  input.TextChanged+=(s,e)=>{details.Visibility=Visibility.Collapsed;text.Text="Ready to check this website.";text.Foreground=B(Muted);sub.Text="";draw(providers.Select(x=>new DnsSample{name=x,result="—"}).ToArray());};
  Func<int,Task> operate=async kind=>{
   if(netCancel!=null||test&&!runNetworkTests)return;
   var job=NewNetJob();var token=job.Token;int view=generation;
   check.IsEnabled=ping.IsEnabled=run.IsEnabled=input.IsEnabled=false;
   try{
    string host=Domain(input.Text);details.Visibility=Visibility.Collapsed;text.Foreground=B(Muted);sub.Text=host;
    text.Text=kind==2?"Testing four providers…":kind==1?"Checking reachability…":"Looking up website…";
    var watch=Stopwatch.StartNew();
    if(kind==0){
     lookedUp=host;addresses=await Lookup(host,token);int count=addresses.Count(V4);
     text.Text="Resolved "+host+"   ·   "+Metric(watch.Elapsed.TotalMilliseconds)+" ms";text.Foreground=B(Green);
     sub.Text=count+" IPv4 and "+(addresses.Length-count)+" IPv6 addresses returned by Windows. Results may be cached.";details.Visibility=Visibility.Visible;
    }else if(kind==2){
     var results=await Task.WhenAll(Enumerable.Range(0,providers.Length).Select(i=>ProbeProvider(i,host,token)));
     token.ThrowIfCancellationRequested();draw(results);var best=results.Where(r=>r.ms>=0).OrderBy(r=>r.ms).FirstOrDefault();
     text.Text=best==null?"No public resolver replied.":best.name+" responded fastest   ·   "+best.result;
     text.Foreground=B(best==null?"#FFBE83":Green);
     sub.Text=host+"   ·   "+results.Count(r=>r.ms>=0)+" of 4 replied. "+(best==null?"Direct DNS may be blocked. Try Look up.":"Median response times. No DNS changes made.");
    }else{
     var ip=(await Lookup(host,token)).OrderByDescending(V4).First();
     using(var p=new Ping()){
      var replies=new List<long>();
      for(int i=0;i<4;i++){token.ThrowIfCancellationRequested();var res=await p.SendPingAsync(ip,1700);if(res.Status==IPStatus.Success)replies.Add(res.RoundtripTime);text.Text="Ping   "+(i+1)+" / 4";}
      text.Text=replies.Count==0?"No ping reply":Metric(replies.Average())+" ms average   ·   "+replies.Count+" of 4 replies";
      sub.Text=host+(replies.Count==0?" may block ping. Try the HTTPS speed test.":"   ·   Range "+replies.Min()+"–"+replies.Max()+" ms");text.Foreground=B(replies.Count>0?Green:"#FFBE83");
     }
    }
   }catch(Exception ex){if(!token.IsCancellationRequested){text.Text="Test incomplete";text.Foreground=B("#FFBE83");sub.Text=ConnectionProblem(ex);}}
   finally{FinishNetJob(job);check.IsEnabled=ping.IsEnabled=run.IsEnabled=input.IsEnabled=true;if(view==generation)Status(text.Text);}
  };
  check.Click+=async(s,e)=>await operate(0);ping.Click+=async(s,e)=>await operate(1);run.Click+=async(s,e)=>await operate(2);
  input.KeyDown+=async(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;await operate(0);}};
  Note("Direct queries use UDP port 53. A timeout can indicate network filtering. * Fewer than three replies.");
 }

}
