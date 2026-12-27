using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Redstone {
internal sealed partial class Desk {
 void ToastArea(){
  toastText=T("",14,"E6FFFA",true);
  toast=new Border{Background=Art.B("123E3B"),BorderBrush=Art.B("3A8174"),BorderThickness=new Thickness(1),
    Padding=new Thickness(19,11,19,11),CornerRadius=new CornerRadius(11),Child=toastText,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
  At(page,toast,0,542);Panel.SetZIndex(toast,5);
  toastTimeout.Tick+=delegate{toastTimeout.Stop();toast.Visibility=Visibility.Collapsed;foot.Visibility=Visibility.Visible;};
 }
 void Pop(string text){
  toastTimeout.Stop();toastText.Text=text;toast.Visibility=Visibility.Visible;
  toast.Measure(new Size(W-42,90));
  if(modal==null){foot.Visibility=Visibility.Hidden;Canvas.SetLeft(toast,W-24-toast.DesiredSize.Width);Canvas.SetTop(toast,556);}
  else{Canvas.SetLeft(toast,(W-toast.DesiredSize.Width)*.5);Canvas.SetTop(toast,553);}
  Appear(toast);toastTimeout.Start();
 }
 void CopyText(string text,string status){
  try{Clipboard.SetText(text);Pop(status);}
  catch{Pop("剪贴板正被占用，请稍后重试");}
 }
 internal static DataObject PrivateInvite(string value){
  var bundle=new DataObject();
  bundle.SetText(value,TextDataFormat.UnicodeText);
  bundle.SetData("CanIncludeInClipboardHistory",new System.IO.MemoryStream(new byte[4]),false);
  bundle.SetData("CanUploadToCloudClipboard",new System.IO.MemoryStream(new byte[4]),false);
  bundle.SetData("ExcludeClipboardContentFromMonitorProcessing",new System.IO.MemoryStream(new byte[4]),false);
  return bundle;
 }
 void Dismiss(){
  pollModal=null;
  if(modal==null)return;
  page.Children.Remove(modal);modal=null;main.IsEnabled=true;
  if(restore!=null)Keyboard.Focus(restore);restore=null;
 }
 Canvas Dialog(string head,string icon,double height,double width=476){
  Dismiss();toast.Visibility=Visibility.Collapsed;foot.Visibility=Visibility.Visible;restore=Keyboard.FocusedElement;
  main.IsEnabled=false;
  modal=Area(page,0,0,W,H);modal.Background=Art.B("B508101A");
  KeyboardNavigation.SetTabNavigation(modal,KeyboardNavigationMode.Cycle);
  var box=Area(modal,(W-width)/2,(H-height)/2,width,height);
  box.Background=Brushes.Transparent;
  modal.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){if(e.OriginalSource==modal)Dismiss();};
  Box(box,0,0,width,height,18,"192737","37495B");
  Box(box,25,23,36,36,10,"214342");At(box,Symbol(icon,19,Mint),33.5,31);
  Txt(box,head,73,27,width-145,20,TextC,true);
  Btn(box,"",width-58,22,36,36,Dismiss,"ghost",Cross,14,"关闭");
  Appear(box);return box;
 }
 static TextBlock Lines(Canvas c,string text,double x,double y,double width,double sz=14,string color=Muted){
  var t=Txt(c,text,x,y,width,sz,color);
  t.TextWrapping=TextWrapping.Wrap;t.LineHeight=sz+9;t.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
  return t;
 }
 static TextBox Field(Canvas c,string caption,string text,double x,double y,double w,int n){
  Box(c,x,y,w,44,9,"101C2B","3A5367");
  var field=At(c,new TextBox{Width=w-20,Height=36,FontSize=14,Text=text,MaxLength=n,AcceptsReturn=false,
   Background=Brushes.Transparent,Foreground=Art.B(TextC),CaretBrush=Art.B(Mint),VerticalContentAlignment=VerticalAlignment.Center,
   SelectionBrush=Art.B("469F98"),BorderThickness=new Thickness(0),IsUndoEnabled=false},x+10,y+4);
  InputMethod.SetIsInputMethodEnabled(field,n<100);
  AutomationProperties.SetName(field,caption);
  field.Loaded+=delegate{field.Focus();field.SelectAll();};
  return field;
 }
 void Join(){
  if(current.Enrolling){ShowRequest();return;}
  if(!current.Network){Privacy(Join);return;}
  var c=Dialog("加入小队",Enter,363,514);
  Lines(c,"向队长索取一次性邀请。粘贴后，和队长核对校验码。",26,78,464);
  var field=Field(c,"粘贴好友发来的完整邀请","",26,115,367,190);
  var hint=Txt(c,"邀请以 RS4- 开头，旧版邀请不能通用。",27,170,465,13,Muted);
  Action submit=delegate{
   string code=field.Text.Trim();
   string msg=service.Change(code,false,false);
   if(msg!=null){hint.Text=msg;hint.Foreground=Art.B(Amber);return;}
   field.Clear();Dismiss();Refresh();ShowRequest();
  };
  Btn(c,"粘贴",403,115,85,44,delegate{
    try{
     string p=Clipboard.ContainsText()?Clipboard.GetText().Trim():"";
     if(service.PreviewCode(p)==null){
      field.Clear();hint.Text="剪贴板里没有有效邀请，请好友重新复制。";hint.Foreground=Art.B(Amber);return;
     }
     field.Text=p;field.Focus();field.SelectAll();
    }catch{hint.Text="暂时无法读取剪贴板，请手动粘贴。";hint.Foreground=Art.B(Amber);}
   },"neutral",Copy,13);
  Box(c,26,211,462,62,10,"132130");
  Lines(c,current.Sharing?"提交申请将停止分享并断开进入你世界的玩家。获批后才切换小队。":"获批后才切换小队，分享仍关闭。每张邀请限一台设备，最长有效 10 分钟。",39,218,434,13,"B5C8D9");
  Btn(c,"取消",261,296,90,42,Dismiss,"ghost");
  var apply=Btn(c,"加入小队",359,296,129,42,submit,"accent",Enter,14);
  apply.IsEnabled=false;apply.Opacity=.45;apply.IsDefault=true;
  field.TextChanged+=delegate{
   string tag=service.PreviewCode(field.Text);
   bool ok=tag!=null;
   hint.Text=ok?"将连接到小队  "+tag:field.Text.Length==0?"请粘贴完整的 RS4 邀请。":"邀请无效或已过期，请核对系统时间并获取新邀请。";
   hint.Foreground=Art.B(ok?Mint:Amber);apply.IsEnabled=ok;apply.Opacity=ok?1:.45;
  };
 }
 void Rename(){
  var c=Dialog("修改小队昵称",PenShape,264);
  Lines(c,"昵称会显示在队友的联机列表里，不影响游戏角色和背包。",26,74,432,13);
  var field=Field(c,"小队昵称",current.Name,26,111,424,16);
  var hint=Txt(c,"最多 16 个字符",27,163,400,12,Muted);
  Btn(c,"取消",234,197,94,42,Dismiss,"ghost");
  var go=Btn(c,"保存昵称",338,197,112,42,delegate{
   try{service.Rename(field.Text);Dismiss();Refresh();Pop("昵称已更新");}
   catch(ArgumentException){hint.Text="请输入有效昵称";hint.Foreground=Art.B(Amber);}
   catch{hint.Text="保存失败，请检查用户目录权限。";hint.Foreground=Art.B(Amber);}
  },"accent");
  go.IsDefault=true;
 }
 void Confirm(string title,string desc,string verb,Action go,bool back){
  var c=Dialog(title,Shield,275);
  Lines(c,desc,26,85,421,14,"C0D1E1");
  Btn(c,"取消",198,207,103,42,delegate{if(back)Team();else Dismiss();},"ghost");
  Btn(c,verb,314,207,136,42,go,"accent");
 }
 void ConfirmOff(){
  Confirm("停止分享这个世界？","通过本工具进入你世界的好友会断开。游戏自身的局域网开放仍然有效，身处同一局域网的人可能还能直接加入。","停止分享",delegate{Dismiss();SetShare(false);},false);
 }
 void ConfirmClose(){
  Confirm("退出联机会断开连接","如果还在游戏里，建议先保存进度。继续玩时可以最小化窗口，好友连接会保留。","退出联机",delegate{Close();},false);
 }
 void Switch(bool fresh){
  Confirm(fresh?"创建新的小队？":"切回上一个小队？",fresh?
   "你会退出当前小队并清除本机的上次小队记录。旧邀请不能加入你的新小队，旧成员之间仍然能互联。请把新邀请私发给你信任的人。":
   "当前连接会断开。切回后世界分享自动关闭。若上一个小队换过密钥，请让队长重新邀请。",fresh?"创建新小队":"确认切换",delegate{
   var error=service.Change("",fresh,!fresh);
   if(error!=null){Pop(error);return;}
   Dismiss();Refresh();Pop(fresh?"新小队已创建，请重新复制邀请":"已切回上一个小队");
  },true);
 }
 void Guide(){
  var c=Dialog("和朋友联机",Help,544,566);
  string[] titles={"所有人用同一个程序","每台设备单独邀请","任意一人进入自己的世界","其他人去游戏里加入"};
  string[] info={
   "大家运行 MineKnock.exe。联机时可以最小化，退出工具会断开连接。",
   "队长私发邀请，好友点「加入小队」。核对校验码后同意，邀请立即失效。",
   "先打开窗口底部的分享开关，在单人游戏中按 Esc 对局域网开放，端口任选。",
   "打开「多人游戏」，双击带「好友」的局域网世界。若看不到，点刷新或复制本机地址直接连接。"
  };
  for(int i=0;i<4;i++){
   double y=78+i*80;
   Box(c,26,y+2,29,29,8,"224344");Txt(c,(i+1).ToString(),36,y+6,20,14,Mint,true);
   Txt(c,titles[i],68,y,458,15,TextC,true);Lines(c,info[i],68,y+26,460,13,Muted);
  }
  Box(c,25,402,516,63,10,"12212F");
  At(c,Symbol(LockPath,17,"A1C0D2"),40,424);
  Lines(c,"工具不限制 Java 版版本或模组。是否兼容由游戏判断。可在「小队管理」查看设备、移除成员或暂停联网。",68,411,455,13,"B8D3E2");
  Txt(c,"MineKnock   /   v4.0.0",28,490,235,13,Muted);
  Btn(c,"许可与源码",386,479,155,41,Notices,"neutral",Shield,13);
 }
}
}
