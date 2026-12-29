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

 const string speedRoot="https://speed.cloudflare.com/";
 class SpeedReport{
  public double latency=-1,jitter=-1,down=-1,up=-1;
  public string location="Cloudflare",phase="Ready";
  public double transferred;
  public DateTime time=DateTime.Now;
  public int downloadSeconds=6,uploadSeconds=6;
  public List<SpeedTick> downloads=new List<SpeedTick>(),uploads=new List<SpeedTick>();
 }
 class SpeedTick{
  public bool upload;public double value,used,seconds;
 }
 static string ConnectionProblem(Exception e){
  string cause=e.GetBaseException().Message;
  if(e is OperationCanceledException)return "Timed out. Check your connection or try a shorter sample.";
  if(e is HttpRequestException||e is WebException){
   if(Regex.IsMatch(cause,@"secure channel|TLS|certificate|trust relationship",RegexOptions.IgnoreCase))return "Secure connection failed. Check the PC clock and Windows certificates. "+cause;
   if(Regex.IsMatch(cause,@"resolve|name resolution|host is known",RegexOptions.IgnoreCase))return "Name lookup failed. Check the DNS tab or try another network.";
  }
  return Cut(cause,235);
 }
 static HttpClient SpeedClient(){
  var client=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,AutomaticDecompression=DecompressionMethods.None});
  client.Timeout=TimeSpan.FromSeconds(12);client.DefaultRequestHeaders.UserAgent.ParseAdd("InsanityToolbox/1.0");
  client.DefaultRequestHeaders.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true,NoStore=true};
  client.DefaultRequestHeaders.ExpectContinue=false;
  return client;
 }
 static string TestUrl(int n){return speedRoot+"__down?bytes="+n+"&r="+Guid.NewGuid().ToString("N");}
 static void EnsureSpeedResponse(HttpResponseMessage res,bool download){
  if(res.StatusCode!=HttpStatusCode.OK)throw new IOException("Cloudflare returned HTTP "+(int)res.StatusCode+". "+(res.StatusCode==(HttpStatusCode)429?"Wait a minute before retrying.":"Check for a sign-in page, proxy or network filter."));
  if(download&&res.Content.Headers.ContentType!=null&&res.Content.Headers.ContentType.MediaType!="application/octet-stream")throw new IOException("Unexpected response. Sign in to the network before testing.");
 }
 static async Task LatencyProbe(HttpClient client,SpeedReport report,CancellationToken stop){
  var times=new List<double>();
  for(int i=0;i<7;i++){
   var clock=Stopwatch.StartNew();
   using(var result=await client.GetAsync(TestUrl(1),stop)){
    clock.Stop();EnsureSpeedResponse(result,true);
    if((await result.Content.ReadAsByteArrayAsync()).Length!=1)throw new IOException("Unexpected response size for latency test.");
    if(i>0)times.Add(clock.Elapsed.TotalMilliseconds);
    IEnumerable<string> hdr;if(result.Headers.TryGetValues("CF-RAY",out hdr)){
     var code=Regex.Match(hdr.FirstOrDefault()??"", @"-([A-Z]{3})$");if(code.Success)report.location="Cloudflare  ·  "+code.Groups[1].Value;
    }
   }
   await Task.Delay(45,stop);
  }
  report.latency=(times.OrderBy(v=>v).ElementAt(2)+times.OrderBy(v=>v).ElementAt(3))/2;
  report.jitter=times.Skip(1).Select((n,i)=>Math.Abs(n-times[i])).Average();
 }
 class TransferCounter{public long done,queued;public object gate=new object();}
 static async Task PumpTransfer(HttpClient client,TransferCounter meter,bool up,long cap,Stopwatch clock,int seconds,CancellationToken token){
  var buffer=new byte[65536];var payload=up?new byte[2097152]:null;
  if(up)new Random(Guid.NewGuid().GetHashCode()).NextBytes(payload);
  int size=262144;
  while(clock.Elapsed.TotalSeconds<seconds){
   token.ThrowIfCancellationRequested();
   int requested;
   lock(meter.gate){
    requested=(int)Math.Min(size,cap-meter.queued);
    if(requested<=0)return;meter.queued+=requested;
   }
   var sample=Stopwatch.StartNew();
   if(up){
    using(var content=new ByteArrayContent(payload,0,requested)){
     content.Headers.ContentType=new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
     using(var res=await client.PostAsync(speedRoot+"__up",content,token)){
      EnsureSpeedResponse(res,false);
      IEnumerable<string> values;long confirmed;
      if(res.Headers.TryGetValues("cf-meta-upload-bytes",out values)&&long.TryParse(values.FirstOrDefault(),out confirmed)&&confirmed!=requested)throw new IOException("The speed server did not confirm the complete upload.");
      Interlocked.Add(ref meter.done,requested);
     }
    }
   }else{
    using(var res=await client.GetAsync(TestUrl(requested),HttpCompletionOption.ResponseHeadersRead,token)){
     EnsureSpeedResponse(res,true);
     if(res.Content.Headers.ContentLength.HasValue&&res.Content.Headers.ContentLength.Value!=requested)throw new IOException("Unexpected test download size.");
     using(var input=await res.Content.ReadAsStreamAsync())
     using(token.Register(()=>input.Dispose())){
      int total=0,n;
      while((n=await input.ReadAsync(buffer,0,buffer.Length,token))>0){
       total+=n;if(total>requested)throw new IOException("Oversized speed-test response.");Interlocked.Add(ref meter.done,n);
      }
      if(total!=requested)throw new IOException("The test download ended too early.");
     }
    }
   }
   size=(int)Math.Max(65536,Math.Min(up?2097152:4194304,requested*.52/Math.Max(.01,sample.Elapsed.TotalSeconds)));
   double remaining=seconds-clock.Elapsed.TotalSeconds;
   if(remaining<.12)break;
   if(remaining<.55)size=(int)Math.Max(32768,size*remaining/.55);
  }
 }
 static async Task<SpeedTick> MeasureRate(HttpClient client,bool upload,int seconds,long cap,Action<SpeedTick> show,CancellationToken token){
  var meter=new TransferCounter();var time=Stopwatch.StartNew();
  using(var guard=CancellationTokenSource.CreateLinkedTokenSource(token)){
   guard.CancelAfter(TimeSpan.FromSeconds(seconds+8));
   var workers=Task.WhenAll(Enumerable.Range(0,2).Select(i=>PumpTransfer(client,meter,upload,cap,time,seconds,guard.Token)));
   long last=0;double prev=0,average=0;
   try{
    while(!workers.IsCompleted){
     await Task.WhenAny(workers,Task.Delay(180));
     double now=time.Elapsed.TotalSeconds;long done=Interlocked.Read(ref meter.done);
     if(done>last&&now-prev>.05){
      double instant=(done-last)*8/1000000.0/(now-prev);average=average==0?instant:average*.65+instant*.35;
      show(new SpeedTick{upload=upload,value=average,used=done,seconds=now});prev=now;last=done;
     }
    }
    await workers;time.Stop();
    long total=Interlocked.Read(ref meter.done);if(total<=0)throw new IOException("The server did not transfer any test data.");
    double rate=total*8/1000000.0/Math.Max(.001,time.Elapsed.TotalSeconds);
    return new SpeedTick{upload=upload,value=rate,used=total,seconds=time.Elapsed.TotalSeconds};
   }catch{
    guard.Cancel();token.ThrowIfCancellationRequested();throw;
   }
  }
 }
 async Task MeasureSpeed(SpeedReport report,int downloadSec,int uploadSec,long cap,Action changed,CancellationToken token){
  report.downloadSeconds=downloadSec;
  report.uploadSeconds=uploadSec;
  using(var client=SpeedClient()){
   report.phase="Connecting";changed();
   await Task.Run(()=>LatencyProbe(client,report,token),token);
   foreach(bool upload in new[]{false,true}){
    report.phase=upload?"Upload":"Download";changed();
    double prior=report.transferred;
    var progress=new Progress<SpeedTick>(tick=>{
     if(report.phase!=(tick.upload?"Upload":"Download")||token.IsCancellationRequested)return;
     var chart=tick.upload?report.uploads:report.downloads;
     chart.Add(tick);report.transferred=prior+tick.used;
     if(tick.upload)report.up=tick.value;else report.down=tick.value;changed();
    });
    var final=await Task.Run(()=>MeasureRate(client,upload,upload?uploadSec:downloadSec,cap,((IProgress<SpeedTick>)progress).Report,token),token);
    report.transferred=prior+final.used;
    if(upload)report.up=final.value;else report.down=final.value;
    var rates=upload?report.uploads:report.downloads;
    if(rates.Count==0) rates.Add(final);
    token.ThrowIfCancellationRequested();
   }
   report.phase="Complete";report.time=DateTime.Now;changed();
  }
 }

}
