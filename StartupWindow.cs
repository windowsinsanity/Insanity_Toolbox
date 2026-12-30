using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

partial class Toolbox {
 static int RunWithStartupWindow(Application app,Func<string> startingPage,bool firstSignIn) {
  app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
  ProgressBar progress;
  TextBlock updateStatus;
  Window startup=CreateStartupWindow(out progress,out updateStatus);
  using(var stop=new CancellationTokenSource()){
  app.Exit+=(sender,args)=>stop.Cancel();
  app.Startup+=async (sender,args)=>{
   try {
    startup.Show();
    // Let WPF paint the splash before constructing the dashboard.
    await app.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);
    var filled=new TaskCompletionSource<bool>();
    var readyToShowResult=new TaskCompletionSource<bool>();
    RoutedPropertyChangedEventHandler<double> onProgress=(s,e)=>{
     if(e.NewValue>=70)readyToShowResult.TrySetResult(true);
    };
    progress.ValueChanged+=onProgress;
    var fill=new DoubleAnimation(0,100,TimeSpan.FromSeconds(5));
    fill.Completed+=(s,e)=>filled.TrySetResult(true);
    progress.BeginAnimation(ProgressBar.ValueProperty,fill);
    var releaseCheck=FetchReleaseDetails(Version,stop.Token);
    await Task.WhenAny(readyToShowResult.Task,filled.Task);
    progress.ValueChanged-=onProgress;
    if(await Task.WhenAny(filled.Task,releaseCheck)==releaseCheck){
     if(releaseCheck.Status==TaskStatus.RanToCompletion)ShowStartupUpdateResult(updateStatus,releaseCheck.Result);
     else updateStatus.Text="Update check unavailable";
    }
    await filled.Task;
    progress.BeginAnimation(ProgressBar.ValueProperty,null);
    progress.Value=100;
    await app.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);
    await Task.Delay(120);
    var shell=new Toolbox(startingPage(),releaseCheck);
    app.DispatcherUnhandledException+=(o,e)=>{shell.Error(e.Exception);e.Handled=true;};
    app.MainWindow=shell;
    app.ShutdownMode=ShutdownMode.OnMainWindowClose;
    if(firstSignIn) shell.ContentRendered+=(renderedWindow,rendered)=>{
     try {
      Directory.CreateDirectory(Data);
      File.WriteAllText(FirstSignInMarker,string.Empty);
     }catch(IOException ex){Log(ex.Message);}catch(UnauthorizedAccessException ex){Log(ex.Message);}
    };
    shell.Show();
    startup.Close();
    shell.Activate();
   } catch(Exception error) {
    if(startup.IsVisible) startup.Close();
    Fail(error);
    app.Shutdown(1);
   }
  };
  return app.Run();
  }
 }

 static void ShowStartupUpdateResult(TextBlock status,ToolboxRelease release){
  status.Text=StartupUpdateLabel(release);
  status.Foreground=B(release==null?Muted:Green);
 }

 static Window CreateStartupWindow(out ProgressBar progress,out TextBlock updateStatus) {
  var window=new Window {
   Title="Opening Insanity Toolbox",Width=505,Height=148,WindowStartupLocation=WindowStartupLocation.CenterScreen,
   WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,
   ShowInTaskbar=false,Topmost=true,FontFamily=new FontFamily("Segoe UI"),UseLayoutRounding=true
  };
  var layout=Cols(136,-1);
  var logoPanel=Place(layout,Box(CreateBlinkingLogo(116),"#151727",0,0,null));
  logoPanel.CornerRadius=new CornerRadius(12,0,0,12);
  logoPanel.BorderBrush=B("#2E2D48");
  logoPanel.BorderThickness=M(0,0,1,0);
  logoPanel.Background=new RadialGradientBrush(C("#24203D"),C("#151727")){
   Center=new Point(.45,.46),GradientOrigin=new Point(.44,.42),RadiusX=.78,RadiusY=.74
  };
  var content=Place(layout,Stack(),1);
  content.Margin=M(24,0,24,0);
  Place(content,T("INSANITY TOOLBOX",22,TextColor,true));
  var versionLine=Place(content,Stack(true));
  versionLine.Margin=M(0,5,0,0);
  Place(versionLine,T("Version",12.5,Muted,true));
  Place(versionLine,T(": V."+Version.TrimStart('v','.')+"  |  ",12.5,Muted,true));
  updateStatus=Place(versionLine,T("Checking for updates…",12.5,Muted));
  progress=Place(content,new ProgressBar {
   Height=6,Minimum=0,Maximum=100,Value=0,Template=CreateGlowingProgressTemplate()
  });
  progress.Margin=M(0,14,0,8);
  System.Windows.Automation.AutomationProperties.SetAutomationId(progress,"StartupProgress");
  System.Windows.Automation.AutomationProperties.SetName(progress,"Startup progress");
  var percent=Place(content,T("0%",13,TextColor,true));
  percent.HorizontalAlignment=HorizontalAlignment.Right;
  percent.SetBinding(TextBlock.TextProperty,new Binding("Value"){Source=progress,StringFormat="{0:0}%"});
  window.Content=Box(layout,"#101321",0,13,"#303347");
  return window;
 }

 static ControlTemplate CreateGlowingProgressTemplate() {
  var track=new FrameworkElementFactory(typeof(Grid),"PART_Track");
  var background=new FrameworkElementFactory(typeof(Border));
  background.SetValue(Border.BackgroundProperty,B("#272942"));
  background.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));
  track.AppendChild(background);

  var fill=new FrameworkElementFactory(typeof(Border),"PART_Indicator");
  fill.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);
  fill.SetValue(Border.CornerRadiusProperty,new CornerRadius(3));
  fill.SetValue(Border.BackgroundProperty,Blend("#2ACBAD","#9BFFE6"));
  var halo=new DropShadowEffect{Color=C("#35E9BF"),ShadowDepth=0,BlurRadius=14,Opacity=.88};
  halo.Freeze();
  fill.SetValue(UIElement.EffectProperty,halo);
  track.AppendChild(fill);
  return new ControlTemplate(typeof(ProgressBar)){VisualTree=track};
 }

 sealed class LogoFrames {
  public readonly List<BitmapSource> Images=new List<BitmapSource>();
  public readonly List<double> Delays=new List<double>();
 }
 static readonly Lazy<LogoFrames> brandFrames=new Lazy<LogoFrames>(ReadLogoFrames);

 static LogoFrames ReadLogoFrames() {
  const int pixels=232;
  var frames=new LogoFrames();
  using(var source=typeof(Toolbox).Assembly.GetManifestResourceStream("StartupLogo"))
  using(var gif=System.Drawing.Image.FromStream(source)) {
   var dimension=System.Drawing.Imaging.FrameDimension.Time;
   var timing=Array.IndexOf(gif.PropertyIdList,0x5100)>=0?gif.GetPropertyItem(0x5100).Value:new byte[0];
   int count=gif.GetFrameCount(dimension);
   for(int i=0;i<count;i++) {
    gif.SelectActiveFrame(dimension,i);
    using(var frame=new System.Drawing.Bitmap(pixels,pixels,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) {
     using(var graphics=System.Drawing.Graphics.FromImage(frame)) {
      graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
      graphics.DrawImage(gif,0,0,pixels,pixels);
     }
     using(var png=new MemoryStream()) {
      frame.Save(png,System.Drawing.Imaging.ImageFormat.Png);
      png.Position=0;
      var still=BitmapFrame.Create(png,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
      still.Freeze();
      frames.Images.Add(still);
     }
    }
    int centiseconds=timing.Length>=(i+1)*4?BitConverter.ToInt32(timing,i*4):10;
    frames.Delays.Add(Math.Max(20,centiseconds*10));
   }
  }
  return frames;
 }

 static Image CreateBlinkingLogo(double size) {
  var frames=brandFrames.Value;
  var artwork=new Image{Width=size,Height=size,HorizontalAlignment=HorizontalAlignment.Center,Source=frames.Images[0]};
  if(frames.Images.Count>1&&SystemParameters.ClientAreaAnimation) {
   const int blinkInterval=2000;
   int current=0;
   var clock=new Stopwatch();
   var timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(15)};
   timer.Tick+=(s,e)=>{
    var host=Window.GetWindow(artwork);
    if(host==null||host.WindowState==WindowState.Minimized) return;
    double elapsed=clock.Elapsed.TotalMilliseconds;
    double offset=elapsed%blinkInterval;
    int next=0;
    if(elapsed>=blinkInterval){
     // Frame zero is the resting pose. Keep the GIF's timing within each blink.
     for(int i=1;i<frames.Images.Count;i++){
      if(offset<frames.Delays[i]){next=i;break;}
      offset-=frames.Delays[i];
     }
    }
    if(next!=current){current=next;artwork.Source=frames.Images[current];}
   };
   Action sync=()=>{
    if(artwork.IsLoaded&&artwork.IsVisible&&!timer.IsEnabled){clock.Restart();current=0;artwork.Source=frames.Images[0];timer.Start();}
    else if(!artwork.IsVisible)timer.Stop();
   };
   artwork.Loaded+=(s,e)=>sync();
   artwork.IsVisibleChanged+=(s,e)=>sync();
   artwork.Unloaded+=(s,e)=>timer.Stop();
  }
  return artwork;
 }
}
