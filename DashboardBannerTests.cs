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
   Expect(tint==aboutTint&&ChildrenOf(body).OfType<DashboardLogo>().Any(logo=>logo.Width==112),"Matching About banner palette and logo");
   Capture("About Toolbox "+themes[i]);
  }
  Expect(tints.Count==themes.Length,"Theme-dependent dashboard background");
  if(SystemParameters.ClientAreaAnimation){
   var wave=ChildrenOf(body).OfType<DashboardWaveField>().Single();
   var logo=ChildrenOf(body).OfType<DashboardLogo>().Single();
   var still=BannerPixels(logo);
   var before=BannerPixels(wave);
   await Task.Delay(750);
   Expect(!before.SequenceEqual(BannerPixels(wave)),"Dashboard waves should move");
   Expect(!still.SequenceEqual(BannerPixels(logo)),"Dashboard eyes should move");
   double gaze,openness;
   DashboardLogo.EyePose(1,out gaze,out openness);
   Expect(gaze<0&&openness==1,"Logo looks left");
   DashboardLogo.EyePose(2.4,out gaze,out openness);
   Expect(gaze>0&&openness==1,"Logo looks right");
   DashboardLogo.EyePose(3.2,out gaze,out openness);
   Expect(openness<.1,"Logo blinks");
   DashboardLogo.EyePose(5,out gaze,out openness);
   Expect(gaze<0&&openness==1,"Logo repeats the four-second sequence");
  }
  theme=original;
  Build();
  Go("Dashboard");
  results.Add("PASS · About and Dashboard share all "+themes.Length+" themes, with moving waves and a repeating left, right and blink logo animation");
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
