using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

partial class Toolbox {
 static readonly string[] InstancePages={null,"Drivers","Internet & DNS","Windows & Gaming"};

 static int RequestedPage(string[] args) {
  if(args.Contains("--tweaks")) return 3;
  if(args.Contains("--network")) return 2;
  if(args.Contains("--drivers")) return 1;
  return 0;
 }

 [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
 [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr hwnd,bool invert);

 static void GrantExistingWindowFocus() {
  using(var self=Process.GetCurrentProcess())
  foreach(var candidate in Process.GetProcessesByName(self.ProcessName)) {
   using(candidate) {
    try {
     if(candidate.Id!=self.Id&&candidate.SessionId==self.SessionId&&
      string.Equals(candidate.MainModule.FileName,self.MainModule.FileName,StringComparison.OrdinalIgnoreCase))
      AllowSetForegroundWindow(candidate.Id);
    }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   }
  }
 }

 static string InstanceName() {
  using(var user=WindowsIdentity.GetCurrent()) return @"Local\Insanity.Toolbox."+user.User.Value;
 }

 static bool AcquireInstance(Mutex gate,int timeout) {
  try{return gate.WaitOne(timeout);}
  catch(AbandonedMutexException){return true;}
 }

 static int RunSingleInstance(string[] args) {
  int requested=RequestedPage(args);
  string name=InstanceName();
  using(var gate=new Mutex(false,name)) {
   bool owned=AcquireInstance(gate,args.Contains("--administrator-restart")&&admin?17500:0);
   if(!owned) {
    GrantExistingWindowFocus();
    // The first launch may still be creating its activation events.
    for(int i=0;i<30;i++) {
     EventWaitHandle activated;
     if(EventWaitHandle.TryOpenExisting(name+".Open"+requested,out activated)){
      using(activated) activated.Set();
      return 0;
     }
     if(AcquireInstance(gate,50)){owned=true;break;}
    }
    if(!owned) return 0;
   }
   var signals=new EventWaitHandle[InstancePages.Length];
   var registrations=new RegisteredWaitHandle[signals.Length];
   try {
    var app=CreateToolboxApplication();
    int pending=requested;
    for(int i=0;i<signals.Length;i++) {
     int index=i;
     signals[i]=new EventWaitHandle(false,EventResetMode.AutoReset,name+".Open"+i);
     registrations[i]=ThreadPool.RegisterWaitForSingleObject(signals[i],(state,timedOut)=>{
      if(app.Dispatcher.HasShutdownStarted)return;
      app.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(()=>{
       var current=app.MainWindow as Toolbox;
       if(current==null){
        if(index!=0) pending=index;
        if(app.MainWindow!=null) app.MainWindow.Activate();
        return;
       }
       current.ActivateExistingToolbox(InstancePages[index]);
      }));
     },null,Timeout.Infinite,false);
    }
    return RunWithStartupWindow(app,()=>InstancePages[pending],args.Contains("--first-sign-in"));
   }finally {
    foreach(var registration in registrations) if(registration!=null) registration.Unregister(null);
    foreach(var signal in signals) if(signal!=null) signal.Dispose();
    gate.ReleaseMutex();
   }
  }
 }

 void ActivateExistingToolbox(string destination) {
  var modal=OwnedWindows.OfType<Window>().FirstOrDefault(window=>window.IsVisible&&window.IsActive)
   ?? OwnedWindows.OfType<Window>().FirstOrDefault(window=>window.IsVisible);
  if(modal!=null){
   if(!modal.Activate()) FlashWindow(new WindowInteropHelper(modal).Handle,true);
   return;
  }
  if(!IsVisible) Show();
  if(WindowState==WindowState.Minimized) WindowState=WindowState.Normal;
  if(!Activate()) FlashWindow(new WindowInteropHelper(this).Handle,true);
  if(destination!=null&&destination!=page) Go(destination);
 }
}
