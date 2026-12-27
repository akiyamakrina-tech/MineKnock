using System;
using System.Text;
using System.Web.Script.Serialization;
namespace Redstone {
internal static class Node {
 static int Main(string[] args){
  try{
   Console.InputEncoding=new UTF8Encoding(false);Console.OutputEncoding=new UTF8Encoding(false);
   LabMode.Set(args);
   var serializer=new JavaScriptSerializer();
   using(var hub=new Hub()){
    hub.Run();
    string line;
    while((line=Console.ReadLine())!=null){
     if(line=="exit")break;
     string[] a=line.Split(new char[]{' '},2);
     object reply=null;
     switch(a[0]){
      case "snapshot":reply=hub.Snapshot();break;
      case "connect":reply=hub.Consent(true);break;
      case "pause":reply=hub.Consent(false);break;
      case "invite":reply=hub.InviteOne();break;
      case "ticket":reply=hub.Invite;break;
      case "cancel":hub.CancelInvite();break;
      case "accept":reply=hub.Vote(a[1],true);break;
      case "deny":reply=hub.Vote(a[1],false);break;
      case "kick":reply=hub.Remove(a[1]);break;
      case "share":hub.Share(a[1]=="on");break;
      case "join":reply=hub.Change(a[1],false,false);break;
      case "previous":reply=hub.Change("",false,true);break;
      case "new":reply=hub.Change("",true,false);break;
      case "rename":hub.Rename(a[1]);break;
      case "retry":hub.Retry();break;
      default:throw new ArgumentException("Unknown lab command");
     }
     Console.WriteLine(serializer.Serialize(reply));
    }
   }
   return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" in "+ex.TargetSite.Name);return 1;}
 }
}
}
