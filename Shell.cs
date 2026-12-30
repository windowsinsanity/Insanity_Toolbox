using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Globalization;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Web.Script.Serialization;
using System.Net.Http;
using System.Windows.Automation;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyProduct("Insanity Toolbox")]

partial class Toolbox:Window {
 const string TextColor="#F3F5FE",Muted="#9EA9C0",Line="#252A3B",PanelBg="#131724",Base="#0B0E16",Side="#0F121D",Green="#61DFBB";
 static string Folder=AppDomain.CurrentDomain.BaseDirectory;
 static string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Insanity Toolbox");
 static string SystemDir=Environment.SystemDirectory, Logfile=Path.Combine(Data,"toolbox.log");
 static string FileAt(string name){return Path.Combine(Folder,name);}
 static BitmapFrame BrandIcon(){
  return BitmapDecoder.Create(new Uri(FileAt("Insanity Toolbox.ico")),BitmapCreateOptions.None,BitmapCacheOption.OnLoad)
   .Frames.OrderByDescending(frame=>frame.PixelWidth).First();
 }
 static string Tool(string name){return Path.Combine(SystemDir,name);}
 static bool test=false;
 static string preview="";
 static object mutex=new object();
 static void Log(string s){if(test)return;try{lock(mutex){Directory.CreateDirectory(Data); File.AppendAllText(Logfile,DateTime.Now.ToString("s")+"  "+s+Environment.NewLine,Encoding.UTF8);}}catch{}}
 [STAThread] static int Main(string[] args){
  test=args.Length>0&&args[0]=="--self-test";
  if(test)preview=Path.Combine(Folder,"test-results");
  if(args.Contains("--first-sign-in")&&(!AdministratorAccount||File.Exists(FirstSignInMarker)))return 0;
  try{
   if(!test)return RunSingleInstance(args);
   Directory.CreateDirectory(preview);
   var app=CreateToolboxApplication();
   var shell=new Toolbox();
   app.DispatcherUnhandledException+=(o,e)=>{if(test){Fail(e.Exception);app.Shutdown(1);}else{shell.Error(e.Exception);} e.Handled=true;};
   return app.Run(shell);
  }catch(Exception ex){Fail(ex);return 1;}
 }
 static Application CreateToolboxApplication(){
  var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
  app.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Load(Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme"));
  return app;
 }
 static void Fail(Exception ex){if(test)File.WriteAllText(Path.Combine(preview,"error.txt"),ex.ToString());else MessageBox.Show(ex.Message,"Insanity Toolbox");}
 string[] themes={"Ultraviolet","Lagoon","Rose","Amber","Emerald","Ocean","Crimson","Slate"};
 string[] accents={"#AD92FF","#56DFBD","#F19BD3","#FFBD77","#76E28C","#7AA7FF","#FF8391","#C2CDDE"},
  ends={"#61DBFF","#79CBFF","#BA9BFF","#FF8E94","#CBEA74","#6EDCF7","#FFAA70","#8FABC6"};
 const int DefaultTheme=6;
 const double DefaultZoom=.9, DefaultWidth=928, DefaultHeight=759;
 int theme=DefaultTheme;
 string accent{get{return accents[theme];}}string secondary{get{return ends[theme];}}
 static Color C(string c){return (Color)ColorConverter.ConvertFromString(c);}
 static SolidColorBrush B(string c){var b=new SolidColorBrush(C(c));b.Freeze();return b;}
 static LinearGradientBrush Blend(string a,string b,double angle=0){return new LinearGradientBrush(C(a),C(b),angle);}
 static Thickness M(double l=0,double t=0,double r=0,double b=0){return new Thickness(l,t,r,b);}
 static T Place<T>(Panel p,T child,int col=0,int row=0) where T:UIElement{Grid.SetColumn(child,col);Grid.SetRow(child,row);p.Children.Add(child);return child;}
 static Grid Cols(params double[] widths){var g=new Grid();foreach(double n in widths)g.ColumnDefinitions.Add(new ColumnDefinition{Width=n<0?new GridLength(-n,GridUnitType.Star):n==0?GridLength.Auto:new GridLength(n)});return g;}
 static Grid Rows(params double[] heights){var g=new Grid();foreach(double n in heights)g.RowDefinitions.Add(new RowDefinition{Height=n<0?new GridLength(-n,GridUnitType.Star):n==0?GridLength.Auto:new GridLength(n)});return g;}
 static StackPanel Stack(bool horizontal=false){return new StackPanel{Orientation=horizontal?Orientation.Horizontal:Orientation.Vertical,VerticalAlignment=VerticalAlignment.Center};}
 static TextBlock T(string s,double size=13,string color=TextColor,bool bold=false,bool wrap=false){var t=new TextBlock{Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=wrap?TextWrapping.Wrap:TextWrapping.NoWrap,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};return t;}
 static TextBlock IconText(int code,double size=16,string color=Muted){var t=T(char.ConvertFromUtf32(code),size,color); t.FontFamily=new FontFamily("Segoe MDL2 Assets"); t.HorizontalAlignment=HorizontalAlignment.Center;return t;}
 static Border Box(UIElement child,string bg=PanelBg,double padding=15,double radius=11,string line=Line){
  return new Border{Background=B(bg),Padding=new Thickness(padding),CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(line==null?0:1),BorderBrush=line==null?null:B(line),Child=child};
 }
 static string Cut(string t,int max=420){return t.Length>max?t.Substring(0,max)+"…":t;}
 static string Bytes(double n){string[] u={"B","KB","MB","GB","TB"};int i=0;while(n>=1024&&i<4){i++;n/=1024;}return n.ToString(i==0?"0":"0.#")+" "+u[i];}
 static string Val(object o,string missing="Unavailable"){var s=Convert.ToString(o).Trim();return s.Length==0?missing:s;}
 static TextBox Field(string text,string label){var b=new TextBox{Text=text,MinHeight=34};AutomationProperties.SetName(b,label);return b;}
 void Error(Exception ex){Log(ex.Message);Status("Action incomplete");if(test)throw new Exception("Error on "+page,ex);MessageBox.Show(this,ex.Message,"Insanity Toolbox",MessageBoxButton.OK,MessageBoxImage.Warning);}
 void Status(string s){if(status!=null){status.Text=s;status.ToolTip=s;}}
 bool Ask(string msg){return !test&&MessageBox.Show(this,msg,"Insanity Toolbox",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
 void Open(string target,string args=""){if(!test)Process.Start(new ProcessStartInfo(target,args){UseShellExecute=true});}
 void Info(string text){if(!test)MessageBox.Show(this,text,"Insanity Toolbox",MessageBoxButton.OK,MessageBoxImage.Information);}
 Button Btn(string label,Action action,bool primary=false,int glyph=0){
  var b=new Button{Content=label,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.SemiBold};
  AutomationProperties.SetName(b,label);if(primary){b.Background=Blend(accent,secondary);b.Foreground=B("#101021");}
  if(glyph!=0){var p=Stack(true);var icon=Place(p,IconText(glyph,14,primary?"#101021":TextColor));icon.Margin=M(0,0,7);Place(p,new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center});b.Content=p;}
  b.Click+=(s,e)=>{try{action();}catch(Exception ex){Error(ex);}};return b;
 }
 Button Glyph(int code,string desc,Action action){var b=Btn(desc,action);b.ToolTip=desc;b.Content=IconText(code,14,"#C2C9DF");b.Background=Brushes.Transparent;b.Padding=new Thickness(9);return b;}
 StackPanel body,nav;Grid layout,canvas;TextBlock status,title,subtitle;ScrollViewer scroll;TextBox search;Border results;
 string page="Dashboard";int generation;Dictionary<string,Button> links=new Dictionary<string,Button>();
 static bool admin=new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
 enum TokenElevationType { Default = 1, Full, Limited }
 [DllImport("advapi32.dll", SetLastError = true)]
 static extern bool GetTokenInformation(IntPtr token, int informationClass, out TokenElevationType elevationType, int size, out int returnedSize);
 static bool AdministratorAccount {
  get {
   if (admin) return true;
   using (var identity = WindowsIdentity.GetCurrent()) {
    TokenElevationType elevationType;
    int returnedSize;
    const int tokenElevationTypeClass = 18;
    return GetTokenInformation(identity.Token, tokenElevationTypeClass, out elevationType, sizeof(int), out returnedSize)
     && elevationType == TokenElevationType.Limited;
   }
  }
 }
 static string FirstSignInMarker { get { return Path.Combine(Data, "first-sign-in-complete"); } }
 static string Q(string text){return "\""+text+"\"";}
 TItem Add<TItem>(TItem u,double gap=10)where TItem:FrameworkElement{u.Margin=M(0,0,0,gap);return Place(body,u);}
 static Grid Hint(TextBox input,string label){
  var wrap=Cols(-1);Place(wrap,input);var tip=Place(wrap,T(label,12.5,Muted));tip.Margin=M(9);tip.IsHitTestVisible=false;
  Action check=()=>tip.Visibility=input.Text.Length>0?Visibility.Collapsed:Visibility.Visible;
  input.TextChanged+=(s,e)=>check();check();return wrap;
 }
 void Group(string name){var l=Add(T(name,15,TextColor,true));l.Margin=M(0,7,0,10);}
 void Note(string txt){Add(T(txt,12.5,Muted,false,true));}
 WrapPanel Bar(params UIElement[] items){var w=Add(new WrapPanel(),5);foreach(var it in items){((FrameworkElement)it).Margin=M(0,0,8,6);Place(w,it);}return w;}
 Border Row(string name,string detail,FrameworkElement control=null,int glyph=0xE713,UIElement rowIcon=null){
  var g=Cols(44,-1,0);var tile=Place(g,Box(rowIcon??IconText(glyph,17,accent),"#21243A",0,9,null));tile.Width=34;tile.Height=34;tile.HorizontalAlignment=HorizontalAlignment.Left;
  var s=Place(g,Stack(),1);s.Margin=M(0,0,14);Place(s,T(name,14,TextColor,true,true));if(detail!="")Place(s,T(detail,12.5,Muted,false,true)).Margin=M(0,3);
  if(control!=null){control.VerticalAlignment=VerticalAlignment.Center;Place(g,control,2);AutomationProperties.SetName(control,name+" "+AutomationProperties.GetName(control));}
  var box=Add(Box(g),8);box.Padding=M(14,12,14,12);return box;
 }
 void Link(string name,string detail,string url,int glyph=0xE8A7){Row(name,detail,Btn("Open",()=>Open(url),false,0xE8A7),glyph);}
 static CheckBox Switch(bool on,Action<bool> act){var c=new CheckBox{IsChecked=on,VerticalAlignment=VerticalAlignment.Center};c.Click+=(s,e)=>{try{act(c.IsChecked==true);}catch(Exception ex){c.IsChecked=!c.IsChecked;((Toolbox)Application.Current.MainWindow).Error(ex);}};return c;}
 TextBlock Result(string message){var l=T(message,13,"#C9D5EB",false,true);l.FontFamily=new FontFamily("Consolas");Add(Box(l,"#0D111D",14));return l;}
 void ScrollList(StackPanel list,double height){Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Height=height});}
 void Intro(string name,string summary){title.Text=name;subtitle.Text=summary;}
 static string[] pages={"Dashboard","Windows Utilities","Accounts & Updates","Event Logs","Cache Cleanup","Power & Sleep","Compact OS","Internet & DNS","App Library","Downloads","Drivers","Windows & Gaming","Right-click Menu","About This PC","About Toolbox","Settings"};
 static int[] icons={0xE80F,0xE90F,0xE77B,0xE9D9,0xE74D,0xE708,0xE8B7,0xE774,0xE71D,0xE896,0xE964,0xE7FC,0xE8AB,0xE7F8,0xE946,0xE713};
 static string[] keywords={"overview live hardware","printer spooler hello bluetooth mouse displays wallpaper startup recovery clipboard search index storage restore task manager","user rename local account update policy 2099","warnings errors viewer export","temporary files shader scan size","hibernation fast startup sleep powercfg","compress folder LZX savings","full speed test download speed upload speed ping network latency jitter dns lookup dns response test cloudflare google quad9 adguard adapter dns ipv4 ipv6","Chrome Firefox Opera Brave browser 7-Zip WinRAR archive Visual C++ .NET DirectX Store Xbox Windows Apps","queue transfer download links","driver booster IObit offline INF devices graphics drivers gpu radeon geforce nvidia quadro iris","tweaks hidden files explorer graphics game mode captures volume mixer taskbar","context menu desktop shortcut","hardware cpu bios graphics report export","version console logs help","theme color widget monitor scale"};

 double zoom=DefaultZoom;
 DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};
 Toolbox(string startPage=null,Task<ToolboxRelease> startupReleaseCheck=null){
  Title="Insanity Toolbox "+Version; Background=B(Base);FontFamily=new FontFamily("Segoe UI");Foreground=B(TextColor);UseLayoutRounding=true;
  Icon=BrandIcon();
  WindowStartupLocation=WindowStartupLocation.CenterScreen; WindowStyle=WindowStyle.None;
  System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(9)});
  var area=SystemParameters.WorkArea;ApplyDefaultWindowSize();MinWidth=Math.Min(850,Width);MinHeight=Math.Min(560,Height);
  MaxHeight=area.Height+12;MaxWidth=area.Width+12;
  if(!test)LoadPrefs();
  if(test){Width=1110;Height=796;MaxHeight=1500;MaxWidth=2000;ShowInTaskbar=false;ShowActivated=false;Left=-5000;Top=-5000;WindowStartupLocation=WindowStartupLocation.Manual;}
  Build();
  SizeChanged+=(s,e)=>Scale();
  PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.K&&Keyboard.Modifiers==ModifierKeys.Control){search.Focus();search.SelectAll();Search();e.Handled=true;}
   if(e.Key==Key.Escape){results.Visibility=Visibility.Collapsed;search.Clear();Keyboard.ClearFocus();}
   if(e.Key==Key.Enter&&results.Visibility==Visibility.Visible&&search.IsFocused&&firstMatch!=null){Follow(firstMatch);e.Handled=true;}
  };
  Loaded+=async (s,e)=>{
   if(test){await RunTests();return;}
   timer.Tick+=(o,z)=>Live();timer.Start();Sample();Go(startPage??"Dashboard");
   await Task.WhenAll(RefreshPC(),DetectWinGet(),CheckToolboxRelease(false,startupReleaseCheck));
  };
  Closing+=(s,e)=>{if(!test&&activeJobs>0&&!Ask("Work is still running. Closing may interrupt downloads or leave an installer running. Close anyway?")){e.Cancel=true;return;}timer.Stop();if(widget!=null)widget.Close();lifetime.Cancel();};
 }
 void ApplyDefaultWindowSize(){
  var area=SystemParameters.WorkArea;
  Width=Math.Min(DefaultWidth,area.Width-16);
  Height=Math.Min(DefaultHeight,area.Height-14);
 }
 void Scale(){if(canvas!=null){double factor=Math.Max(.6,Math.Min(zoom,Math.Min(ActualWidth/890,ActualHeight/590)));canvas.LayoutTransform=new ScaleTransform(factor,factor);}}
 void Build(){
  Application.Current.Resources["Accent"]=B(accent);links.Clear();
  canvas=Cols(213,-1);canvas.Background=B(Base);Content=Box(canvas,Base,0,0,"#282D3B");Scale();
  var rail=Rows(76,-1,0);Place(canvas,Box(rail,Side,0,0,null)).BorderThickness=M(0,0,1);
  var brand=Place(rail,Cols(50,-1));brand.Margin=M(17,0,5);
  var logo=new Image{Source=Icon,Width=40,Height=40,HorizontalAlignment=HorizontalAlignment.Left};
  RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
  Place(brand,logo);var brandName=Place(brand,Stack(),1);Place(brandName,T("INSANITY",17,TextColor,true));Place(brandName,T("T O O L B O X    /    "+Version,10,accent,true));
  Drag(brand);
  nav=new StackPanel{Margin=M(11,0,9,6)};
  Place(rail,new ScrollViewer{Content=nav,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},0,1);
  var bottom=Place(rail,Stack(),0,2);bottom.Margin=M(11,4,9,12);
  for(int i=0;i<pages.Length;i++){
   if(i==1||i==8||i==11)Place(nav,T(i==1?"S Y S T E M":i==8?"S O F T W A R E":"P E R S O N A L",10,"#8791AC",true)).Margin=M(12,13,0,5);
   string n=pages[i];var link=Btn(n,()=>Go(n));link.HorizontalContentAlignment=HorizontalAlignment.Stretch;link.Padding=M(0);link.Height=33;link.Margin=M(0,0,0,1);
   Place(n=="Settings"?bottom:nav,link);links.Add(n,link);
  }
  var session=Place(bottom,Stack(true));session.Margin=M(12,7,0,2);Place(session,T("●",11,Green));Place(session,T(AdministratorAccount?"Administrator":"Standard user",12,Muted)).Margin=M(8);
  layout=Rows(43,78,-1,38);Place(canvas,layout,1);
  var top=Place(layout,Cols(-1,0,0,0,0,0,0));top.Background=B(Base);Drag(top);
  updateNotice=Place(top,Btn("Check for updates",async()=>{
   if(availableRelease==null) await CheckToolboxRelease(true);
   else ShowUpdate();
  }),1);
  updateNotice.Margin=M(0,0,8,0);
  UpdateReleaseNotice();
  Place(top,Btn("Monitor",ToggleWidget,false,0xE9D9),2).Background=Brushes.Transparent;
  Place(top,Glyph(0xE72C,"Refresh",async ()=>{installed=null;await Task.WhenAll(RefreshPC(),DetectWinGet());}),3);
  Place(top,Glyph(0xE921,"Minimize",()=>WindowState=WindowState.Minimized),4).Width=44;
  Place(top,Glyph(0xE922,"Maximize or restore",Maximize),5).Width=44;
  Place(top,Glyph(0xE8BB,"Close",Close),6).Width=46;
  var header=Place(layout,Cols(-1,0),0,1);header.Margin=M(26,0,26,12);
  var heading=Place(header,Stack());title=Place(heading,T("",25,TextColor,true));subtitle=Place(heading,T("",12.5,Muted));subtitle.Margin=M(0,3);
  var sb=Cols(28,-1,42);var sf=Place(header,Box(sb,PanelBg,4,9),1);sf.Width=234;sf.Height=37;
  Place(sb,IconText(0xE721,14));search=Place(sb,Field("","Search tools"),1);search.MinHeight=0;search.Padding=M(3);search.BorderThickness=M();search.Background=Brushes.Transparent;
  var hint=Place(sb,T("Search tools",12.5,Muted),1);hint.IsHitTestVisible=false;hint.Margin=M(4);Place(sb,T("Ctrl K",11,Muted,true),2);
  body=new StackPanel{Margin=M(26,0,23,10)};
  scroll=Place(layout,new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=M(0,0,3,0)},0,2);
  var foot=Cols(-1,0,0);var f=Place(layout,Box(foot,Side,0,0),0,3);f.BorderThickness=M(0,1);f.Padding=M(24,0,18,0);
  status=Place(foot,T("Ready",12,Muted));Place(foot,Glyph(0xE946,"About Toolbox",()=>Go("About Toolbox")),1);
  var log=Place(foot,Btn("Activity log",ShowLog),2);log.Padding=M(7,4,7,4);log.FontSize=12;log.Background=Brushes.Transparent;
  results=Place(layout,Box(null,"#191E2F",6,10,"#383F58"),0,2);results.VerticalAlignment=VerticalAlignment.Top;results.HorizontalAlignment=HorizontalAlignment.Right;results.Width=290;results.Margin=M(0,0,26,0);results.Visibility=Visibility.Collapsed;
  search.TextChanged+=(s,e)=>{hint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;Search();};search.GotKeyboardFocus+=(s,e)=>Search();
  PreviewMouseDown-=HideResults;PreviewMouseDown+=HideResults;
 }
 void HideResults(object s,MouseButtonEventArgs e){if(!results.IsMouseOver&&!search.IsMouseOver)results.Visibility=Visibility.Collapsed;}
 void Maximize(){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
 void Drag(FrameworkElement el){el.MouseLeftButtonDown+=(s,e)=>{if(e.ChangedButton==MouseButton.Left){if(e.ClickCount==2)Maximize();else if(e.LeftButton==MouseButtonState.Pressed)DragMove();}};}
 string firstMatch;
 static string MatchCategory(string q){
  if(q.Length==0)return null;
  var match=Apps.Select(a=>a.Split('|')).FirstOrDefault(a=>(a[0]+" "+a[1]+" "+a[2]).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);
  if(match!=null)return match[0];
  if(new[]{"Microsoft Store","Xbox PC App","Windows Apps"}.Any(v=>v.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0))return "Windows Apps";
  return null;
 }
 string preferenceFilter="";
 static bool PreferenceMatch(string q){return q.Length>=2&&catalog.Any(r=>r.Match(q))||q.Length>=3&&Prefs().Any(p=>(p.name+" "+p.description).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0);}
 void Follow(string name){
  string q=search.Text.Trim();
  if(name=="App Library")category=MatchCategory(q)??category;
  if(name=="Drivers"&&Regex.IsMatch(q,@"graphics|gpu|radeon|geforce|nvidia|quadro|iris",RegexOptions.IgnoreCase))graphicsDriversTab=true;
  if(name=="Internet & DNS")netTab=Regex.IsMatch(q,"adapter|adguard|quad9|google|ipv4|ipv6",RegexOptions.IgnoreCase)?2:Regex.IsMatch(q,"lookup|dns|ping",RegexOptions.IgnoreCase)?1:0;
  if(name=="Windows & Gaming"&&PreferenceMatch(q))preferenceFilter=q;
  Go(name);
 }
 void Search(){string q=search.Text.Trim();firstMatch=null;var list=new StackPanel();for(int i=0;i<pages.Length;i++){
   string n=pages[i],cat=n=="App Library"?MatchCategory(q):null;if(cat==null&&(n+" "+keywords[i]).IndexOf(q,StringComparison.OrdinalIgnoreCase)<0&&!(n=="Windows & Gaming"&&PreferenceMatch(q)))continue;
   if(firstMatch==null)firstMatch=n;var btn=Place(list,Btn(n+(cat!=null?"  /  "+cat:""),()=>Follow(n),false,icons[i]));btn.HorizontalContentAlignment=HorizontalAlignment.Left;btn.Background=Brushes.Transparent;
  }
  if(firstMatch==null)Place(list,T("No matching tools",13,Muted)).Margin=new Thickness(10);
  results.Child=new ScrollViewer{Content=list,MaxHeight=285,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};results.Visibility=Visibility.Visible;
 }
 void Go(string name){
  if(!test&&page=="Windows & Gaming"&&tuneView!=null&&body.Children.Contains(tuneView)&&pendingCount>0&&!Ask("Discard "+pendingCount+" pending tweak selections and leave this preview? No changes have been applied.")){
   preferenceFilter="";results.Visibility=Visibility.Collapsed;return;
  }
  if(page=="Internet & DNS"&&netCancel!=null){netCancel.Cancel();netCancel=null;}
  if(page=="Windows & Gaming"&&tuneView!=null){tuneView=null;elements=null;cards=null;ruleScroll=null;keyword=null;matches=null;summary=null;catBtn=null;modeBtn=null;reviewBtn=null;tweaks=null;}
  generation++;page=name;scroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;body.Margin=M(26,0,23,10);search.Clear();results.Visibility=Visibility.Collapsed;Keyboard.ClearFocus();body.Children.Clear();scroll.ScrollToHome();status.Text=busyMessage??"Ready";
  title.Text=name;subtitle.Text="";meters.Clear();
  for(int i=0;i<pages.Length;i++){
   string key=pages[i];bool current=key==name;var b=links[key];b.Background=current?B("#28233F"):Brushes.Transparent;
   var item=Cols(3,38,-1);Place(item,Box(null,current?accent:"Transparent",0,2,null)).Height=17;
   Place(item,IconText(icons[i],15,current?accent:"#929CB9"),1);Place(item,T(key,13.3,current?TextColor:"#BAC4DA",current),2);b.Content=item;
  }
  try{
   switch(name){
    case "Dashboard":Dashboard();break;case "Windows Utilities":Utilities();break;case "Accounts & Updates":Accounts();break;
    case "Event Logs":Events();break;case "Cache Cleanup":Clean();break;case "Power & Sleep":Power();break;case "Compact OS":Compress();break;
    case "Internet & DNS":Network();break;case "App Library":Library();break;
    case "Downloads":Downloads();break;case "Drivers":Drivers();break;case "Windows & Gaming":Preferences();break;
    case "Right-click Menu":MenuPage();break;case "About This PC":Details();break;case "About Toolbox":About();break;case "Settings":Settings();break;
   }
  }catch(Exception ex){if(test)throw;Note("This feature is unavailable. "+ex.Message);Status("Unable to load "+name);Log(ex.Message);}
 }
 void ShowLog(){if(File.Exists(Logfile))Inspect("Activity log",File.ReadLines(Logfile).Reverse().Take(1200).Reverse());else Info("Your activity log appears after the first action.");}
}
