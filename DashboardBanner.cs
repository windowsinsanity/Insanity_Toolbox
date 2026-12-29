using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class Toolbox {
 void DashboardBanner() {
  var banner=Add(new Grid{Height=117},12);
  Place(banner,new DashboardWaveField(C(accent),C(secondary)));
  var columns=Place(banner,Cols(-1,136));
  var text=Place(columns,Stack());
  text.Margin=M(22,0,0,0);
  Place(text,T("T H I S   D E V I C E",10.5,accent,true));
  var name=Place(text,T(PC("Windows"),25,TextColor,true));
  name.Margin=M(0,3,0,4);
  Place(text,T(PC("Version")+"     /     "+Environment.MachineName+"     /     "+TimeZoneInfo.Local.StandardName,12.5,"#C2CBDD"));

  var area=Place(columns,new Grid{Width=125,Height=115,VerticalAlignment=VerticalAlignment.Center},1);
  area.Margin=M(0,0,11,0);
  var tint=C(secondary);
  var glow=new RadialGradientBrush {
   RadiusX=.51,RadiusY=.50,
   GradientStops=new GradientStopCollection {
    new GradientStop(Color.FromArgb(88,tint.R,tint.G,tint.B),0),
    new GradientStop(Color.FromArgb(29,tint.R,tint.G,tint.B),.57),
    new GradientStop(Color.FromArgb(0,tint.R,tint.G,tint.B),1)
   }
  };
  Place(area,new Border{Background=glow});
  var logo=Place(area,CreateBlinkingLogo(112));
  logo.VerticalAlignment=VerticalAlignment.Center;
 }

 sealed class DashboardWaveField:FrameworkElement {
  const int WaveCount=22;
  readonly Pen[] lines=new Pen[WaveCount];
  readonly Brush backdrop;
  readonly Pen edge;
  readonly DispatcherTimer frameTimer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(32)};
  readonly Stopwatch clock=new Stopwatch();

  static Color Tint(Color night,Color theme,double weight){
   return Color.FromRgb((byte)(night.R+(theme.R-night.R)*weight),(byte)(night.G+(theme.G-night.G)*weight),(byte)(night.B+(theme.B-night.B)*weight));
  }
  public DashboardWaveField(Color accent,Color end){
   var night=C("#0D131D");
   backdrop=new LinearGradientBrush(new GradientStopCollection{
    new GradientStop(Tint(night,accent,.13),0),
    new GradientStop(Tint(night,accent,.24),.58),
    new GradientStop(Tint(night,end,.35),1)
   },new Point(0,0),new Point(1,.35));
   backdrop.Freeze();
   edge=new Pen(new SolidColorBrush(Tint(night,end,.31)),1);
   edge.Freeze();
   for(int i=0;i<WaveCount;i++){
    var shade=Tint(accent,end,(double)i/(WaveCount-1));
    byte opacity=(byte)(29+68*Math.Sin(Math.PI*i/(WaveCount-1)));
    var ink=new LinearGradientBrush(new GradientStopCollection{
     new GradientStop(Color.FromArgb(0,shade.R,shade.G,shade.B),0),
     new GradientStop(Color.FromArgb(opacity,shade.R,shade.G,shade.B),.62),
     new GradientStop(Color.FromArgb((byte)(opacity/2),shade.R,shade.G,shade.B),1)
    },new Point(0,.5),new Point(1,.5));
    lines[i]=new Pen(ink,i%8==0?1.15:.72);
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
