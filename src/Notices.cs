using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Redstone {
internal sealed partial class Desk {
 const string SourcePage="https://github.com/akiyamakrina-tech/MineKnock/blob/v4.0.0/docs/THIRD_PARTY.md";
 static readonly string[] DocLabels={"社区许可","LGPL v3","GPL v3","组件说明"};
 static readonly string[] DocFiles={"MineKnock-Community.txt","LICENSE.txt","GPL-3.0.txt","MineKnock-4-第三方说明.txt"};

 void Notices(){
  var c=Dialog("第三方许可与源码",Shield,516,596);
  Txt(c,"MineKnock   /   4.0.0",27,83,532,16,TextC,true);
  Lines(c,"自有部分按社区许可 1.0 提供。商用须另获书面授权，许可第四条列明的主体不在授权范围内。",27,111,540,14,"C2D3E4");
  Box(c,26,177,544,132,11,"10212F");
  Txt(c,"EasyTier",43,193,150,16,Mint,true);
  Txt(c,"2.7.2-f7186de7-20261226",139,196,390,13,Muted);
  Lines(c,"两个独立的组网程序适用 GNU LGPL v3。自有许可的限制不适用于它们。源码页提供同版源码、校验值和构建说明。",43,224,510,14,"C2D3E4");
  Txt(c,"easytier-core.exe     /     easytier-cli.exe",43,277,500,13,Muted);
  Txt(c,"公共节点可能拥堵或停服",27,332,530,15,Amber,true);
  Lines(c,"大量用户同时联机时，第三方节点可能限流，导致邀请超时、掉线或无法重连。即使只玩双人世界，也可能受影响。",27,360,537,14,"C2D3E4");
  Box(c,26,425,544,1,0,Line);
  Btn(c,"返回帮助",25,446,110,44,Guide,"ghost",null,14);
  Btn(c,"许可原文",262,446,124,44,delegate{NoticeDocument(0);},"neutral",Shield,14);
  Btn(c,"复制源码页",397,446,173,44,delegate{CopyText(SourcePage,"源码页地址已复制，请在浏览器中打开");},"accent",Copy,14,SourcePage);
 }

 // Read only fixed embedded resources. Do not open the network engine or rely on installed files.
 static string NoticeText(int index){
  using(var source=typeof(Desk).Assembly.GetManifestResourceStream("Redstone.Files."+DocFiles[index])){
   if(source==null)throw new InvalidDataException();
#if LAB
   Stream plain=source;
#else
   using(var plain=new GZipStream(source,CompressionMode.Decompress))
#endif
   using(var reader=new StreamReader(plain,Encoding.UTF8,true))return reader.ReadToEnd();
  }
 }
 void NoticeDocument(int index){
  var c=Dialog("离线许可原文",Shield,548,714);
  for(int i=0;i<DocLabels.Length;i++){
   int tab=i;
   Btn(c,DocLabels[tab],26+168*tab,78,158,36,delegate{NoticeDocument(tab);},index==tab?"accent":"neutral",null,13);
  }
  string body;
  try{body=NoticeText(index);}
  catch(IOException){body="读取许可失败，请返回说明页复制源码链接，核对程序并查看原文。";}
  var view=At(c,new TextBox{Width=662,Height=342,FontSize=13.5,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),
   Padding=new Thickness(12,10,8,10),TextWrapping=TextWrapping.Wrap,IsReadOnly=true,Text=body,IsUndoEnabled=false,
   Foreground=Art.B("D2E2EF"),Background=Art.B("0E1C2A"),BorderThickness=new Thickness(0),
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},26,128);
  AutomationProperties.SetName(view,DocLabels[index]+"原文");
  view.Loaded+=delegate{view.ScrollToHome();view.Focus();};
  Txt(c,"内容随程序提供，可选中文本复制。",27,498,450,13,Muted);
  Btn(c,"返回说明",557,484,131,42,Notices,"neutral",null,14);
 }
}
}
