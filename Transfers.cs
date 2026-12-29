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

 string address="";
 static bool WebSource(Uri u){return u!=null&&u.IsAbsoluteUri&&u.Scheme==Uri.UriSchemeHttps&&u.UserInfo==""&&!string.IsNullOrWhiteSpace(u.Host);}
 static bool ValidTarget(string name){
  return Regex.IsMatch(name,@"^[\p{L}0-9][\p{L}0-9._+ ()\-]{0,140}\.(exe|msi|msix|msixbundle|cab|zip|7z|appx|appxbundle)$",RegexOptions.IgnoreCase)
    &&!Regex.IsMatch(name,@"^(aux|con|prn|nul|com[0-9]|lpt[0-9]) *\.",RegexOptions.IgnoreCase);
 }
 void DownloadForm(){
  Group("Software & driver files");
  Note("Paste a direct HTTPS link from a trusted publisher. Files stay in Insanity Downloads until you open them.");
  var grid=Add(Cols(-1,0));var field=Place(grid,Field(address,"Direct HTTPS download link"));field.MaxLength=4096;
  field.ToolTip="HTTPS link to an installer, driver archive or app package";field.TextChanged+=(s,e)=>address=field.Text.Trim();
  var hint=Place(grid,T("https://",13,Muted));hint.Margin=M(10);hint.IsHitTestVisible=false;
  Action placeholder=()=>hint.Visibility=field.Text.Length==0?Visibility.Visible:Visibility.Collapsed;placeholder();field.TextChanged+=(s,e)=>placeholder();
  Place(grid,Btn("Add to queue",()=>{
   Uri u;if(!Uri.TryCreate(address,UriKind.Absolute,out u)||!WebSource(u)){Info("Enter a direct HTTPS link without a username or password.");return;}
   var name=Uri.UnescapeDataString(u.Segments.LastOrDefault()??"");
   if(!ValidTarget(name)){Info("Use a direct link ending with a simple file name and one of these extensions.\n\n.exe  .msi  .msix  .msixbundle  .appx  .appxbundle  .cab  .zip  .7z");return;}
   string target=Path.Combine(downloadPath,name);
   if(File.Exists(target)||queue.Any(t=>t.url!=null&&string.Equals(t.id,name,StringComparison.OrdinalIgnoreCase)&&(t.phase=="Working"||t.phase=="Queued"))){Info("This file is already in the folder or queue.");return;}
   if(!Ask("Download this file without opening it?\n\nFrom  "+u.IdnHost+"\nSave as  "+target+"\n\nVerify the publisher before running any installer."))return;
   queue.Add(new Job{id=name,op="Save file",source=u.IdnHost,url=u});address="";Go("Downloads");ProcessJobs();
  },true,0xE896),1).Margin=M(9);
 }
 static async Task SaveTransfer(Stream source,long? length,string target,CancellationToken cancel,Action<long> report){
  string temp=Path.Combine(Path.GetDirectoryName(target),Guid.NewGuid().ToString("N")+".part");bool own=false;
  try{
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)){
    own=true;byte[] bytes=new byte[81920];int n;long total=0;
    while((n=await source.ReadAsync(bytes,0,bytes.Length,cancel))>0){
     await file.WriteAsync(bytes,0,n,cancel);total+=n;report(total);
    }
    if(total==0||(length.HasValue&&length.Value!=total))throw new IOException("Incomplete download.");
   }
   cancel.ThrowIfCancellationRequested();
   using(var handle=CreateFile(temp+":Zone.Identifier",0x40000000,0,IntPtr.Zero,1,0x80,IntPtr.Zero)){
    if(handle.IsInvalid)throw new IOException("The folder must support Windows download zone information. Use an NTFS Documents folder.");
    using(var stream=new FileStream(handle,FileAccess.Write)){
     byte[] mark=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");stream.Write(mark,0,mark.Length);
    }
   }
   cancel.ThrowIfCancellationRequested();File.Move(temp,target);own=false;
  }finally{if(own)try{File.Delete(temp);}catch{}}
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
 async Task Fetch(Job job,CancellationToken token){
  Directory.CreateDirectory(downloadPath);
  string path=Path.Combine(downloadPath,job.id);
  if(File.Exists(path)||!Plain(downloadPath)||!ValidTarget(job.id))throw new IOException("The destination already exists or is a linked path.");
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
   client.Timeout=TimeSpan.FromSeconds(45);client.DefaultRequestHeaders.UserAgent.ParseAdd("InsanityToolbox/1.0");
   var url=job.url;
   for(int hop=0;hop<=5;hop++){
    if(!WebSource(url))throw new IOException("Only HTTPS links are supported.");
    using(var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token)){
     if((int)response.StatusCode>=300&&(int)response.StatusCode<400&&response.Headers.Location!=null){url=new Uri(url,response.Headers.Location);continue;}
     response.EnsureSuccessStatusCode();
     var type=response.Content.Headers.ContentType;
     if(response.StatusCode!=HttpStatusCode.OK||(type!=null&&type.MediaType.StartsWith("text/",StringComparison.OrdinalIgnoreCase)))throw new IOException("The link did not return a complete software file.");
     var size=response.Content.Headers.ContentLength;var watch=Stopwatch.StartNew();long updated=-500;
     using(var input=await response.Content.ReadAsStreamAsync())
     using(token.Register(()=>input.Dispose())){
      await Task.Run(()=>SaveTransfer(input,size,path,token,done=>{
       if(watch.ElapsedMilliseconds-updated<400)return;updated=watch.ElapsedMilliseconds;
       string note=(size>0?(100.0*done/size.Value).ToString("0")+"%":Bytes(done))+"  ·  "+Bytes(done/Math.Max(.1,watch.Elapsed.TotalSeconds))+"/s";
       Dispatcher.BeginInvoke(new Action(()=>{if(job.phase=="Working"){job.transfer=note;UpdateQueue();}}));
      }),token);
     }
     job.output="Saved to "+path+"\nFinal host  "+url.IdnHost+"\nNo file was opened.";return;
    }
   }throw new IOException("Too many redirects.");
  }
 }

}
