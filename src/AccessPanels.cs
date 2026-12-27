using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Redstone {
internal sealed partial class Desk {
 Action pollModal;
 Button inviteButton;
 void UpdateInvite(Lobby s){
  string caption=s.Enrolling?(s.Pending!=""?"审核申请":s.Hosting?"查看邀请":"入队进度"):s.Leader?"邀请好友":"我的小队";
  var stack=(StackPanel)inviteButton.Content;
  var label=(TextBlock)stack.Children[stack.Children.Count-1];
  if(label.Text!=caption){
   label.Text=caption;AutomationProperties.SetName(inviteButton,caption);Appear(label);
  }
 }
 void Privacy(Action proceed){
  var c=Dialog("连接与隐私",Shield,428,548);
  Txt(c,"仅在你同意后联网",27,80,461,18,TextC,true);
  Lines(c,"联机使用 EasyTier。队友、拿到邀请的人及网络服务可能获知你的公网 IP 和连接时间。公共节点可能因大量用户同时联机而拥堵、限流或停服，导致邀请超时或掉线。",27,115,490);
  Box(c,26,206,496,117,11,"112130");
  At(c,Symbol(LockPath,17,Mint),43,223);
  Txt(c,"只和信任的人组队",73,222,420,14,Mint,true);
  Lines(c,"获批队友能看到昵称和设备标识。分享后，队友可连接游戏，游戏本身可能显示世界名和玩家信息。下次启动会自动重连，分享仍会关闭。",43,249,455,13,"BBD0DE");
  Btn(c,current.Network?"返回":"暂不联网",249,356,112,44,Dismiss,"ghost");
  if(current.Network){
   Btn(c,"暂停联网",367,356,155,44,delegate{
    Confirm("暂停所有联机？","将断开小队连接、关闭世界分享和结束邀请。设备授权保留，确认再次联网后可恢复。","暂停联网",delegate{
     string err=service.Consent(false);Dismiss();Refresh();Pop(err??"联机已暂停");
    },true);
   },"neutral",Globe);
  }else{
   Btn(c,"同意并联网",367,356,155,44,delegate{
    string msg=service.Consent(true);
    if(msg!=null){Pop(msg);return;}
    Dismiss();Refresh();if(proceed!=null)proceed();
   },"accent",Globe);
  }
 }
 void Invite(){
  if(current.Enrolling){ShowRequest();return;}
  if(!current.Leader){Team();return;}
  if(!current.Network){Privacy(Invite);return;}
  string error=service.InviteOne();
  if(error!=null){Pop(error);return;}
  Refresh();ShowRequest();
 }
 void CopyInvitation(){
  string code=service.Invite;
  if(String.IsNullOrEmpty(code)){Refresh();Pop("本次邀请已锁定或失效");return;}
  try{
   Clipboard.SetDataObject(PrivateInvite(code),true);
   Pop("一次性邀请已复制，请私发给一位好友");
  }catch{Pop("剪贴板正被占用，请稍后重试");}
 }
 static string Minutes(int seconds){return (seconds/60).ToString("00")+" : "+(seconds%60).ToString("00");}
 void StopRequest(){
  service.CancelInvite();Dismiss();Refresh();
  Pop(current.Notice==""?"邀请已结束":current.Notice);
 }
 void ShowRequest(){
  var v=current;
  if(!v.Enrolling){Dismiss();return;}
  string boundId=v.Pending,groupId=v.Target;
  bool host=v.Hosting,pending=!String.IsNullOrEmpty(boundId);
  bool confirmed=host&&v.Seconds<=0;
  var c=Dialog(confirmed?"邀请已失效":pending?"审核入队申请":host?"一次性邀请":"申请加入小队",pending?People:Shield,397,534);
  Txt(c,"小队  "+v.Target,28,83,235,14,Muted,true);
  var clock=Txt(c,Minutes(v.Seconds),349,81,155,15,Mint,true);
  clock.TextAlignment=TextAlignment.Right;
  var bar=Box(c,28,116,478,3,1,"304254");
  var ttl=Box(c,28,116,Math.Max(0,478.0*v.Seconds/Ticket.Lifetime),3,1,Mint);
  var desc=Txt(c,"",28,141,477,17,TextC,true);
  if(confirmed){
   desc.Text=v.Request;
   Lines(c,"这份邀请已经不能再次使用。邀请下一位好友时，请重新生成一份。",28,189,470);
   Btn(c,"知道了",380,327,126,43,Dismiss,"accent",CheckMark);
  }else if(host&&!pending){
   desc.Text="一份邀请只能给一台设备";
   Box(c,28,183,478,91,12,"112130");
   At(c,Symbol(Copy,24,Mint),50,216);
   Txt(c,"私发邀请，等对方申请",92,198,375,16,TextC,true);
   Txt(c,"核对校验码后再同意。成功即失效，最长 10 分钟。",92,232,398,13,Muted);
   Txt(c,"收起面板后可在主页查看，退出程序会撤销邀请。",29,285,466,12,Muted);
   Btn(c,"撤销邀请",230,327,115,43,StopRequest,"ghost");
   Btn(c,"复制邀请",354,327,152,43,CopyInvitation,"accent",Copy);
  }else{
   desc.Text=pending?v.ApplicantName+" 想加入你的小队":v.Request;
   Box(c,28,183,478,78,12,"102733");
   Txt(c,"双方校验码",48,210,124,14,Mint,true);
   var code=Txt(c,v.Check,186,199,301,29,TextC,true);
   code.FontFamily=new FontFamily("Consolas");code.TextAlignment=TextAlignment.Right;
   Lines(c,pending?(v.Sharing?"你已开启分享，对方获批后可进入你的世界。先私下核对校验码。":"通过语音或私聊核对双方校验码。昵称可以重复，校验码不一致请拒绝。"):"请把这组校验码告诉队长。对方同意后自动入队，无需再次粘贴。",28,274,475,13);
   if(pending){
    Btn(c,"拒绝",258,327,90,43,delegate{Vote(boundId,false);},"neutral");
    Btn(c,"核对并同意",360,327,146,43,delegate{Vote(boundId,true);},"accent",CheckMark);
   }else{
    Btn(c,"取消申请",244,327,117,43,StopRequest,"ghost");
    Btn(c,"后台等待",367,327,139,43,Dismiss,"neutral",Enter);
   }
  }
  pollModal=delegate{
   var now=current;
   if(!now.Enrolling){Dismiss();Pop(now.Notice==""?"邀请已结束":now.Notice);return;}
   if(now.Pending!=boundId||now.Hosting!=host||now.Target!=groupId||confirmed!=(now.Seconds<=0&&host)){
    ShowRequest();return;
   }
   if(!host||confirmed)desc.Text=now.Request;
   ttl.Width=bar.Width*now.Seconds/Ticket.Lifetime;
   clock.Text=Minutes(now.Seconds);clock.Foreground=Art.B(now.Seconds<60?Amber:Mint);
  };
 }
 void Vote(string id,bool allow){
  string error=service.Vote(id,allow);
  if(error!=null){Refresh();Pop(error);return;}
  Dismiss();Refresh();Pop(allow?"已同意，邀请已立即作废":"已拒绝，邀请已作废");
 }
 void Team(){
  var s=current;var c=Dialog("小队管理",Shield,534,572);
  Box(c,26,79,520,74,11,"112130");
  Txt(c,"小队  "+s.Group+"   ·   "+s.Members.Count+" / "+Roster.Limit+" 台设备",42,90,355,16,TextC,true);
  Txt(c,s.Leader?"你是队长，可审批邀请和移除设备。":"只有队长可以邀请或移除设备。",42,119,335,13,Muted);
  if(s.Leader||s.Enrolling)Btn(c,s.Enrolling?"查看进度":"邀请好友",408,96,121,40,Invite,"quiet",s.Enrolling?Enter:Plus,13);
  Txt(c,"获批设备",28,173,208,15,TextC,true);
  Txt(c,"以指纹区分同名设备",322,175,220,13,Muted).TextAlignment=TextAlignment.Right;
  var view=At(c,new ScrollViewer{Width=519,Height=176,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false},27,204);
  var list=new StackPanel();view.Content=list;
  foreach(var m in s.Members){
   var row=new Canvas{Height=58,Width=495};list.Children.Add(row);
   var live=s.Friends.FirstOrDefault(f=>f.Id==m.Id);
   bool me=m.Id==s.Self;
   string name=me?s.Name:live!=null?live.Name:m.Name;
   At(row,Art.Image(Art.Avatar(name,false),35,35),0,9);
   var title=Txt(row,name,48,5,233,14,TextC,true);
   title.ToolTip="入队时的昵称 · "+m.Name;
   var id=Txt(row,Ids.Short(m.Id),48,28,198,13,Muted);
   id.ToolTip=m.Id;id.FontFamily=new FontFamily("Consolas");
   bool online=me?s.Network:live!=null;
   Txt(row,(m.Id==s.Owner?"队长  ·  ":"")+(me?"本机":online?"在线":"离线"),271,16,134,13,online?Mint:Muted,true);
   if(!me&&s.Leader)Btn(row,"移除",422,9,72,34,delegate{Kick(m.Id,name);},"ghost",null,13);
   Box(row,1,55,493,1,0,Line);
  }
  Box(c,26,391,520,1,0,"304251");
  if(s.Previous)Btn(c,"切回上个小队",26,407,145,39,delegate{Switch(false);},"neutral",SyncPath,13);
  Btn(c,"创建新小队",407,407,139,39,delegate{Switch(true);},"neutral",Plus,13);
  Btn(c,"连接与隐私",24,467,136,39,delegate{Privacy(null);},"ghost",LockPath,13);
  Txt(c,s.Network?"已允许自动重连":"已暂停联网",173,477,196,13,Muted);
  Btn(c,s.Network?"暂停联网":"恢复联网",407,466,139,40,delegate{Privacy(null);},"quiet",Globe,13);
 }
 void Kick(string id,string name){
  Confirm("移除这台设备？",name+"   ·   "+Ids.Short(id)+"\n立即切断此设备的连接，撤销当前邀请并更换小队密钥。工具会保留在线队友的游戏连接。离线队友可能需要新邀请。","移除并撤权",delegate{
   string error=service.Remove(id);
   Dismiss();Refresh();Pop(error??"已撤销权限，正在更新小队网络");
  },true);
 }
}
}
