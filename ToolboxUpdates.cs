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
 bool checkingRelease;
 string releaseStatus = "Check GitHub for a newer version.";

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

 static async Task<string> FetchNewRelease(string installed,CancellationToken stop) {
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
      return NewReleaseTag(await response.Content.ReadAsStringAsync(),installed);
     }
    }
   }
   return null;
  }
 }

 void UpdateReleaseNotice() {
  if(updateNotice==null) return;
  updateNotice.Visibility=availableRelease==null?Visibility.Collapsed:Visibility.Visible;
  updateNotice.Content=availableRelease==null?"Update available":"Update "+availableRelease;
 }

 async Task CheckToolboxRelease(bool manual) {
  if(test||checkingRelease) return;
  checkingRelease=true;
  if(manual) Status("Checking GitHub for Toolbox updates…");
  try{
   availableRelease=await FetchNewRelease(Version,lifetime.Token);
   releaseStatus=availableRelease==null?"No newer published release found.":"Version "+availableRelease+" is available on GitHub.";
  }catch(OperationCanceledException){
   return;
  }catch(InvalidOperationException error){
   releaseStatus=error.Message;
  }catch(Exception){
   releaseStatus="Could not check GitHub. Check your connection and try again.";
  }finally{checkingRelease=false;}
  UpdateReleaseNotice();
  if(manual){
   Status(releaseStatus);
   Info(releaseStatus);
  }
 }

 void OpenReleasePage() {
  Open(availableRelease==null?ReleaseSite:ReleaseSite+"/tag/"+Uri.EscapeDataString(availableRelease));
 }
}
