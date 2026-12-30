using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class Toolbox {
 void BrandBanner(string label,string title,string subtitle) {
  var banner=Add(new Grid{Height=117},12);
  Place(banner,new DashboardWaveField(C(accent),C(secondary)));
  var columns=Place(banner,Cols(-1,136));
  var text=Place(columns,Stack());
  text.Margin=M(22,0,0,0);
  Place(text,T(label,10.5,accent,true));
  var name=Place(text,T(title,25,TextColor,true));
  name.Margin=M(0,3,0,4);
  Place(text,T(subtitle,12.5,"#C2CBDD"));

  var area=Place(columns,new Grid{Width=125,Height=115,VerticalAlignment=VerticalAlignment.Center},1);
  area.Margin=M(0,0,11,0);
  var tint=C(secondary);
  var glow=new RadialGradientBrush {
   Center=new Point(.5,.5),GradientOrigin=new Point(.5,.5),RadiusX=.49,RadiusY=.49,
   GradientStops=new GradientStopCollection {
    new GradientStop(Color.FromArgb(146,tint.R,tint.G,tint.B),0),
    new GradientStop(Color.FromArgb(51,tint.R,tint.G,tint.B),.48),
    new GradientStop(Color.FromArgb(0,tint.R,tint.G,tint.B),1)
   }
  };
  Place(area,new Border{Background=glow});
  Place(area,new DashboardLogo{Width=112,Height=112,VerticalAlignment=VerticalAlignment.Center});
 }

 sealed class DashboardLogo:FrameworkElement {
  static readonly Rect ArtworkBounds=new Rect(0,0,1000,1000);
  static readonly Geometry EyeCutout=Frozen(new CombinedGeometry(GeometryCombineMode.Exclude,
   new RectangleGeometry(ArtworkBounds),new RectangleGeometry(new Rect(300,398,400,140))));
  static readonly Geometry LeftEye=Frozen(Geometry.Parse("M323,408 Q407,470 473,496 Q423,524 380,524 Q302,524 318,432 Z"));
  static readonly Geometry RightEye=Frozen(Geometry.Parse("M677,408 Q593,470 527,496 Q577,524 620,524 Q698,524 682,432 Z"));
  readonly Stopwatch clock=new Stopwatch();
  readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(32)};

  static Geometry Frozen(Geometry geometry){geometry.Freeze();return geometry;}
  public DashboardLogo(){
   timer.Tick+=(s,e)=>{
    var host=Window.GetWindow(this);
    if(host!=null&&host.WindowState!=WindowState.Minimized)InvalidateVisual();
   };
   Loaded+=(s,e)=>SyncMotion();
   IsVisibleChanged+=(s,e)=>SyncMotion();
   Unloaded+=(s,e)=>{timer.Stop();clock.Stop();};
  }
  void SyncMotion(){
   if(IsLoaded&&IsVisible&&SystemParameters.ClientAreaAnimation){
    if(!timer.IsEnabled){clock.Start();timer.Start();}
   }else{timer.Stop();clock.Stop();}
  }
  static double Ease(double value){return value*value*(3-2*value);}
  public static void EyePose(double seconds,out double gaze,out double openness){
   double t=seconds%4/4;
   gaze=0;
   if(t>=.07&&t<.17)gaze=-23*Ease((t-.07)/.10);
   else if(t>=.17&&t<.37)gaze=-23;
   else if(t>=.37&&t<.50)gaze=-23+46*Ease((t-.37)/.13);
   else if(t>=.50&&t<.72)gaze=23;
   else if(t>=.72&&t<.90)gaze=23*(1-Ease((t-.72)/.18));
   openness=1;
   if(t>=.74&&t<.79)openness=1-.93*Ease((t-.74)/.05);
   else if(t>=.79&&t<.81)openness=.07;
   else if(t>=.81&&t<.85)openness=.07+.93*Ease((t-.81)/.04);
  }
  static void DrawEye(DrawingContext dc,Geometry shape,double pupilX,double highlightX,double shift){
   var pupil=new EllipseGeometry(new Point(pupilX+shift,474),29,29);
   dc.DrawGeometry(Brushes.White,null,new CombinedGeometry(GeometryCombineMode.Exclude,shape,pupil));
   dc.PushClip(shape);
   dc.DrawEllipse(Brushes.White,null,new Point(highlightX+shift,466),8,8);
   dc.Pop();
  }
  protected override void OnRender(DrawingContext dc){
   if(ActualWidth<=0||ActualHeight<=0)return;
   dc.PushTransform(new ScaleTransform(ActualWidth/1000,ActualHeight/1000));
   var face=brandFrames.Value.Images[0];
   if(!SystemParameters.ClientAreaAnimation){dc.DrawImage(face,ArtworkBounds);dc.Pop();return;}
   dc.PushClip(EyeCutout);
   dc.DrawImage(face,ArtworkBounds);
   dc.Pop();
   double gaze,openness;
   EyePose(clock.Elapsed.TotalSeconds,out gaze,out openness);
   dc.PushTransform(new ScaleTransform(1,openness,500,470));
   DrawEye(dc,LeftEye,400,402,gaze);
   DrawEye(dc,RightEye,600,598,gaze);
   dc.Pop();
   dc.Pop();
  }
 }

 sealed class DashboardWaveField:FrameworkElement {
  const int WaveCount=22;
  readonly Pen[] lines=new Pen[WaveCount];
  readonly Brush backdrop;
  readonly Brush waveGlow;
  readonly Pen edge;
  readonly DispatcherTimer frameTimer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(32)};
  readonly Stopwatch clock=new Stopwatch();

  static Color Tint(Color night,Color theme,double weight){
   return Color.FromRgb((byte)(night.R+(theme.R-night.R)*weight),(byte)(night.G+(theme.G-night.G)*weight),(byte)(night.B+(theme.B-night.B)*weight));
  }
  public DashboardWaveField(Color accent,Color end){
   var night=C("#0D131D");
   backdrop=new LinearGradientBrush(new GradientStopCollection{
    new GradientStop(Tint(night,accent,.10),0),
    new GradientStop(Tint(night,accent,.18),.58),
    new GradientStop(Tint(night,end,.25),1)
   },new Point(0,0),new Point(1,.35));
   backdrop.Freeze();
   var bright=Tint(accent,end,.58);
   waveGlow=new RadialGradientBrush(new GradientStopCollection{
    new GradientStop(Color.FromArgb(104,bright.R,bright.G,bright.B),0),
    new GradientStop(Color.FromArgb(41,bright.R,bright.G,bright.B),.57),
    new GradientStop(Color.FromArgb(0,bright.R,bright.G,bright.B),1)
   }){Center=new Point(.89,.37),GradientOrigin=new Point(.89,.37),RadiusX=.36,RadiusY=.67};
   waveGlow.Freeze();
   edge=new Pen(new SolidColorBrush(Tint(night,end,.31)),1);
   edge.Freeze();
   for(int i=0;i<WaveCount;i++){
    var shade=Tint(accent,end,(double)i/(WaveCount-1));
    byte opacity=(byte)(58+143*Math.Sin(Math.PI*i/(WaveCount-1)));
    var ink=new LinearGradientBrush(new GradientStopCollection{
     new GradientStop(Color.FromArgb(0,shade.R,shade.G,shade.B),0),
     new GradientStop(Color.FromArgb((byte)(opacity*.33),shade.R,shade.G,shade.B),.38),
     new GradientStop(Color.FromArgb(opacity,shade.R,shade.G,shade.B),.8),
     new GradientStop(Color.FromArgb((byte)(opacity*.71),shade.R,shade.G,shade.B),1)
    },new Point(0,.5),new Point(1,.5));
    lines[i]=new Pen(ink,i%8==0?1.26:.78);
    lines[i].Freeze();
   }
   frameTimer.Tick+=(s,e)=>{
    var host=Window.GetWindow(this);
    if(host!=null&&host.WindowState!=WindowState.Minimized) InvalidateVisual();
   };
   Loaded+=(s,e)=>SyncMotion();
   IsVisibleChanged+=(s,e)=>SyncMotion();
   Unloaded+=(s,e)=>{frameTimer.Stop();clock.Stop();};
  }
  void SyncMotion(){
   if(IsLoaded&&IsVisible&&SystemParameters.ClientAreaAnimation){
    if(!frameTimer.IsEnabled){clock.Start();frameTimer.Start();}
   }else{
    frameTimer.Stop();
    clock.Stop();
   }
  }
  protected override void OnRender(DrawingContext dc){
   double w=ActualWidth,h=ActualHeight;
   if(w<=0||h<=0)return;
   var bounds=new Rect(.5,.5,Math.Max(0,w-1),Math.Max(0,h-1));
   dc.DrawRoundedRectangle(backdrop,edge,bounds,12,12);
   dc.PushClip(new RectangleGeometry(bounds,12,12));
   dc.DrawRectangle(waveGlow,null,bounds);
   double phase=clock.Elapsed.TotalSeconds*1.05;
   for(int i=0;i<WaveCount;i++){
    double spread=(i-(WaveCount-1)*.5)/(WaveCount-1);
    double shift=Math.Sin(phase+spread*2.4)*.21;
    var trace=new StreamGeometry();
    using(var path=trace.Open()){
     path.BeginFigure(new Point(w*.34,h*(1.08+spread*.12)),false,false);
     path.BezierTo(new Point(w*.57,h*(1.20+spread*.44+shift)),
      new Point(w*.71,h*(.18+spread*.62-shift)),new Point(w*.87,h*(.29+spread*.35)),true,false);
     path.BezierTo(new Point(w*.94,h*(.32+spread*.25+shift*.26)),
      new Point(w*.99,h*(.15+spread*.46)),new Point(w*1.02,h*(.22+spread*.69)),true,false);
    }
    dc.DrawGeometry(null,lines[i],trace);
   }
   dc.Pop();
  }
 }
}
