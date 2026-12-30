using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

partial class Toolbox {
 const string ReleaseRepository = "windowsinsanity/Insanity_Toolbox";
 const string ReleaseSite = "https://github.com/" + ReleaseRepository + "/releases";
 Button updateNotice;
 string availableRelease;
 string availableChangelog;
 long availableAssetId;
 string availableDigest;
 bool checkingRelease;
 const string UpToDateMessage = "Toolbox is up to date.";
 string releaseStatus = "Check GitHub for a newer version.";
 static string UpdateVersionLabel(string tag){return "v."+tag.TrimStart('v','.');}
 static string StartupUpdateLabel(ToolboxRelease release){
  return release==null?"Toolbox is up to date":"Update "+UpdateVersionLabel(release.Tag)+" available";
 }

 static System.Version ParseReleaseVersion(string tag) {
  var match=Regex.Match(tag??"",@"\Av\.?(\d{1,4})\.(\d{1,4})(?:\.(\d{1,4}))?\z",RegexOptions.CultureInvariant);
  if(!match.Success) return null;
  return new System.Version(int.Parse(match.Groups[1].Value),int.Parse(match.Groups[2].Value),
   match.Groups[3].Success?int.Parse(match.Groups[3].Value):0);
 }

 static string NewReleaseTag(string json,string installed) {
  var fields=new JavaScriptSerializer{MaxJsonLength=262144}.Deserialize<Dictionary<string,object>>(json);
  object tag,draft,prerelease;
  if(fields==null || !fields.TryGetValue("tag_name",out tag) ||
   !fields.TryGetValue("draft",out draft) || !false.Equals(draft) ||
   !fields.TryGetValue("prerelease",out prerelease) || !false.Equals(prerelease)) return null;
  string label=tag as string;
  var candidate=ParseReleaseVersion(label);
  var current=ParseReleaseVersion(installed);
  return candidate!=null&&current!=null&&candidate>current?label:null;
 }

 static string ReadGitHubCredential() {
  var candidates=new[]{
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Git","cmd","git.exe"),
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Git","cmd","git.exe"),
   Path.Combine(Local,@"Programs\Git\cmd\git.exe"),
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".cache\codex-runtimes\codex-primary-runtime\dependencies\native\git\cmd\git.exe")
  };
  string git=candidates.FirstOrDefault(File.Exists);
  if(git==null) return null;
  var start=new ProcessStartInfo(git,"credential fill"){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
   RedirectStandardError=true,WorkingDirectory=SystemDir
  };
  start.EnvironmentVariables["GCM_INTERACTIVE"]="never";
  start.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
  using(var process=Process.Start(start)){
   var stdout=process.StandardOutput.ReadToEndAsync();
   var stderr=process.StandardError.ReadToEndAsync();
   process.StandardInput.Write("protocol=https\nhost=github.com\n\n");
   process.StandardInput.Close();
   if(!process.WaitForExit(7500)){
    try{process.Kill();}catch(InvalidOperationException){}
    return null;
   }
   if(process.ExitCode!=0) return null;
   var token=Regex.Match(stdout.GetAwaiter().GetResult(),@"(?m)^password=([A-Za-z0-9_.-]{12,512})\r?$");
   return token.Success?token.Groups[1].Value:null;
  }
 }

 sealed class ToolboxRelease {
  public string Tag, Notes, Digest;
  public long AssetId;
 }

 static async Task<ToolboxRelease> FetchReleaseDetails(string installed,CancellationToken stop) {
  using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})){
   client.Timeout=TimeSpan.FromSeconds(12);
   client.MaxResponseContentBufferSize=262144;
   client.DefaultRequestHeaders.UserAgent.ParseAdd("InsanityToolbox/"+installed.TrimStart('v'));
   client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
   var endpoint=new Uri("https://api.github.com/repos/"+ReleaseRepository+"/releases/latest");
   string credential=null;
   for(int attempt=0;attempt<2;attempt++){
    using(var request=new HttpRequestMessage(HttpMethod.Get,endpoint)){
     if(credential!=null) request.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",credential);
     using(var response=await client.SendAsync(request,stop)){
      if(response.StatusCode==HttpStatusCode.NotFound && attempt==0){
       credential=await Task.Run(()=>ReadGitHubCredential(),stop);
       if(credential==null) throw new InvalidOperationException("Sign in to Git Credential Manager with access to the Toolbox repository.");
       continue;
      }
      if(response.StatusCode==HttpStatusCode.NotFound) return null;
      if(response.StatusCode==HttpStatusCode.Unauthorized || response.StatusCode==HttpStatusCode.Forbidden)
       throw new InvalidOperationException("GitHub denied access. Check your GitHub sign-in or try again later.");
      response.EnsureSuccessStatusCode();
      var json=await response.Content.ReadAsStringAsync();
      var tag=NewReleaseTag(json,installed);
      if(tag==null) return null;
      var fields=new JavaScriptSerializer{MaxJsonLength=262144}.Deserialize<Dictionary<string,object>>(json);
      object body,assets;
      var release=new ToolboxRelease{Tag=tag,Notes=fields.TryGetValue("body",out body)?body as string:null};
      if(fields.TryGetValue("assets",out assets)&&assets is System.Collections.IEnumerable) {
       foreach(var entry in (System.Collections.IEnumerable)assets) {
        var asset=entry as Dictionary<string,object>;
        object name,digest,id;
        long assetId;
        if(asset==null||!asset.TryGetValue("name",out name)||!Equals(name,"Insanity-Toolbox-"+tag+".zip")||
         !asset.TryGetValue("id",out id)||!long.TryParse(Convert.ToString(id),out assetId)||assetId<=0||
         !asset.TryGetValue("digest",out digest)||!Regex.IsMatch(digest as string??"",@"\Asha256:[0-9a-fA-F]{64}\z")) continue;
        release.AssetId=assetId;
        release.Digest=((string)digest).Substring(7);
        break;
       }
      }
      return release;
     }
    }
   }
   return null;
  }
 }

 static async Task<string> FetchNewRelease(string installed,CancellationToken stop) {
  var release=await FetchReleaseDetails(installed,stop);
  return release==null?null:release.Tag;
 }

 void UpdateReleaseNotice() {
  if(updateNotice==null) return;
  string label=availableRelease==null?"Check for updates":"Toolbox Update Available! v."+availableRelease.TrimStart('v','.');
  updateNotice.Content=label;
  if(availableRelease==null){
   updateNotice.ClearValue(Control.BackgroundProperty);
   updateNotice.ClearValue(Control.ForegroundProperty);
  }else{
   updateNotice.Background=Blend(accent,secondary);
   updateNotice.Foreground=B("#101021");
  }
  System.Windows.Automation.AutomationProperties.SetName(updateNotice,label);
 }

 async Task CheckToolboxRelease(bool manual,Task<ToolboxRelease> startupReleaseCheck=null) {
  if(test) return;
  if(checkingRelease){
   if(!manual) return;
   Status("Checking GitHub for Toolbox updates…");
   while(checkingRelease&&!lifetime.IsCancellationRequested) await Task.Delay(100);
   if(!lifetime.IsCancellationRequested) ReportToolboxRelease();
   return;
  }
  checkingRelease=true;
  if(manual) Status("Checking GitHub for Toolbox updates…");
  try{
   var release=await (startupReleaseCheck??FetchReleaseDetails(Version,lifetime.Token));
   availableRelease=release==null?null:release.Tag;
   availableChangelog=release==null?null:release.Notes;
   availableAssetId=release==null?0:release.AssetId;
   availableDigest=release==null?null:release.Digest;
   releaseStatus=availableRelease==null?UpToDateMessage:"Version "+availableRelease+" is available on GitHub.";
  }catch(OperationCanceledException){
   return;
  }catch(InvalidOperationException error){
   releaseStatus=error.Message;
  }catch(Exception){
   releaseStatus="Could not check GitHub. Check your connection and try again.";
  }finally{checkingRelease=false;}
  UpdateReleaseNotice();
  if(manual) ReportToolboxRelease();
 }

 void ReportToolboxRelease(){
   Status(releaseStatus);
   if(availableRelease==null) ShowReleaseStatus();
   else ShowUpdate();
 }

 static void AddChangelog(StackPanel panel,string version,string notes){
  Place(panel,T(version+" Changelog",15,TextColor,true)).Margin=M(0,12,0,6);
  string changelog=string.IsNullOrWhiteSpace(notes)?"The release has no published changelog.":
   string.Join("\n",notes.Trim().Split('\n').Select(line=>line.TrimEnd('\r').TrimStart('#').TrimStart()));
  Place(panel,T(Cut(changelog,12000),13,Muted,false,true));
 }
 static Border UpdateStatusCard(string text,bool current,bool available=false){
  var row=Cols(36,-1);
  var icon=Box(IconText(current?0xE73E:available?0xE896:0xE7BA,17,current?Green:available?"#BBADFF":"#F5BA72"),
   current?"#14312E":available?"#292441":"#322619",0,7,null);
  icon.Width=28;icon.Height=28;
  Place(row,icon);
  var label=Place(row,T(text,16,TextColor,true,true),1);
  label.VerticalAlignment=VerticalAlignment.Center;
  var card=Box(row,PanelBg,10,8);
  card.Background=Blend(current?"#132B2A":available?"#211B38":"#2B211B",PanelBg,20);
  return card;
 }
 Window ShowReleaseStatus() {
  bool current=releaseStatus==UpToDateMessage;
  var panel=Stack();
  Place(panel,UpdateStatusCard(current?UpToDateMessage:"Update check unavailable",current));
  if(current){
   string notes=null;
   using(var resource=typeof(Toolbox).Assembly.GetManifestResourceStream("InstalledChangelog"))
    if(resource!=null)using(var reader=new StreamReader(resource))notes=reader.ReadToEnd();
   AddChangelog(panel,Version,notes);
  }else Place(panel,T(releaseStatus,13,Muted,false,true)).Margin=M(0,9,0,0);

  var footer=Cols(-1,0,0);
  if(!current){
   var retry=Place(footer,Btn("Try again",()=>{},false),1);
   retry.Margin=M(0,0,8,0);
   retry.Click+=async(s,e)=>{Window.GetWindow(retry).Close();await CheckToolboxRelease(true);};
  }
  var done=Place(footer,Btn("Done",()=>{},true),2);
  done.MinWidth=92;
  done.IsDefault=true;
  done.Click+=(s,e)=>Window.GetWindow(done).Close();
  return Dialog("Toolbox updates",panel,footer,400,current?290:235);
 }

 void OpenReleasePage() {
  Open(availableRelease==null?ReleaseSite:ReleaseSite+"/tag/"+Uri.EscapeDataString(availableRelease));
 }
}
