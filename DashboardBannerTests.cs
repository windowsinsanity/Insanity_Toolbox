using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Toolbox {
 async Task VerifyDashboardBanner(List<string> results) {
  int original=theme;
  var tints=new HashSet<string>();
  for(int i=0;i<themes.Length;i++){
   Go("Settings");
   UpdateLayout();
   var choice=ChildrenOf(body).OfType<Button>().Single(button=>AutomationProperties.GetName(button)==themes[i]);
   choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,choice));
   Expect(theme==i,"Dashboard theme button");
   Go("Dashboard");
   UpdateLayout();
   var waves=ChildrenOf(body).OfType<DashboardWaveField>().Single();
   byte[] pixels=BannerPixels(waves);
   var tint=BitConverter.ToString(pixels,30*(int)waves.ActualWidth*4+200,4);
   tints.Add(tint);
   Capture("Dashboard "+themes[i]);
   Go("About Toolbox");
   UpdateLayout();
   var aboutWaves=ChildrenOf(body).OfType<DashboardWaveField>().Single();
   var aboutTint=BitConverter.ToString(BannerPixels(aboutWaves),30*(int)aboutWaves.ActualWidth*4+200,4);
   Expect(tint==aboutTint&&ChildrenOf(body).OfType<Image>().Any(image=>image.Width==112),"Matching About banner palette and logo");
   Capture("About Toolbox "+themes[i]);
  }
  Expect(tints.Count==themes.Length,"Theme-dependent dashboard background");
  if(SystemParameters.ClientAreaAnimation){
   var wave=ChildrenOf(body).OfType<DashboardWaveField>().Single();
   var logo=ChildrenOf(body).OfType<Image>().Single(image=>image.Width==112);
   var still=logo.Source;
   var before=BannerPixels(wave);
   await Task.Delay(750);
   Expect(!before.SequenceEqual(BannerPixels(wave)),"Dashboard waves should move");
   var timing=Stopwatch.StartNew();
   while(ReferenceEquals(logo.Source,still)&&timing.Elapsed.TotalSeconds<4) await Task.Delay(25);
   Expect(!ReferenceEquals(logo.Source,still),"Dashboard logo blink should appear");
   double first=timing.Elapsed.TotalSeconds;
   await Task.Delay(100);
   Capture("Dashboard Blink");
   while(!ReferenceEquals(logo.Source,still)&&timing.Elapsed.TotalSeconds<first+1) await Task.Delay(25);
   Expect(ReferenceEquals(logo.Source,still),"Dashboard logo should return to its resting pose");
   while(ReferenceEquals(logo.Source,still)&&timing.Elapsed.TotalSeconds<first+3) await Task.Delay(25);
   double interval=timing.Elapsed.TotalSeconds-first;
   Expect(!ReferenceEquals(logo.Source,still)&&interval>1.65&&interval<2.35,"Dashboard blink interval");
  }
  theme=original;
  Build();
  Go("Dashboard");
  results.Add("PASS · About and Dashboard share all four themes, with moving waves and blinking logo when system animations are enabled");
 }

 static byte[] BannerPixels(FrameworkElement view){
  int width=(int)view.ActualWidth,height=(int)view.ActualHeight;
  var pixels=new byte[width*height*4];
  var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
  bitmap.Render(view);
  bitmap.CopyPixels(pixels,width*4,0);
  return pixels;
 }
}
