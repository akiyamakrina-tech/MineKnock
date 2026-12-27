using System;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Automation;
using System.Globalization;
namespace Redstone {
internal sealed partial class Desk {
 TextBlock moreRooms,moreMembers;
 [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern IntPtr FindWindow(string cl,string title);
 DateTime checkLegacy;
 bool oldOpen;
 bool HasOldTool(){
  if(DateTime.UtcNow<checkLegacy)return oldOpen;
  checkLegacy=DateTime.UtcNow.AddSeconds(3);
  oldOpen=false;
  foreach(string title in new[]{"红石科技   /   房主联机","红石科技   /   朋友联机","红石科技   /   房主联机  v2","红石科技   /   朋友联机  v2"})
   if(FindWindow(null,title)!=IntPtr.Zero){oldOpen=true;break;}
  return oldOpen;
 }
 void Header(){
  var title=Area(main,0,0,W,66);title.Background=Brushes.Transparent;
  title.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){if(!e.Handled && e.ButtonState==MouseButtonState.Pressed)try{DragMove();}catch{}};
  At(title,Art.Image(Art.Mark(),31,31),24,17);
  Txt(title,Caption,65,18,123,20,TextC,true);
  Box(title,190,22,55,23,6,"1C2A39");
  Txt(title,"v4.0.0",200,25,40,11,"B6CBDD",true);
  Btn(title,"小队管理",619,15,106,36,Team,"ghost",Shield,13);
  Btn(title,"使用帮助",727,15,105,36,Guide,"ghost",Help,13);
  Box(title,845,24,1,18,0,Line);
  Btn(title,"",856,15,38,36,delegate{SystemCommands.MinimizeWindow(this);},"ghost","M2,10H16",14,"最小化，保持联机");
  Btn(title,"",895,15,38,36,delegate{
    if(current!=null&&current.Active&&current.Friends.Count>0&&(current.Local!=null||current.Friends.Any(f=>f.World!=null)))ConfirmClose();else Close();
   },"close",Cross,14,"退出联机");
 }
 void Hero(){
  var sky=Area(main,24,66,900,210);sky.Clip=new RectangleGeometry(new Rect(0,0,900,210),16,16);
  At(sky,Art.Image(Art.Sky(),900,210),0,0);
  Trail(sky,"M454,112 Q506,22 619,113",3.3);
  Trail(sky,"M655,113 Q737,13 818,124",3.7);
  Float(sky,Art.Satellite(false),399,54,110,112,-5,2.6);
  Float(sky,Art.Satellite(true),783,81,89,91,6,3.15);
  Float(sky,Art.Home(),524,-6,218,205,4,3.6);
  for(int i=0;i<4;i++){
   int x=new[]{368,544,714,853}[i],y=new[]{46,141,37,75}[i];
   var star=At(sky,Symbol("M0,4 H8 M4,0 V8",i%2==0?7:5,"C7F8FF"),x,y);
   Loop(star,OpacityProperty,new DoubleAnimation(.2,1,TimeSpan.FromSeconds(1.25+i*.38)){AutoReverse=true});
  }
  Box(sky,0,0,900,210,16,"00000000","284F7790");
  dot=Box(sky,30,29,8,8,4,Amber);
  Loop(dot,OpacityProperty,new DoubleAnimation(.5,1,TimeSpan.FromSeconds(1.15)){AutoReverse=true});
  network=Txt(sky,"正在连接",47,23,143,13,Mint,true);
  group=Txt(sky,"",177,23,175,13,"A7C8D8");
  group.ToolTip="小队编号仅供核对。加入时请使用队长发出的一次性邀请。";
  heroTitle=Txt(sky,"准备联机",27,48,396,30,TextC,true);
  heroSub=Txt(sky,"",30,99,383,14,High);
  inviteButton=Btn(sky,"邀请好友",30,141,132,42,Invite,"accent",Copy,15);
  Btn(sky,"加入小队",174,141,132,42,Join,"sky",Enter,15,"收到邀请的人在这里加入");
 }
 static StackPanel Holder(Canvas c,double x,double y,double w,double h){
  var list=new StackPanel{Orientation=Orientation.Vertical,HorizontalAlignment=HorizontalAlignment.Left};
  var s=new ScrollViewer{Width=w,Height=h,Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,
   HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly,CanContentScroll=false,Focusable=false};
  s.PreviewMouseWheel+=delegate(object sender,MouseWheelEventArgs e){s.ScrollToVerticalOffset(s.VerticalOffset-Math.Sign(e.Delta)*54);e.Handled=true;};
  At(c,s,x,y);return list;
 }
 static TextBlock Heading(Canvas parent,string title,string icon){
  At(parent,Symbol(icon,17,Mint),20,20);
  Txt(parent,title,47,16,92,16,TextC,true);
  var count=Txt(parent,"",137,18,75,14,Muted,true);return count;
 }
 void Body(){
  var worlds=Area(main,24,294,544,248);
  var peers=Area(main,584,294,340,248);
  Box(worlds,0,0,544,248,15,Card,Line);Box(peers,0,0,340,248,15,Card,Line);
  worldCount=Heading(worlds,"局域网世界",Globe);peopleCount=Heading(peers,"小队成员",People);Canvas.SetLeft(peopleCount,121);
  Box(worlds,19,56,506,1,0,Line);Box(peers,19,56,302,1,0,Line);
  moreRooms=Txt(worlds,"滚动查看更多",198,19,160,12,Muted);
  moreMembers=Txt(peers,"滚动查看更多",164,19,92,12,Muted);
  update=Btn(worlds,"刷新",449,12,80,32,delegate{service.Retry();Pop(current.Failed?"正在重新连接":"正在检查开房和连接状态");},"ghost",SyncPath,13,"刷新开房状态。游戏里残留旧世界时请点游戏内的刷新。");
  Btn(peers,"改名",255,12,72,32,Rename,"ghost",PenShape,13,"修改小队昵称，不会改变游戏名");
  cards=Holder(worlds,19,64,506,172);
  people=Holder(peers,19,64,302,172);
 }
 void Bottom(){
  rail=Box(main,25,568,39,22,11,Mint);knob=At(main,new Ellipse{Width=16,Height=16,Fill=Art.B(Bg),IsHitTestVisible=false},28,571);
  knob.RenderTransform=new TranslateTransform();
  Txt(main,"分享我已对局域网开放的世界",75,568,241,14,TextC,true);
  share=At(main,new Button{Width=252,Height=36,Cursor=Cursors.Hand,Template=Face(8),Background=Brushes.Transparent,BorderThickness=new Thickness(0)},22,560);
  share.Click+=delegate{if(current.Sharing&&current.Local!=null)ConfirmOff();else SetShare(!current.Sharing);};
  share.ToolTip="关闭会断开通过本工具进入你世界的玩家。你仍可加入好友世界。";
  foot=Txt(main,"最小化后保持联机",305,568,617,13,Muted);foot.TextAlignment=TextAlignment.Right;
 }
 void SetShare(bool on){
  if(on&&!current.Network){Privacy(delegate{SetShare(true);});return;}
  if(on&&current.Enrolling&&!current.Hosting){Pop("申请中暂时不能分享世界");return;}
  try{service.Share(on);Refresh();Pop(on?"分享已开启，请在游戏中对局域网开放":"已停止分享，仍可加入好友的世界");}catch{Pop("未能保存开关，请检查用户目录权限");}
 }
 void Status(Lobby s,int available){
  string color=s.Failed?"FFA69A":s.Active?Mint:Amber;
  network.Text=s.Status;network.Foreground=Art.B(color);dot.Background=Art.B(color);
  group.Text="小队  "+s.Group;
  if(s.Status.Length<8)Canvas.SetLeft(group,67+s.Status.Length*13);
  else Canvas.SetLeft(group,179);
  string title="",sub="";
  if(!s.Network){title="和好友一起出发";sub="邀请或加入时再联网。世界分享默认关闭。";}
  else if(!String.IsNullOrEmpty(s.Pending)){title="有新的入队申请";sub=s.ApplicantName+"  正在等待核对校验码";}
  else if(s.Enrolling){title=s.Hosting?"一次性邀请":"正在申请入队";sub=s.Request;}
  else if(s.Rotating){title="正在更新小队";sub="已撤销旧设备权限，正在同步新密钥。";}
  else if(s.Members.Count==1){title="邀请好友一起玩";sub="每人用一份邀请，核对校验码后批准入队。";}
  else if(s.Failed){title="暂时无法联机";sub=s.Message;}
  else if(available>0){title=available+" 个世界可加入";sub="打开「多人游戏」，双击列表里的好友世界。";}
  else if(!s.Active){title="正在连接小队";sub=s.Message;}
  else if(s.Local!=null){title="你的世界已开放";sub=s.Friends.Count>0?"好友打开「多人游戏」，就能看到你的世界。":"把邀请私发给好友，让他们点「加入小队」。";}
  else if(s.Friends.Count==0&&s.Discovered>0){title="正在连接好友";sub="正在核对小队成员，请保持联机工具开启。";}
  else if(s.Friends.Count==0){title="等待队友上线";sub="下次打开工具自动重连，不用再次邀请。";}
  else{title="好友已上线";sub=s.Sharing?"谁先进存档，谁在游戏里对局域网开放。":"等好友开房后，到「多人游戏」里双击加入。";}
  if(latestTitle!=title){latestTitle=title;heroTitle.Text=title;Appear(heroTitle);}
  heroSub.Text=sub;heroSub.ToolTip=sub;
  if(s.Failed||sub.Length>26){heroSub.TextWrapping=TextWrapping.Wrap;heroSub.FontSize=13;Canvas.SetTop(heroSub,93);heroSub.Height=43;}
  else {heroSub.TextWrapping=TextWrapping.NoWrap;heroSub.FontSize=14;Canvas.SetTop(heroSub,99);heroSub.Height=23;}
  foot.Text=!String.IsNullOrEmpty(s.Notice)?s.Notice:s.Failed?"点「刷新」重试，或打开使用帮助":s.Refreshing?"正在检查连接…":
    s.Friends.Count<s.Discovered?"正在连接 "+(s.Discovered-s.Friends.Count)+" 位小队成员":
    (s.Sharing?"只把邀请发给信任的人":"已暂停分享自己的世界")+"    ·    最小化保持联机，退出会断开";
  if(HasOldTool()){
   foot.Foreground=Art.B(Amber);foot.Text="旧版联机仍在运行，请先退出旧版。此开关只控制新版入口。";
  }else foot.Foreground=Art.B(Muted);
  if(s.Sharing!=lastShare){
   bool move=lastShare.HasValue;lastShare=s.Sharing;
   var t=(TranslateTransform)knob.RenderTransform;double from=t.X;
   t.X=s.Sharing?17:0;
   if(move)t.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(from,t.X,TimeSpan.FromMilliseconds(175)){FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase()});
   rail.Background=Art.B(s.Sharing?Mint:"42566C");knob.Fill=Art.B(s.Sharing?"0D423C":TextC);
   AutomationProperties.SetName(share,s.Sharing?"分享我的局域网世界，已开启":"分享我的局域网世界，已关闭");
  }
 }
 void Refresh(){
  current=service.Snapshot();var s=current;
  UpdateInvite(s);
  if(pollModal!=null)pollModal();
  var guests=s.Friends.Where(f=>f.World!=null).OrderBy(f=>f.Name).ThenBy(f=>f.Id).ToList();
  Status(s,guests.Count);
  int total=guests.Count+(s.Local!=null?1:0);
  worldCount.Text=total.ToString();peopleCount.Text=(s.Friends.Count+1).ToString();
  moreRooms.Visibility=total>2?Visibility.Visible:Visibility.Hidden;
  moreMembers.Visibility=s.Friends.Count>2?Visibility.Visible:Visibility.Hidden;
  var b=new StringBuilder();
  b.Append(s.Failed).Append(s.Sharing).Append(s.Name).Append(s.Friends.Count);
  if(s.Local!=null)b.Append(s.Local.Id).Append(s.Local.Pretty).Append(s.Local.Title).Append(s.Local.Version);
  foreach(var g in guests)b.Append(g.World.Id).Append(g.World.Title).Append(g.World.Pretty).Append(g.World.Version).Append(g.Connect).Append(g.Name);
  if(worldSig!=b.ToString()){
   var previous=worldSig;worldSig=b.ToString();
   cards.Children.Clear();
   if(total==0)Empty(s);
   else {
    foreach(var g in guests)Room(g.World,g.Name,g.Connect);
    if(s.Local!=null)Room(s.Local,s.Name,null);
    if(total==1)Tip(guests.Count>0?"在游戏里没刷出来？点击「刷新」，或复制地址直接连接。":"好友加入小队后，在「多人游戏」里寻找你的世界。");
   }
   if(previous==null)Appear(cards);
  }
  b.Clear();b.Append(s.Name).Append(s.Local!=null);
  foreach(var f in s.Friends)b.Append(f.Id).Append(f.Name).Append(f.Route).Append(f.World!=null);
  if(memberSig!=b.ToString()){
   memberSig=b.ToString();people.Children.Clear();delays.Clear();
   Person(s.Name,null,s.Local!=null);
   foreach(var f in s.Friends)Person(f.Name,f,f.World!=null);
   if(s.Friends.Count==0){
    var entry=new Canvas{Width=302,Height=98};
    Box(entry,0,10,301,80,11,"131E2B");
    At(entry,Symbol(LockPath,17,"7FA8BC"),16,29);
    Txt(entry,"队长审批入队",43,25,245,14,"C8DCEC",true);
    Txt(entry,"每台设备一份邀请，获批立即失效。",43,51,245,13,Muted);
    people.Children.Add(entry);
   }
  }
  foreach(var g in s.Friends){
   TextBlock val;if(delays.TryGetValue(g.Id,out val)){
    double n;
    val.Text=Double.TryParse(g.Delay,NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&n>=0&&!Double.IsInfinity(n)?(n<1?"<1":Math.Round(n).ToString("0"))+" ms":"";
    val.ToolTip="链路延迟，非游戏内延迟"+(String.IsNullOrEmpty(g.Loss)?"":"\n丢包率  "+g.Loss);
   }
  }
 }
 void Empty(Lobby s){
  var h=new Canvas{Width=505,Height=168};cards.Children.Add(h);
  if(s.Failed){
   Txt(h,"连接已中断",4,18,480,18,Amber,true);
   var t=Txt(h,s.Message,4,55,483,14,Muted);t.TextWrapping=TextWrapping.Wrap;
   Btn(h,"重新连接",4,111,110,37,delegate{service.Retry();Refresh();},"neutral",SyncPath,13);return;
  }
  EmptyLine(h,8,"开房",s.Sharing?"进入单人存档，对局域网开放":"已暂停分享自己的世界",s.Sharing?"按 Esc，在游戏里开启局域网，无需填写固定端口。":"要让队友看见你的房间，请打开窗口底部的分享开关。",true);
  EmptyLine(h,88,"加入","在「多人游戏」里找好友",s.Friends.Count==0?"先加入同一个小队。好友开房后，游戏会自动列出世界。":"等好友开房后，双击游戏列表里的「局域网世界」。",false);
 }
 static void EmptyLine(Canvas h,double y,string badge,string title,string body,bool a){
  Box(h,0,y+10,52,28,7,a?"213F42":"233954");
  Txt(h,badge,12,y+14,41,14,a?Mint:"9BCDFF",true);
  Txt(h,title,66,y+1,435,15,TextC,true);
  Txt(h,body,66,y+29,436,13,Muted);
 }
 void Tip(string text){
  var t=new Canvas{Width=505,Height=64};
  At(t,Symbol(Help,15,"7094AA"),4,21);Txt(t,text,27,19,475,13,Muted);
  cards.Children.Add(t);
 }
 void Room(WorldInfo info,string name,string adr){
  bool mine=adr==null;
  var row=new Canvas{Width=506,Height=84};cards.Children.Add(row);
  Box(row,0,3,505,75,11,"1C2D3E");
  At(row,Art.Image(Art.Avatar(name,true),47,47),13,17);
  var title=Txt(row,mine?"我的世界":name+" 的世界",72,15,323,15,TextC,true);title.ToolTip=title.Text;
  string desc=(mine?"我开的世界":name)+"   ·   "+info.Pretty+"   ·   "+info.Version;
  var det=Txt(row,desc,72,43,318,13,Muted);det.ToolTip=desc+"\n版本仅供参考，游戏和模组兼容性由游戏判断。";
  if(mine){
   Box(row,400,25,91,30,8,"203F42");
   Txt(row,"分享中",424,30,65,13,Mint,true);
  }else{
   Btn(row,"复制地址",399,23,95,35,delegate{CopyText(adr,"本机地址已复制，请在「直接连接」里粘贴");},"quiet",Copy,13,adr+"\n这是你这台电脑的备用入口，不要转发给其他人。");
  }
 }
 void Person(string name,Friend peer,bool playing){
  var row=new Canvas{Width=302,Height=56};people.Children.Add(row);
  At(row,Art.Image(Art.Avatar(name,false),38,38),0,9);
  var label=Txt(row,name+(peer==null?"  (我)":""),49,5,184,14,TextC,true);label.ToolTip=name;
  var sub=Txt(row,(playing?"已开房":"未开房")+(peer==null?"":"  ·  "+peer.Route),49,29,186,12,playing?Mint:Muted);
  if(peer==null){
   Txt(row,"本机",268,18,34,12,Muted);
  }else{
   var val=Txt(row,"",220,18,80,12,peer.Direct?Mint:"FFD190",true);val.TextAlignment=TextAlignment.Right;delays.Add(peer.Id,val);
   sub.ToolTip=peer.Direct?"工具检测到点对点连接":"由联机核心报告的当前连接路径";
  }
  if(people.Children.Count<5)Appear(row);
 }
}
}
