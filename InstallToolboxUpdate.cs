using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Toolbox {
 static readonly string[] UpdateFiles={
  "Insanity Toolbox.exe","Insanity Toolbox.ico","Launch Insanity Toolbox.cmd","Insanity Console.ps1",
  "Insanity Admin.ps1","Console Data.ps1","DNS.ps1","Readme.txt"
 };
 bool installingUpdate;

 void ShowUpdate() {
  if(test||availableRelease==null||installingUpdate) return;
  string tag=availableRelease, notes=availableChangelog, digest=availableDigest;
  long id=availableAssetId;
  var content=Stack();
  Place(content,T("Insanity Toolbox v."+tag.TrimStart('v','.'),23,TextColor,true));
  Place(content,T("Installed version "+Version,13,Muted)).Margin=M(0,4,0,17);
  Place(content,T("What’s new",15,TextColor,true)).Margin=M(0,0,0,8);
  string changelog=string.IsNullOrWhiteSpace(notes)?"The release has no published changelog.":
   string.Join("\n",notes.Trim().Split('\n').Select(line=>line.TrimEnd('\r').TrimStart('#').TrimStart()));
  Place(content,T(Cut(changelog,12000),13,TextColor,false,true));
  var progress=Place(content,new ProgressBar{Height=7,Minimum=0,Maximum=1,Foreground=B(secondary),Visibility=Visibility.Collapsed});
  progress.Margin=M(0,15,0,6);
  var detail=Place(content,T(id>0?"The Toolbox will restart after installation.":"A verified update ZIP is unavailable for this release.",12,Muted,false,true));
  detail.Margin=M(0,9,0,0);
  var install=Btn("Install",()=>{},true);
  var close=Btn("Close",()=>{});
  install.IsEnabled=id>0;
  close.Click+=(s,e)=>Window.GetWindow(close).Close();
  install.Click+=async(s,e)=>{
   if(installingUpdate) return;
   if(activeJobs>0||(page=="Windows & Gaming"&&tweaks!=null&&pendingCount>0)){
    detail.Text="Finish other tasks and apply or clear your pending tweaks first.";
    return;
   }
   var window=Window.GetWindow(install);
   var cancellation=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
   cancellation.CancelAfter(TimeSpan.FromMinutes(4));
   System.ComponentModel.CancelEventHandler closing=(o,args)=>{if(installingUpdate){args.Cancel=true;cancellation.Cancel();}};
   window.Closing+=closing;
   installingUpdate=true;
   activeJobs++;
   install.IsEnabled=false;
   close.Content="Cancel";
   progress.Visibility=Visibility.Visible;
   detail.Text="Downloading update…";
   string stage=null;
   bool handedOff=false;
   try {
    string directory=Path.GetFullPath(Folder).TrimEnd(Path.DirectorySeparatorChar);
    if(!Plain(directory)) throw new IOException("Choose a local Toolbox folder without linked directories.");
    stage=Path.Combine(directory,".insanity-update-"+Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(stage);
    var report=new Progress<double>(value=>{
     if(!installingUpdate) return;
     progress.IsIndeterminate=value<0;
     if(value>=0){progress.Value=value;detail.Text="Downloading update · "+value.ToString("P0");}
    });
    string archive=Path.Combine(stage,"update.zip");
    await DownloadToolboxRelease(id,archive,report,cancellation.Token);
    detail.Text="Verifying and preparing the update…";
    progress.IsIndeterminate=true;
    string targetVersion=await Task.Run(()=>PrepareToolboxUpdate(archive,stage,digest,tag,cancellation.Token),cancellation.Token);
    cancellation.Token.ThrowIfCancellationRequested();
    string args="-NoLogo -NoProfile -NonInteractive -STA -ExecutionPolicy RemoteSigned -File "+Q(Path.Combine(stage,"ApplyUpdate.ps1"))+
     " -Installation "+Q(directory)+" -Staging "+Q(stage)+" -PreviousPid "+Process.GetCurrentProcess().Id+
     " -InstalledVersion "+Q(Version.TrimStart('v'))+" -TargetVersion "+Q(targetVersion);
    using(var helper=Process.Start(new ProcessStartInfo(ps,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=SystemDir})){
     if(helper==null) throw new IOException("Could not start the update installer.");
    }
    handedOff=true;
   }catch(UnauthorizedAccessException){
    detail.Text="This installation folder is read-only for the current account. Open GitHub Releases to install manually.";
   }catch(Exception error){
    detail.Text=cancellation.IsCancellationRequested?"Update cancelled.":"Update failed. "+ConnectionProblem(error);
   }finally{
    installingUpdate=false;
    activeJobs--;
    window.Closing-=closing;
    close.Content="Close";
    cancellation.Dispose();
    if(!handedOff&&stage!=null&&Directory.Exists(stage)){
     try{Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    install.IsEnabled=true;
    progress.Visibility=Visibility.Collapsed;
   }
   if(handedOff){window.Close();Close();}
  };
  Dialog("Toolbox update",content,Buttons(install,close),660,480);
 }

 static async Task DownloadToolboxRelease(long assetId,string destination,IProgress<double> progress,CancellationToken token) {
  string credential=await Task.Run(()=>ReadGitHubCredential(),token);
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
   client.Timeout=TimeSpan.FromSeconds(20);
   client.DefaultRequestHeaders.UserAgent.ParseAdd("InsanityToolbox/"+Version.TrimStart('v'));
   var url=new Uri("https://api.github.com/repos/"+ReleaseRepository+"/releases/assets/"+assetId);
   for(int hop=0;hop<5;hop++){
    if(!WebSource(url)||!(url.Host=="api.github.com"||url.Host=="github.com"||url.Host.EndsWith(".githubusercontent.com",StringComparison.OrdinalIgnoreCase)))
     throw new IOException("GitHub redirected the update to an unexpected host.");
    using(var request=new HttpRequestMessage(HttpMethod.Get,url)){
     request.Headers.Accept.ParseAdd("application/octet-stream");
     if(hop==0&&credential!=null) request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",credential);
     using(var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token)){
      if((int)response.StatusCode>=300&&(int)response.StatusCode<400&&response.Headers.Location!=null){
       url=new Uri(url,response.Headers.Location);
       continue;
      }
      response.EnsureSuccessStatusCode();
      long? size=response.Content.Headers.ContentLength;
      if(size>32000000) throw new IOException("The update ZIP exceeds the 32 MB limit.");
      progress.Report(size>0?0:-1);
      int indicated=-1;
      using(var input=await response.Content.ReadAsStreamAsync())
      using(token.Register(()=>input.Dispose()))
       await SaveTransfer(input,size,destination,token,received=>{
        if(received>32000000) throw new IOException("The update ZIP exceeds the 32 MB limit.");
        if(size<=0||!size.HasValue) return;
        int percent=(int)(100*received/size.Value);
        if(percent>indicated){indicated=percent;progress.Report(percent/100d);}
       });
      return;
     }
    }
   }
  }
  throw new IOException("Too many GitHub download redirects.");
 }

 static string PrepareToolboxUpdate(string archive,string stage,string expected,string tag,CancellationToken token) {
  using(var sha=SHA256.Create())
  using(var file=File.OpenRead(archive)){
   string hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
   if(!string.Equals(hash,expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("The update checksum did not match GitHub.");
  }
  string payload=Path.Combine(stage,"payload");
  Directory.CreateDirectory(payload);
  using(var zip=ZipFile.OpenRead(archive)){
   if(zip.Entries.Count!=UpdateFiles.Length||!zip.Entries.Select(entry=>entry.FullName).OrderBy(x=>x,StringComparer.Ordinal)
    .SequenceEqual(UpdateFiles.OrderBy(x=>x,StringComparer.Ordinal))) throw new InvalidDataException("Unexpected files in the update ZIP.");
   long unpacked=0;
   foreach(var entry in zip.Entries){
    token.ThrowIfCancellationRequested();
    unpacked+=entry.Length;
    if(unpacked>64000000) throw new InvalidDataException("The extracted update exceeds the 64 MB limit.");
    entry.ExtractToFile(Path.Combine(payload,entry.FullName),false);
   }
  }
  string version=FileVersionInfo.GetVersionInfo(Path.Combine(payload,UpdateFiles[0])).ProductVersion;
  var actual=ParseReleaseVersion("v"+version);
  if(actual==null||actual!=ParseReleaseVersion(tag)||actual<=ParseReleaseVersion(Version))throw new InvalidDataException("The update executable has an unexpected version.");
  using(var script=typeof(Toolbox).Assembly.GetManifestResourceStream("ApplyUpdateScript"))
  using(var target=new FileStream(Path.Combine(stage,"ApplyUpdate.ps1"),FileMode.CreateNew,FileAccess.Write)) script.CopyTo(target);
  return version;
 }
}
