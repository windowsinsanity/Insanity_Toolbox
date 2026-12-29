using System;
using System.Collections.Generic;
using System.IO;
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
 static int RunWithStartupWindow(Application app,Func<string> startingPage) {
  app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
  ProgressBar progress;
  Window startup=CreateStartupWindow(out progress);
  app.Startup+=async (sender,args)=>{
   try {
    startup.Show();
    // Let WPF paint the splash before constructing the dashboard.
    await app.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);
    var filled=new TaskCompletionSource<bool>();
    var fill=new DoubleAnimation(0,100,TimeSpan.FromSeconds(5));
    fill.Completed+=(s,e)=>filled.TrySetResult(true);
    progress.BeginAnimation(ProgressBar.ValueProperty,fill);
    await filled.Task;
    progress.BeginAnimation(ProgressBar.ValueProperty,null);
    progress.Value=100;
    await app.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);
    await Task.Delay(120);
    var shell=new Toolbox(startingPage());
    app.DispatcherUnhandledException+=(o,e)=>{shell.Error(e.Exception);e.Handled=true;};
    app.MainWindow=shell;
    app.ShutdownMode=ShutdownMode.OnMainWindowClose;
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

 static Window CreateStartupWindow(out ProgressBar progress) {
  var window=new Window {
   Title="Opening Insanity Toolbox",Width=500,Height=440,WindowStartupLocation=WindowStartupLocation.CenterScreen,
   WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,
   ShowInTaskbar=false,Topmost=true,FontFamily=new FontFamily("Segoe UI"),UseLayoutRounding=true
  };
  var layout=Stack();
  layout.Width=378;
  layout.HorizontalAlignment=HorizontalAlignment.Center;
  var logo=Place(layout,CreateStartupLogo(window));
  logo.Margin=M(0,-12,0,-4);
  Place(layout,T("INSANITY TOOLBOX",29,TextColor,true)).HorizontalAlignment=HorizontalAlignment.Center;
  var version=Place(layout,T(Version,12,"#AD92FF",true));
  version.HorizontalAlignment=HorizontalAlignment.Center;
  version.Margin=M(0,4,0,0);
  progress=Place(layout,new ProgressBar {
   Height=8,Minimum=0,Maximum=100,Value=0,Template=CreateGlowingProgressTemplate()
  });
  progress.Margin=M(0,27,0,12);
  System.Windows.Automation.AutomationProperties.SetAutomationId(progress,"StartupProgress");
  System.Windows.Automation.AutomationProperties.SetName(progress,"Startup progress");
  var caption=Place(layout,Cols(-1,0));
  Place(caption,T("Starting up…",12,Muted));
  var percent=Place(caption,T("0%",13,TextColor,true),1);
  percent.SetBinding(TextBlock.TextProperty,new Binding("Value"){Source=progress,StringFormat="{0:0}%"});
  var panel=Box(layout,Base,24,18,"#35384E");
  panel.Background=new RadialGradientBrush {
   Center=new Point(.5,.27),GradientOrigin=new Point(.5,.23),RadiusX=.76,RadiusY=.79,
   GradientStops=new GradientStopCollection {
    new GradientStop(C("#19182F"),0),new GradientStop(C("#10101F"),.53),new GradientStop(C("#080A12"),1)
   }
  };
  window.Content=panel;
  return window;
 }

 static ControlTemplate CreateGlowingProgressTemplate() {
  var track=new FrameworkElementFactory(typeof(Grid),"PART_Track");
  var background=new FrameworkElementFactory(typeof(Border));
  background.SetValue(Border.BackgroundProperty,B("#272943"));
  background.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));
  track.AppendChild(background);

  var fill=new FrameworkElementFactory(typeof(Border),"PART_Indicator");
  fill.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Left);
  fill.SetValue(Border.CornerRadiusProperty,new CornerRadius(4));
  fill.SetValue(Border.BackgroundProperty,Blend("#A681FF","#69E9FF"));
  var halo=new DropShadowEffect{Color=C("#8F9CFF"),ShadowDepth=0,BlurRadius=16,Opacity=.95};
  halo.Freeze();
  fill.SetValue(UIElement.EffectProperty,halo);
  track.AppendChild(fill);
  return new ControlTemplate(typeof(ProgressBar)){VisualTree=track};
 }

 static Image CreateStartupLogo(Window window) {
  const int pixels=272;
  var artwork=new Image{Width=pixels,Height=pixels,HorizontalAlignment=HorizontalAlignment.Center};
  var frames=new List<BitmapSource>();
  var delays=new List<TimeSpan>();
  using(var source=typeof(Toolbox).Assembly.GetManifestResourceStream("StartupLogo"))
  using(var gif=System.Drawing.Image.FromStream(source)) {
   var dimension=System.Drawing.Imaging.FrameDimension.Time;
   var timing=Array.IndexOf(gif.PropertyIdList,0x5100)>=0?gif.GetPropertyItem(0x5100).Value:new byte[0];
   int count=SystemParameters.ClientAreaAnimation?gif.GetFrameCount(dimension):1;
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
      frames.Add(BitmapFrame.Create(png,BitmapCreateOptions.None,BitmapCacheOption.OnLoad));
     }
    }
    int centiseconds=timing.Length>=(i+1)*4?BitConverter.ToInt32(timing,i*4):10;
    delays.Add(TimeSpan.FromMilliseconds(Math.Max(20,centiseconds*10)));
   }
  }
  artwork.Source=frames[0];
  if(frames.Count>1) {
   int current=0;
   var timer=new DispatcherTimer(DispatcherPriority.Render){Interval=delays[0]};
   timer.Tick+=(s,e)=>{
    current=(current+1)%frames.Count;
    artwork.Source=frames[current];
    timer.Interval=delays[current];
   };
   window.Loaded+=(s,e)=>timer.Start();
   window.Closed+=(s,e)=>timer.Stop();
  }
  return artwork;
 }
}
