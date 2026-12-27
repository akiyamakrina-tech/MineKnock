using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;
namespace Redstone {
internal sealed partial class Desk {
 static IEnumerable<T> Descendants<T>(DependencyObject parent) where T:DependencyObject {
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
   var child=VisualTreeHelper.GetChild(parent,i);
   if(child is T)yield return (T)child;
   foreach(var e in Descendants<T>(child))yield return e;
  }
 }
 string Test(string cmd){
  string action=cmd.Split(' ')[0];
  string value=cmd.Length>action.Length?cmd.Substring(action.Length+1):"";
  if(action=="snapshot")return new JavaScriptSerializer().Serialize(service.Snapshot());
  if(action=="ticket")return new JavaScriptSerializer().Serialize(service.Invite);
  if(action=="exit"){Close();return "null";}
  if(action=="paste"){
   var field=Descendants<TextBox>(page).Single(x=>x.IsVisible&&x.IsEnabled);
   ((IValueProvider)new TextBoxAutomationPeer(field).GetPattern(PatternInterface.Value)).SetValue(value);
  }else if(action=="click"){
   var button=Descendants<Button>(page).First(b=>b.IsEnabled&&b.IsVisible&&AutomationProperties.GetName(b)==value);
   var peer=new ButtonAutomationPeer(button);
   ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
  }else if(action=="has"){
   return Descendants<TextBlock>(page).Any(t=>t.IsVisible&&t.Text==value)?"true":"false";
  }else if(action=="minimize"){WindowState=WindowState.Minimized;}
  else if(action=="restore"){WindowState=WindowState.Normal;}
  else throw new ArgumentException();
  return "null";
 }
 internal void Automate(){
  ShowActivated=false;Left=-4000;Top=-2800;WindowStartupLocation=WindowStartupLocation.Manual;ShowInTaskbar=false;
  Loaded+=delegate{
   Task.Run(delegate{
    try{
     string line;
     while((line=Console.ReadLine())!=null){
      string reply=Dispatcher.Invoke(()=>Test(line));
      Console.WriteLine(reply);if(line=="exit")return;
     }
     Dispatcher.BeginInvoke((Action)Close);
    }catch(Exception ex){
     Console.Error.WriteLine("Window test failed: "+ex.GetType().Name+" at "+ex.TargetSite.Name);
     Dispatcher.BeginInvoke((Action)Close);
    }
   });
  };
 }
}
internal static class WindowTest {
 [STAThread] static int Main(string[] args){
  Console.InputEncoding=new UTF8Encoding(false);Console.OutputEncoding=new UTF8Encoding(false);
  LabMode.Set(args);
  var app=new Application();
  using(var engine=new Hub()){
   var w=new Desk(engine);w.Automate();return app.Run(w);
  }
 }
}
}
