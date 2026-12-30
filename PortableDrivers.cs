using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Toolbox {
 const long PortableDownloadLimit = 256L * 1024 * 1024;
 const long PortableExtractLimit = 1024L * 1024 * 1024;
 const string PortableShortcutName = "Driver Booster Portable (Insanity)";
 sealed class DriverPackage {
  public readonly string Title, Url, Sha256, Password, Launcher, Shortcut;
  public string Status="";
  public double Fraction=-1;
  public Button Install, Uninstall, Cancel;
  public TextBlock StatusText;
  public ProgressBar Progress;
  public StackPanel StatusPanel;
  public ContentControl IconTile;
  public string InstalledLauncher;

  public DriverPackage(string title,string url,string sha256,string password,string launcher,string shortcut) {
   Title=title;Url=url;Sha256=sha256;Password=password;Launcher=launcher;Shortcut=shortcut;
  }
 }
 readonly DriverPackage[] driverPackages={
  new DriverPackage("IObit Driver Booster Pro (Portable)","https://files.catbox.moe/94nvkw",
   "a19080251743018ea75773ec63118d2c93cbe42ca691244a30042fbf5e998134","DB",
   @"IObitDriverBooster\DriverBoosterPortable.exe",PortableShortcutName)
 };
 static bool TestingDriverDownload {get{return test&&Environment.GetCommandLineArgs().Contains("--driver-download-test");}}
 CancellationTokenSource portableJob;
 DriverPackage activePortablePackage;
 bool removingPortable;

 static string[] PortableFolders(string root,DriverPackage package){
  if(!Directory.Exists(root))return new string[0];
  if(!Plain(root))throw new IOException("The portable apps folder is linked.");
  string prefix=Regex.Escape(package.Shortcut);
  if(package.Shortcut==PortableShortcutName)prefix="(?:"+prefix+"|Driver Booster)";
  var pattern=new Regex("^"+prefix+" "+package.Sha256.Substring(0,12)+@" [0-9a-f]{8}$",RegexOptions.IgnoreCase);
  return Directory.GetDirectories(root).Where(path=>pattern.IsMatch(Path.GetFileName(path))).ToArray();
 }

 void PortableDriverRow(DriverPackage package) {
  package.InstalledLauncher=null;
  package.Install = Btn("Install",() => {
   if(!File.Exists(package.InstalledLauncher)){InstallPortable(package);return;}
   Process.Start(new ProcessStartInfo(package.InstalledLauncher){WorkingDirectory=Path.GetDirectoryName(package.InstalledLauncher),UseShellExecute=true});
  },true);
  System.Windows.Automation.AutomationProperties.SetName(package.Install,"Install "+package.Title);
  package.Uninstall=Btn("Uninstall",()=>UninstallPortable(package));
  package.Uninstall.Background=B("#A63146");
  package.Uninstall.Visibility=Visibility.Collapsed;
  System.Windows.Automation.AutomationProperties.SetName(package.Uninstall,"Uninstall "+package.Title);
  package.Cancel = Btn("Cancel",() => { if(activePortablePackage==package) portableJob.Cancel(); });
  package.IconTile=new ContentControl{Content=IconText(0xE8B7,17,accent),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  Row(package.Title,"Portable download",Buttons(package.Install,package.Uninstall,package.Cancel),0xE8B7,package.IconTile);
  try {
   var folders=PortableFolders(Path.Combine(test?preview:Data,"Portable Apps"),package);
   package.Uninstall.Visibility=folders.Length!=0?Visibility.Visible:Visibility.Collapsed;
   var target=folders.Where(Plain).OrderByDescending(Directory.GetCreationTimeUtc)
    .Select(dir=>Path.Combine(dir,package.Launcher)).FirstOrDefault(File.Exists);
   if(target!=null)ShowPortableIcon(package,target);
  }catch(IOException){}catch(UnauthorizedAccessException){}
  package.StatusPanel = Stack();
  package.Progress = Place(package.StatusPanel,new ProgressBar{Height=6,Minimum=0,Maximum=1,Foreground=B(secondary)});
  package.StatusText = Place(package.StatusPanel,T("",12,Muted,false,true));
  package.StatusText.Margin = M(0,7,0,4);
  Add(package.StatusPanel);
  DrawPortableState();
 }

 static void ShowPortableIcon(DriverPackage package,string target){
  package.InstalledLauncher=target;
  package.Install.Content="Open";
  package.Uninstall.Visibility=Visibility.Visible;
  System.Windows.Automation.AutomationProperties.SetName(package.Install,"Open "+package.Title);
  if(package.IconTile==null)return;
  try{
   using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(target)){
    if(icon==null)return;
    var source=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
    source.Freeze();
    package.IconTile.Content=new Image{Source=source,Width=24,Height=24};
   }
  }catch(System.ComponentModel.Win32Exception){}catch(ArgumentException){}catch(IOException){}
 }
 void DrawPortableState() {
  if(page!="Drivers") return;
  foreach(var package in driverPackages.Where(item=>item.Progress!=null)) {
   bool working = activePortablePackage==package;
   package.Install.IsEnabled = portableJob==null&&!removingPortable;
   package.Uninstall.IsEnabled = portableJob==null&&!removingPortable;
   package.Cancel.Visibility = working ? Visibility.Visible : Visibility.Collapsed;
   package.Progress.Visibility = working ? Visibility.Visible : Visibility.Collapsed;
   package.Progress.IsIndeterminate = working && package.Fraction<0;
   if(package.Fraction>=0) package.Progress.Value = Math.Min(1,package.Fraction);
   package.StatusText.Text = package.Status;
   package.StatusPanel.Visibility = working||package.Status.Length!=0 ? Visibility.Visible : Visibility.Collapsed;
  }
 }

 static void EnsurePortableTree(string folder,bool clearReadOnly=false){
  if(!Plain(folder))throw new IOException("A portable folder is linked.");
  foreach(string path in Directory.EnumerateFileSystemEntries(folder)){
   var attributes=File.GetAttributes(path);
   if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("The portable folder contains a linked file or folder.");
   if((attributes&FileAttributes.Directory)!=0)EnsurePortableTree(path,clearReadOnly);
   else if(clearReadOnly&&(attributes&FileAttributes.ReadOnly)!=0)File.SetAttributes(path,attributes&~FileAttributes.ReadOnly);
  }
  if(clearReadOnly){
   var attributes=File.GetAttributes(folder);
   if((attributes&FileAttributes.ReadOnly)!=0)File.SetAttributes(folder,attributes&~FileAttributes.ReadOnly);
  }
 }

 static void RemovePortableCopies(string root,string desktop,DriverPackage package){
  root=Path.GetFullPath(root);
  var folders=PortableFolders(root,package);
  foreach(var folder in folders){
   if(!string.Equals(Path.GetDirectoryName(Path.GetFullPath(folder)),root,StringComparison.OrdinalIgnoreCase))
    throw new IOException("The portable folder is outside the Toolbox apps directory.");
   EnsurePortableTree(folder);
  }
  var prefixes=folders.Select(folder=>folder+Path.DirectorySeparatorChar).ToArray();
  foreach(var process in Process.GetProcesses()){
   using(process){
    string executable;
    try{executable=process.MainModule.FileName;}
    catch(InvalidOperationException){continue;}
    catch(System.ComponentModel.Win32Exception){continue;}
    if(!prefixes.Any(prefix=>executable.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)))continue;
    try{process.Kill();if(!process.WaitForExit(5000))throw new IOException("The portable process did not exit.");}
    catch(InvalidOperationException){if(!process.HasExited)throw;}
   }
  }
  var targets=folders.Select(folder=>Path.Combine(folder,package.Launcher)).ToArray();
  if(Directory.Exists(desktop)){
   object shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
   try{
    foreach(var link in Directory.EnumerateFiles(desktop,package.Shortcut+"*.lnk")){
     object shortcut=null;
     try{
      shortcut=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});
      var target=Convert.ToString(shortcut.GetType().InvokeMember("TargetPath",BindingFlags.GetProperty,null,shortcut,null));
      if(!targets.Contains(target,StringComparer.OrdinalIgnoreCase))continue;
      File.Delete(link);
      SHChangeNotify(4,5,link,IntPtr.Zero);
     }finally{if(shortcut!=null)Marshal.ReleaseComObject(shortcut);}
    }
   }finally{Marshal.ReleaseComObject(shell);}
  }
  foreach(var folder in folders){EnsurePortableTree(folder,true);Directory.Delete(folder,true);}
 }

 async void UninstallPortable(DriverPackage package){
  if(test||removingPortable||portableJob!=null)return;
  if(!Ask("Uninstall "+package.Title+"?\n\nToolbox will force-close running portable copies and delete their Toolbox folders and desktop shortcuts, including settings stored in those folders."))return;
  removingPortable=true;activeJobs++;
  package.Status="Removing portable app…";DrawPortableState();
  try{
   var root=Path.Combine(Data,"Portable Apps");
   var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
   await Task.Run(()=>RemovePortableCopies(root,desktop,package));
   package.Status="Portable app removed.";
   Log(package.Title+" portable files and shortcuts removed.");
  }catch(Exception ex){
   package.Status="Removal incomplete. "+ex.Message;
   Log(package.Status);
  }finally{
   removingPortable=false;activeJobs--;
   if(page=="Drivers"&&!graphicsDriversTab)Go("Drivers");
  }
 }

 async void InstallPortable(DriverPackage package) {
  if((test&&!TestingDriverDownload) || portableJob!=null || removingPortable) return;
  var job = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
  job.CancelAfter(TimeSpan.FromMinutes(15));
  portableJob = job;
  activePortablePackage = package;
  activeJobs++;
  package.Status = "Preparing portable package…";
  package.Fraction = -1;
  DrawPortableState();
  var progress = new Progress<Tuple<string,double>>(update => {
   if(portableJob!=job) return;
   package.Status = update.Item1;
   package.Fraction = update.Item2;
   DrawPortableState();
  });
  string root = Path.Combine(test?preview:Data,"Portable Apps");
  string staging = null, published = null;
  try {
   Directory.CreateDirectory(root);
   if(!Plain(root)) throw new IOException("The portable apps folder is linked.");
   string desktop = test?preview:Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
   if(string.IsNullOrEmpty(desktop) || !Directory.Exists(desktop)) throw new IOException("Your desktop folder is unavailable.");
   staging = Path.Combine(root,Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(staging);
   string stagePath = staging;
   var app = await Task.Run(() => PreparePortable(new Uri(package.Url),package.Sha256,null,stagePath,progress,job.Token,package),job.Token);
   job.Token.ThrowIfCancellationRequested();
   package.Status = "Creating desktop shortcut…";
   DrawPortableState();
   string folder = Path.Combine(root,package.Shortcut + " " + app.Item1.Substring(0,12) + " " + Path.GetFileName(staging).Substring(0,8));
   Directory.Move(Path.Combine(staging,"app"),folder);
   published = folder;
   string target = Path.Combine(folder,app.Item2);
   var shortcut = CreatePortableShortcut(desktop,target,package.Shortcut);
   published = null;
   ShowPortableIcon(package,target);
   package.Status = "Ready. Open " + Path.GetFileNameWithoutExtension(shortcut) + " from your desktop.";
   Log(package.Title+" extracted to " + folder);
  } catch(Exception ex) {
   package.Status = job.IsCancellationRequested ? "Download or extraction stopped." : "Could not prepare "+package.Title+". " + ConnectionProblem(ex);
   Log(package.Status);
  } finally {
   foreach(string path in new[]{staging,published}) {
    if(path==null || !Directory.Exists(path)) continue;
    try { Directory.Delete(path,true); } catch(IOException) {} catch(UnauthorizedAccessException) {}
   }
   portableJob = null;
   activePortablePackage = null;
   activeJobs--;
   job.Dispose();
   DrawPortableState();
  }
 }

 static async Task<Tuple<string,string>> PreparePortable(Uri url,string expected,string localFile,string staging,IProgress<Tuple<string,double>> progress,CancellationToken token,DriverPackage package=null) {
  string archive = Path.Combine(staging,package==null?"package.zip":"package.7z");
  if(url!=null) {
   using(var client = new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false})) {
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("InsanityToolbox/1.0");
    for(int hop=0; ; hop++) {
     if(hop>5 || !WebSource(url)) throw new IOException("The package source redirected to an unsupported address.");
     using(var response = await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token)) {
      if((int)response.StatusCode>=300 && (int)response.StatusCode<400 && response.Headers.Location!=null) {
       url = new Uri(url,response.Headers.Location);
       continue;
      }
      response.EnsureSuccessStatusCode();
      if(response.StatusCode!=System.Net.HttpStatusCode.OK) throw new IOException("The server did not return the complete archive.");
      long? size = response.Content.Headers.ContentLength;
      if(size>PortableDownloadLimit) throw new IOException("The archive exceeds the 256 MB download limit.");
      using(var input = await response.Content.ReadAsStreamAsync())
      using(token.Register(()=>input.Dispose()))
       await SaveTransfer(input,size,archive,token,done => {
        if(done>PortableDownloadLimit) throw new IOException("The archive exceeds the 256 MB download limit.");
        if(done/81920%16==0 || size==done)
         progress.Report(Tuple.Create("Downloading · " + Bytes(done),size>0 ? (double)done/size.Value : -1));
       });
      break;
     }
    }
   }
  } else {
   using(var file = File.OpenRead(localFile)) {
    if(file.Length>PortableDownloadLimit) throw new IOException("The archive exceeds the 256 MB limit.");
    await SaveTransfer(file,file.Length,archive,token,_=>{});
   }
  }
  progress.Report(Tuple.Create("Checking SHA-256…",-1.0));
  string actual;
  using(var input = File.OpenRead(archive))
  using(var sha = SHA256.Create()) actual = BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();
  if(expected!=null && !string.Equals(expected,actual,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The package checksum did not match.");
  token.ThrowIfCancellationRequested();
  string output=Path.Combine(staging,"app");
  string launcher=package!=null
   ? await ExtractDriverArchive(package,archive,output,progress,token)
   : ExtractPortable(archive,output,progress,token);
  return Tuple.Create(actual,launcher);
 }

 // Igor Pavlov's public-domain LZMA SDK 26.06, bin/x64/7zr.exe.
 const string BundledExtractorHash="FE66E92B57B88A80585D50E194572B33EDDE4A4AF8A0D33E83801F9FA37E8A4E";
 static string StagePortableExtractor(string staging) {
  string path=Path.Combine(staging,"7zr.exe");
  using(var input=typeof(Toolbox).Assembly.GetManifestResourceStream("PortableExtractor")) {
   if(input==null) throw new IOException("The bundled archive extractor is missing.");
   using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)) {
    input.CopyTo(file);
    file.Position=0;
    using(var sha=SHA256.Create()) {
     var hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
     if(hash!=BundledExtractorHash) throw new IOException("The bundled archive extractor failed verification.");
    }
   }
  }
  return path;
 }

 static async Task<string> ExtractDriverArchive(DriverPackage package,string archive,string output,IProgress<Tuple<string,double>> progress,CancellationToken token) {
  string extractor=StagePortableExtractor(Path.GetDirectoryName(archive));
  // PreparePortable verified the SHA-256 of the inspected archive before reaching this branch.
  Directory.CreateDirectory(output);
  progress.Report(Tuple.Create("Extracting the portable package…",-1.0));
  var password=package.Password.Length==0 ? "" : Q("-p"+package.Password)+" ";
  var args="x -t7z -bd -y "+password+Q("-o"+output)+" -- "+Q(archive);
  using(var process=Process.Start(new ProcessStartInfo(extractor,args){
   UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true,
   WorkingDirectory=Path.GetDirectoryName(extractor)
  })) {
   var stdout=process.StandardOutput.ReadToEndAsync();
   var stderr=process.StandardError.ReadToEndAsync();
   using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)) {
    timeout.CancelAfter(TimeSpan.FromMinutes(2));
    try {
     while(!process.HasExited) await Task.Delay(100,timeout.Token);
    } catch(OperationCanceledException) {
     try { if(!process.HasExited) process.Kill(); } catch(InvalidOperationException) {}
     process.WaitForExit(3000);
     throw;
    }
    if(process.ExitCode!=0) throw new IOException("7-Zip extraction failed. "+Cut(await stderr+" "+await stdout,230));
    await Task.WhenAll(stdout,stderr);
   }
  }
  string launcher=package.Launcher;
  string target=Path.Combine(output,launcher);
  if(!File.Exists(target)) throw new InvalidDataException("The portable launcher is missing.");
  foreach(var file in Directory.EnumerateFiles(output,"*",SearchOption.AllDirectories)) {
   token.ThrowIfCancellationRequested();
   if(string.Equals(Path.GetExtension(file),".lnk",StringComparison.OrdinalIgnoreCase)) {
    File.Delete(file);
    continue;
   }
   MarkPortableFile(file);
  }
  return launcher;
 }

 static string ExtractPortable(string archive,string output,IProgress<Tuple<string,double>> progress,CancellationToken token) {
  Directory.CreateDirectory(output);
  using(var zip = ZipFile.OpenRead(archive)) {
   if(zip.Entries.Count>12000) throw new InvalidDataException("Too many entries in the ZIP.");
   long size=0, done=0;
   foreach(var entry in zip.Entries) {
    if(entry.Length>PortableExtractLimit-size) throw new InvalidDataException("Extracted files exceed the 1 GB limit.");
    size += entry.Length;
   }
   var launchers = zip.Entries.Where(e=>string.Equals(e.Name,"DriverBooster.exe",StringComparison.OrdinalIgnoreCase)).ToArray();
   if(launchers.Length!=1) throw new InvalidDataException("The ZIP must contain exactly one DriverBooster.exe.");
   string launcher = null;
   int entries = 0;
   foreach(var entry in zip.Entries) {
    token.ThrowIfCancellationRequested();
    string name = entry.FullName.Replace('/','\\');
    var parts = name.TrimEnd('\\').Split('\\');
    if(parts.Any(p=>p.Length==0 || p=="." || p==".." || p.EndsWith(".") || p.EndsWith(" ") ||
     p.IndexOfAny(Path.GetInvalidFileNameChars())>=0 ||
     Regex.IsMatch(p,@"\A(?:con|nul|prn|aux|com[0-9¹²³]|lpt[0-9¹²³]) *(?:\.|\z)",RegexOptions.IgnoreCase)))
     throw new InvalidDataException("The ZIP contains an unsafe file name.");
    string target = Path.GetFullPath(Path.Combine(output,name));
    if(!target.StartsWith(output+"\\",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("The ZIP contains a path outside the destination.");
    if(name.EndsWith("\\")) {
     Directory.CreateDirectory(target);
     continue;
    }
    Directory.CreateDirectory(Path.GetDirectoryName(target));
    using(var input = entry.Open())
    using(var file = new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
     byte[] buffer = new byte[81920];
     long written=0;
     int read;
     while((read=input.Read(buffer,0,buffer.Length))>0) {
      token.ThrowIfCancellationRequested();
      written+=read;
      if(written>entry.Length) throw new InvalidDataException("Unexpected extracted file size.");
      file.Write(buffer,0,read);
     }
     if(written!=entry.Length) throw new InvalidDataException("The ZIP entry was incomplete.");
    }
    MarkPortableFile(target);
    if(entry==launchers[0]) launcher=target.Substring(output.Length+1);
    done+=entry.Length;
    if(++entries%8==1 || done==size) progress.Report(Tuple.Create("Extracting · " + Bytes(done),size>0?(double)done/size:-1));
   }
   return launcher;
  }
 }

 static void MarkPortableFile(string path) {
  var attributes=File.GetAttributes(path);
  bool readOnly=(attributes&FileAttributes.ReadOnly)!=0;
  if(readOnly) File.SetAttributes(path,attributes&~FileAttributes.ReadOnly);
  try {
   using(var mark = CreateFile(path+":Zone.Identifier",0x40000000,0,IntPtr.Zero,2,0x80,IntPtr.Zero)) {
    if(mark.IsInvalid) throw new IOException("Could not add the Windows download zone to "+Path.GetFileName(path)+".",
     new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
    using(var stream = new FileStream(mark,FileAccess.Write)) {
     var bytes = Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");
     stream.Write(bytes,0,bytes.Length);
    }
   }
  } finally {
   if(readOnly) File.SetAttributes(path,attributes);
  }
 }

 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
 static extern void SHChangeNotify(uint eventId,uint flags,string path,IntPtr unused);
 static string CreatePortableShortcut(string desktop,string target,string shortcutName=PortableShortcutName) {
  string dest = Path.Combine(desktop,shortcutName+".lnk");
  int i=2;
  while(File.Exists(dest)) dest=Path.Combine(desktop,shortcutName+" "+i++ +".lnk");
  string temporary = Path.Combine(desktop,Guid.NewGuid().ToString("N")+".lnk");
  object shell = null, shortcut = null;
  try {
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
   shortcut=shell.GetType().InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{temporary});
   var type=shortcut.GetType();
   foreach(var entry in new[]{Tuple.Create("TargetPath",target),Tuple.Create("WorkingDirectory",Path.GetDirectoryName(target)),Tuple.Create("IconLocation",target+",0")})
    type.InvokeMember(entry.Item1,BindingFlags.SetProperty,null,shortcut,new object[]{entry.Item2});
   type.InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);
   File.Move(temporary,dest);
   SHChangeNotify(2,5,dest,IntPtr.Zero);
  } finally {
   if(shortcut!=null) Marshal.ReleaseComObject(shortcut);
   if(shell!=null) Marshal.ReleaseComObject(shell);
   if(File.Exists(temporary)) File.Delete(temporary);
  }
  return dest;
 }

 static async Task TestPortablePackage() {
  string folder = Path.Combine(preview,"portable-" + Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  try {
   string archive = Path.Combine(folder,"fixture.zip");
   using(var zip = ZipFile.Open(archive,ZipArchiveMode.Create))
   using(var file = zip.CreateEntry("Portable/DriverBooster.exe").Open()) file.WriteByte(77);
   var progress = new Progress<Tuple<string,double>>();
   var app = await PreparePortable(null,null,archive,folder,progress,CancellationToken.None);
   string launcher = Path.Combine(folder,"app",app.Item2);
   var shortcut = CreatePortableShortcut(folder,launcher);
   Expect(File.Exists(launcher) && File.Exists(shortcut),"Portable archive and shortcut");
   using(var zone = CreateFile(launcher+":Zone.Identifier",0x80000000,1,IntPtr.Zero,3,0x80,IntPtr.Zero)) {
    Expect(!zone.IsInvalid,"Portable download zone");
    using(var reader = new StreamReader(new FileStream(zone,FileAccess.Read)))
     Expect(reader.ReadToEnd().Contains("ZoneId=3"),"Portable Internet zone");
   }
   string bad = Path.Combine(folder,"wrong-hash");
   Directory.CreateDirectory(bad);
   bool rejected = false;
   try { await PreparePortable(null,new string('0',64),archive,bad,progress,CancellationToken.None); }
   catch(InvalidDataException ex) { rejected = ex.Message.Contains("checksum"); }
   Expect(rejected,"Portable checksum mismatch");
   using(var zip = ZipFile.Open(archive,ZipArchiveMode.Update))
   using(var file = zip.CreateEntry("../outside.txt").Open()) file.WriteByte(1);
   rejected = false;
   try { ExtractPortable(archive,Path.Combine(folder,"unsafe"),progress,CancellationToken.None); }
   catch(InvalidDataException ex) { rejected = ex.Message.Contains("unsafe"); }
   Expect(rejected&&!File.Exists(Path.Combine(folder,"outside.txt")),"Portable ZIP traversal");
  } finally {
   Directory.Delete(folder,true);
  }
 }
}
