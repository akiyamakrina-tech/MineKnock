using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Redstone {
internal sealed class Example:IService {
 internal readonly Lobby data=new Lobby{Status="尚未联网",Name="云杉",Group="8AE07F",Self=new string('A',64),Owner=new string('A',64),
  Leader=true,Notice="",Message="",Pending="",Check="",Target="8AE07F",Request=""};
 public Example(){data.Members.Add(new Member(data.Self,data.Name));}
 public Lobby Snapshot(){return data;}
 public void Run(){}
 public void Share(bool state){data.Sharing=state;}
 public void Retry(){}
 public void Rename(string name){data.Name=name;}
 public string Invite{get{return "";}}
 public string Consent(bool allow){data.Network=allow;return null;}
 public string InviteOne(){return null;}
 public string Vote(string key,bool approve){return null;}
 public void CancelInvite(){}
 public string Remove(string key){return null;}
 public string Change(string code,bool f,bool p){return null;}
 public string PreviewCode(string code){return null;}
 public void Dispose(){}
}
internal sealed partial class Desk {
 void SavePicture(string dir,string name){
  Refresh();page.Measure(new Size(W,H));page.Arrange(new Rect(0,0,W,H));page.UpdateLayout();
  var target=new RenderTargetBitmap((int)W,(int)H,96,96,PixelFormats.Pbgra32);
  target.Render(page);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(target));
  using(var f=File.Create(System.IO.Path.Combine(dir,name+".png")))png.Save(f);
 }
 internal void Examples(string dir,Example model){
  var s=model.data;
  SavePicture(dir,"welcome");Privacy(null);SavePicture(dir,"privacy");Dismiss();
  s.Network=true;s.Active=true;s.Status="好友网络已就绪";s.Sharing=false;s.Previous=true;
  s.Members.Add(new Member(new string('B',64),"海风"));
  s.Members.Add(new Member(new string('C',64),"小麦"));
  s.Friends.Add(new Friend{Id=s.Members[1].Id,Name="海风",Delay="22.1",Route="P2P 直连",Direct=true,Connect="127.0.0.1:52000",
   World=new WorldInfo{Id="abc",Title="好友的世界",Version="Java",Players=2,Max=8}});
  s.Friends.Add(new Friend{Id=s.Members[2].Id,Name="小麦",Delay="17.8",Route="P2P 直连",Direct=true});
  s.Discovered=2;
  SavePicture(dir,"lobby");
  Team();SavePicture(dir,"devices");Dismiss();
  Kick(s.Members[1].Id,"海风");SavePicture(dir,"remove");Dismiss();
  Join();SavePicture(dir,"paste");Dismiss();
  Guide();SavePicture(dir,"help");Notices();SavePicture(dir,"notices");
  NoticeDocument(1);SavePicture(dir,"lgpl");Dismiss();
  s.Hosting=true;s.Enrolling=true;s.Seconds=583;s.Request="等待好友使用";
  ShowRequest();SavePicture(dir,"invite");
  s.Seconds=525;s.Pending=new string('D',64);s.ApplicantName="紫晶";s.Check="A74B 3096 0ED8";
  SavePicture(dir,"review");
  s.Pending="";s.Hosting=false;s.Request="等待队长核对校验码";
  SavePicture(dir,"wait");
 }
}
internal static class Preview {
 [STAThread] public static void Main(string[] args){
  new Application();
  string dir=Path.GetFullPath(args[0]);Directory.CreateDirectory(dir);
  var mock=new Example();new Desk(mock).Examples(dir,mock);
 }
}
}
