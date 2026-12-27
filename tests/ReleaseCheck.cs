using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Collections.Generic;

// Run on a locally built, trusted executable. Does not execute or unpack engines.
internal static class ReleaseCheck {
 static void Need(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
 static byte[] Expand(Assembly assembly,string name){
  using(var data=assembly.GetManifestResourceStream("Redstone.Files."+name))
  using(var zip=new GZipStream(data,CompressionMode.Decompress))
  using(var stream=new MemoryStream()){
   zip.CopyTo(stream);return stream.ToArray();
  }
 }
 static string Hash(byte[] input){
  using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(input)).Replace("-","");
 }
 static void Payload(Assembly a){
  var doc=new Dictionary<string,string>{{"MineKnock-Community.txt","LICENSE"},{"MineKnock-4-第三方说明.txt","第三方说明.txt"},
   {"LICENSE.txt","licenses/EasyTier-LGPL-3.0.txt"},{"GPL-3.0.txt","licenses/GPL-3.0.txt"}};
  Need(a.GetName().Name=="MineKnock","assembly branding");
  Need(a.GetManifestResourceNames().Length==6,"extra resources");
  foreach(var pair in doc){
   var expected=Encoding.UTF8.GetBytes(File.ReadAllText(pair.Value).Replace("\r",""));
   Need(Expand(a,pair.Key).SequenceEqual(expected),"notice mismatch");
  }
  Need(Hash(Expand(a,"easytier-core.exe"))=="5EA8C6C465ED489813FA4FEFA95139C2F606484F02F7C0CA3C4AD007DA6B11AB","core mismatch");
  Need(Hash(Expand(a,"easytier-cli.exe"))=="1C55D603A6C2CAC514E847C208357705D0960E2EC48DE0EA5AA40007DB6BE1EE","cli mismatch");
  Need(a.EntryPoint.DeclaringType.Name=="AppEntry"&&a.GetType("Redstone.LabMode")==null&&
    a.GetType("Redstone.Node")==null&&a.GetType("Redstone.Example")==null,"debug/test entry");
  // Verify compiled runtime metadata, not just bundle bytes.
  var docs=a.GetType("Redstone.Desk",true).GetField("SourcePage",BindingFlags.NonPublic|BindingFlags.Static);
  Need(docs!=null && (string)docs.GetRawConstantValue()=="https://github.com/akiyamakrina-tech/MineKnock/blob/v4.0.0/docs/THIRD_PARTY.md","wrong public source destination");
  var type=a.GetType("Redstone.RuntimeFiles",true);
  var assets=(Array)type.GetField("Assets",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
  Need(assets.Length==6,"runtime asset count");
  foreach(var item in assets){
   Func<string,object> field=k=>item.GetType().GetField(k,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(item);
   var data=Expand(a,(string)field("Name"));
   Need(data.LongLength==(long)field("Size")&&Hash(data)==(string)field("Hash"),"runtime asset hash");
  }
  Console.WriteLine("PASS production entry point, six embedded assets, upstream pins, license notices and runtime manifest");
 }
 static IEnumerable<T> Tree<T>(DependencyObject root) where T:DependencyObject {
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
   var o=VisualTreeHelper.GetChild(root,i);
   if(o is T)yield return (T)o;
   foreach(var item in Tree<T>(o))yield return item;
  }
 }
 static void Press(Window w,string label){
  var btn=Tree<Button>(w).First(x=>x.IsEnabled&&x.IsVisible&&AutomationProperties.GetName(x)==label);
  ((IInvokeProvider)new ButtonAutomationPeer(btn).GetPattern(PatternInterface.Invoke)).Invoke();
  w.Dispatcher.Invoke((Action)delegate{},DispatcherPriority.ApplicationIdle);
 }
 static void Startup(Assembly a,bool first){
  string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RedstoneLink","v4","profile.bin");
  Need(first?!File.Exists(file):File.Exists(file),"Check the requested offline profile state.");
  var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
  var service=a.GetType("Redstone.Hub",true);
  var window=a.GetType("Redstone.Desk",true);
  for(int i=0;i<2;i++){
   using(var hub=(IDisposable)Activator.CreateInstance(service)){
    var state=service.GetMethod("Snapshot").Invoke(hub,null);
    Need(!(bool)state.GetType().GetField("Network").GetValue(state),"Do not start an online profile for smoke testing.");
    var w=(Window)Activator.CreateInstance(window,new object[]{hub});
    w.ShowActivated=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.ShowInTaskbar=false;w.Left=-4500;w.Top=-2500;
    w.Show();w.UpdateLayout();
    w.Dispatcher.Invoke((Action)delegate{},DispatcherPriority.ApplicationIdle);
    Need(Tree<TextBlock>(w).Any(t=>t.Text=="尚未联网"),"offline initial state");
    Press(w,"邀请好友");
    Need(Tree<TextBlock>(w).Any(t=>t.Text=="仅在你同意后联网"),"privacy before networking");
    Press(w,"暂不联网");
    Press(w,"小队管理");
    Need(Tree<TextBlock>(w).Any(t=>t.Text=="获批设备"),"device list");
    Press(w,"关闭");
    Need(w.Title=="MineKnock"&&Tree<TextBlock>(w).Any(t=>t.Text=="MineKnock"),"window branding");
    Press(w,"使用帮助");Press(w,"许可与源码");
    Need(Tree<TextBlock>(w).Any(t=>t.Text=="第三方许可与源码"),"source page");
    Press(w,"许可原文");
    foreach(var pair in new Dictionary<string,string>{{"LGPL v3","licenses/EasyTier-LGPL-3.0.txt"},{"GPL v3","licenses/GPL-3.0.txt"},{"社区许可","LICENSE"},{"组件说明","第三方说明.txt"}}){
     Press(w,pair.Key);
     string expected=File.ReadAllText(pair.Value).Replace("\r","");
     Need(Tree<TextBox>(w).Any(t=>t.IsReadOnly&&t.Text.Replace("\r","")==expected),"offline notices");
    }
    Press(w,"返回说明");Press(w,"返回帮助");Press(w,"关闭");
    var snapshot=service.GetMethod("Snapshot").Invoke(hub,null);
    foreach(var key in new[]{"Network","Sharing","Active","Enrolling"})
     Need(!(bool)snapshot.GetType().GetField(key).GetValue(snapshot),"unrequested networking");
    w.Close();
   }
  }
  Console.WriteLine("PASS release assembly offscreen desktop, two starts, branded window, offline licenses, help, privacy cancel and no network consent");
  app.Shutdown();
 }
 [STAThread] static int Main(string[] args){
  try{
   var a=Assembly.Load(File.ReadAllBytes(args[0]));Payload(a);
   if(args.Length==2&&(args[1]=="--new-user"||args[1]=="--offline-user"))Startup(a,args[1]=="--new-user");
   return 0;
  }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
 }
}
