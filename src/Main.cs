using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Windows.Shapes;
using LinePath=System.Windows.Shapes.Path;
using Timed=System.Windows.Threading.DispatcherTimer;

namespace Redstone {
internal static class AppEntry {
#if !PREVIEW
 [STAThread] public static void Main(string[] args){
#if LAB
  LabMode.Set(args);
#endif
  // Retain the original mutex to rule out concurrent writes by older builds.
  string name=@"Local\Redstone.Link.Desktop.V3";
#if LAB
  name+=LabMode.Dir.Replace("\\","").Replace(":","");
#endif
  bool created;
  using(var mutex=new Mutex(true,name,out created)){
   if(!created){
    IntPtr w=FindWindow(null,Desk.Caption);
    if(w==IntPtr.Zero)w=FindWindow(null,"红石联机");
    if(w!=IntPtr.Zero){ShowWindow(w,9);SetForegroundWindow(w);}return;
   }
   try{
    var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
    using(var hub=new Hub()){
     var win=new Desk(hub);
#if LAB
     win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-2400;win.Top=-1800;win.ShowInTaskbar=false;
#endif
     app.Run(win);
    }
   }catch(System.Security.Cryptography.CryptographicException){
    MessageBox.Show("无法读取本机设备身份。请使用原 Windows 账户并保留原文件，切勿把身份文件发送给他人。",Desk.Caption,MessageBoxButton.OK,MessageBoxImage.Warning);
   }catch(Exception e){
    MessageBox.Show("启动失败（"+e.GetType().Name+"）。请检查本地用户目录是否可写，以及程序文件是否完整。",Desk.Caption,MessageBoxButton.OK,MessageBoxImage.Warning);
   }finally{mutex.ReleaseMutex();}
  }
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cl,string title);
 [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int n);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
#endif
}

internal sealed partial class Desk:Window {
 public const string Caption="MineKnock";
 const string Bg="0F1621",Card="172230",Line="253344",TextC="EFF6FF",Muted="A2B6C9",Mint="77F0CC",High="CFF0FE",Amber="FFD495";
 const double W=948,H=614;
 readonly IService service;
 readonly Canvas page=new Canvas{Width=W,Height=H,Background=Art.B(Bg)};
 readonly Canvas main=new Canvas{Width=W,Height=H};
 Canvas modal;
 readonly Timed tick=new Timed{Interval=TimeSpan.FromMilliseconds(380)};
 readonly Timed toastTimeout=new Timed{Interval=TimeSpan.FromSeconds(3.5)};
 readonly List<AnimationClock> animations=new List<AnimationClock>();
 Border toast;TextBlock toastText;
 TextBlock heroTitle,heroSub,network,group,worldCount,peopleCount,foot;
 Border dot,rail;
 Button share,update;
 Ellipse knob;
 StackPanel cards,people;
 string worldSig=null,memberSig=null,latestTitle="";
 readonly Dictionary<string,TextBlock> delays=new Dictionary<string,TextBlock>();
 Lobby current;
 bool? lastShare;
 bool paused,activeWindow;
 IInputElement restore;
 public Desk(IService engine){
  service=engine;Title=Caption;Icon=Art.Mark();
  // Preserve the native caption style for DWM. The existing header draws
  // the entire non-client area, including its own caption buttons.
  WindowStyle=WindowStyle.SingleBorderWindow;ResizeMode=ResizeMode.CanMinimize;ShowInTaskbar=true;
  System.Windows.Shell.WindowChrome.SetWindowChrome(this,new System.Windows.Shell.WindowChrome{
   CaptionHeight=0,ResizeBorderThickness=new Thickness(0),GlassFrameThickness=new Thickness(0),
   CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false
  });
  WindowStartupLocation=WindowStartupLocation.CenterScreen;
  Background=Art.B(Bg);FontFamily=new FontFamily("Microsoft YaHei UI, Microsoft YaHei, Segoe UI");
  var area=SystemParameters.WorkArea;
  double scale=Math.Min(1,Math.Min((area.Width-24)/W,(area.Height-20)/H));
  Width=W*scale;Height=H*scale;
  Content=new Viewbox{Child=page,Stretch=Stretch.Uniform};
  TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  TextOptions.SetTextRenderingMode(this,TextRenderingMode.ClearType);
  page.Children.Add(main);
  Header();Hero();Body();Bottom();ToastArea();
  tick.Tick+=delegate{Refresh();};
  Loaded+=delegate{
   service.Run();Refresh();tick.Start();Appear(main);
  };
  Activated+=delegate{activeWindow=true;Motion();Refresh();};
  Deactivated+=delegate{activeWindow=false;Motion();};
  StateChanged+=delegate{
   Motion();
   if(WindowState==WindowState.Minimized)tick.Stop();
   else {Refresh();tick.Start();}
  };
  Closing+=delegate{tick.Stop();toastTimeout.Stop();};
  Closed+=delegate{service.Dispose();};
  PreviewKeyDown+=delegate(object s,KeyEventArgs e){
    if(e.Key==Key.Escape&&modal!=null){Dismiss();e.Handled=true;}
  };
  SourceInitialized+=delegate{
    try{int value=2;DwmSetWindowAttribute(new WindowInteropHelper(this).Handle,33,ref value,4);}catch{}
  };
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr wnd,int attr,ref int v,int len);
 static T At<T>(Canvas c,T control,double x,double y)where T:FrameworkElement{
  Canvas.SetLeft(control,x);Canvas.SetTop(control,y);c.Children.Add(control);return control;
 }
 static Canvas Area(Canvas c,double x,double y,double w,double h){
  return At(c,new Canvas{Width=w,Height=h},x,y);
 }
 static Border Box(Canvas c,double x,double y,double w,double h,double rad,string color,string border=null){
  var b=new Border{Width=w,Height=h,CornerRadius=new CornerRadius(rad),Background=Art.B(color),IsHitTestVisible=false};
  if(border!=null){b.BorderBrush=Art.B(border);b.BorderThickness=new Thickness(1);}
  return At(c,b,x,y);
 }
 static TextBlock T(string text,double size,string fg,bool bold=false){
  return new TextBlock{Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=Art.B(fg),
    TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,VerticalAlignment=VerticalAlignment.Center};
 }
 static TextBlock Txt(Canvas where,string text,double x,double y,double w,double size=14,string fg=TextC,bool bold=false){
  var t=T(text,size,fg,bold);t.Width=w;return At(where,t,x,y);
 }
 static LinePath Symbol(string d,double size,string c){
  return new LinePath{Data=Geometry.Parse(d),Stroke=Art.B(c),StrokeThickness=1.55,StrokeLineJoin=PenLineJoin.Round,
   StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=size,Height=size,
   Stretch=Stretch.Uniform,VerticalAlignment=VerticalAlignment.Center,SnapsToDevicePixels=false};
 }
 const string Copy="M8,7H17Q19,7 19,9V18Q19,20 17,20H8Q6,20 6,18V9Q6,7 8,7 M3,15H2Q1,15 1,13V4Q1,2 3,2H12Q14,2 14,4";
 const string Plus="M2,10 H18 M10,2 V18";
 const string Enter="M3,10H15 M10,5L15,10L10,15 M13,2H18Q20,2 20,4V16Q20,18 18,18H13";
 const string Help="M11,1 A10,10 0 1 1 10.99,1 M7.5,8C7.5,4 14.8,4 14.5,8Q14.5,10 11,11V12.5 M11,15.8V16.2";
 const string Shield="M10,1L18,4V10Q18,15.5 10,20 Q2,15.5 2,10V4Z M6.5,10L9,12.5L14,7.5";
 const string Cross="M3,3L17,17 M3,17L17,3";
 const string PenShape="M3,14 L15,2Q16,1 17,2L19,4Q20,5 19,6L7,18L2,19Z M13,4L17,8";
 const string SyncPath="M18.5,8A8,8 0 0 0 4,5L2,8 M2,3V8H7 M2,13A8,8 0 0 0 16.5,16L19,13 M19,18V13H14";
 const string People="M9,2A4,4 0 1 1 8.99,2 M1,19V18Q1,13 9,13Q17,13 17,18V19 M16,3C20.7,3 20.7,10 16,10 M19,13Q23,14 23,19";
 const string Globe="M11,1A10,10 0 1 1 10.99,1 M11,1C5.5,5 5.5,17 11,21C16.5,17 16.5,5 11,1M1,11H21";
 const string CheckMark="M3,11L9,17L19,5";
 const string LockPath="M4,9H18Q19,9 19,11V18Q19,20 17,20H5Q3,20 3,18V11Q3,9 4,9 M6,9V6A5,5 0 0 1 16,6V9 M11,13V16";
 // Buttons are keyboard-focusable WPF controls even when rendered as small icons.
 static ControlTemplate Face(double radius){
  var f=new FrameworkElementFactory(typeof(Border),"plate");
  f.SetValue(Border.CornerRadiusProperty,new CornerRadius(radius));
  f.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
  f.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));
  f.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
  var slot=new FrameworkElementFactory(typeof(ContentPresenter));
  slot.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
  slot.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);f.AppendChild(slot);
  var temp=new ControlTemplate(typeof(Button)){VisualTree=f};
  var tr=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};
  tr.Setters.Add(new Setter(Border.BorderBrushProperty,Art.B("AA9FE0FF"),"plate"));
  tr.Setters.Add(new Setter(Border.BorderThicknessProperty,new Thickness(1),"plate"));temp.Triggers.Add(tr);
  return temp;
 }
 static Button Btn(Canvas canvas,string caption,double x,double y,double w,double h,Action click,
   string style="neutral",string icon=null,double size=14,string tip=null){
  bool accent=style=="accent",ghost=style=="ghost"||style=="close",quiet=style=="quiet";
  string bg=accent?Mint:ghost?"00000000":quiet?"1C3442":style=="sky"?"215064":"26394C";
  string fg=accent?"0A3636":quiet?Mint:ghost?"B8CBDB":TextC;
  string hi=accent?"ABFFE2":style=="close"?"95444E":ghost?"28394B":quiet?"244C54":style=="sky"?"306679":"345066";
  var b=new Button{Width=w,Height=h,Cursor=Cursors.Hand,Background=new SolidColorBrush(Art.B(bg).Color),
   Foreground=Art.B(fg),BorderThickness=new Thickness(style=="sky"?1:0),BorderBrush=Art.B("568DD7E4"),Template=Face(h>=38?9:7),
   RenderTransformOrigin=new Point(.5,.5),RenderTransform=new ScaleTransform(1,1)};
  var inside=new StackPanel{Orientation=Orientation.Horizontal,IsHitTestVisible=false};
  if(icon!=null){
   var symbol=Symbol(icon,caption==""?size:Math.Min(17,size+1),fg);
   if(caption!="")symbol.Margin=new Thickness(0,0,7,0);inside.Children.Add(symbol);
  }
  if(caption!="")inside.Children.Add(T(caption,size,fg,accent||h>=38));
  b.Content=inside;
  AutomationProperties.SetName(b,String.IsNullOrEmpty(caption)?tip:caption);
  if(tip!=null)b.ToolTip=tip;
  b.MouseEnter+=delegate{Tint(b,hi);};b.MouseLeave+=delegate{Tint(b,bg);Scale(b,1);};
  b.PreviewMouseDown+=delegate{Scale(b,.956);};b.PreviewMouseUp+=delegate{Scale(b,1);};
  b.Click+=delegate{click();};
  return At(canvas,b,x,y);
 }
 static void Tint(Button b,string hex){
  ((SolidColorBrush)b.Background).BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(Art.B(hex).Color,TimeSpan.FromMilliseconds(148)));
 }
 static void Scale(Button b,double scale){
  var s=(ScaleTransform)b.RenderTransform;
  var ani=new DoubleAnimation(scale,TimeSpan.FromMilliseconds(105));
  s.BeginAnimation(ScaleTransform.ScaleXProperty,ani);s.BeginAnimation(ScaleTransform.ScaleYProperty,ani);
 }
 static void Appear(FrameworkElement el){
#if !PREVIEW
  if(!SystemParameters.ClientAreaAnimation)return;
  el.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(205)){FillBehavior=FillBehavior.Stop});
  var tr=new TranslateTransform();el.RenderTransform=tr;
  tr.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(6,0,TimeSpan.FromMilliseconds(245)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
#endif
 }
 void Loop(IAnimatable item,DependencyProperty prop,AnimationTimeline cycle){
#if !PREVIEW
  if(!SystemParameters.ClientAreaAnimation)return;
  cycle.RepeatBehavior=RepeatBehavior.Forever;Timeline.SetDesiredFrameRate(cycle,24);
  var clock=cycle.CreateClock();item.ApplyAnimationClock(prop,clock);animations.Add(clock);
#endif
 }
 void Motion(){
  bool sleep=WindowState==WindowState.Minimized||!activeWindow;
  if(paused==sleep)return;paused=sleep;
  foreach(var clock in animations)if(clock.Controller!=null){if(sleep)clock.Controller.Pause();else clock.Controller.Resume();}
 }
 void Float(Canvas holder,ImageSource art,double x,double y,double w,double h,double delta,double sec){
  var island=At(holder,Art.Image(art,w,h),x,y);var tr=new TranslateTransform();island.RenderTransform=tr;
  island.CacheMode=new BitmapCache(1.35);
  Loop(tr,TranslateTransform.YProperty,new DoubleAnimation(0,delta,TimeSpan.FromSeconds(sec)){AutoReverse=true,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}});
 }
 void Trail(Canvas sky,string points,double sec){
  var geom=PathGeometry.CreateFromGeometry(Geometry.Parse(points));
  var line=new LinePath{Stroke=Art.B("BAB1FCEA"),StrokeThickness=1.6,Data=geom,StrokeDashArray=new DoubleCollection{3,4},StrokeDashCap=PenLineCap.Round};
  At(sky,line,0,0);
#if !PREVIEW
  if(!SystemParameters.ClientAreaAnimation)return;
  var dot2=Box(sky,-2.5,-2.5,5,5,3,"FFFFD3");
  var v=new TranslateTransform();dot2.RenderTransform=v;
  foreach(bool hor in new bool[]{true,false}){
   Loop(v,hor?TranslateTransform.XProperty:TranslateTransform.YProperty,new DoubleAnimationUsingPath{Duration=TimeSpan.FromSeconds(sec),PathGeometry=geom,Source=hor?PathAnimationSource.X:PathAnimationSource.Y});
  }
#endif
 }
}
}
