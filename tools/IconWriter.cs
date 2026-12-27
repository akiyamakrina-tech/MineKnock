using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Redstone {
internal static class IconWriter {
 static byte[] Encode(Visual view,int w,int h){
  var raster=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);raster.Render(view);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(raster));
  using(var ms=new MemoryStream()){png.Save(ms);return ms.ToArray();}
 }
 [STAThread] public static void Main(string[] args){
  using(var file=new BinaryWriter(File.Create(args[0]))){
   int[] sizes={16,20,24,32,40,48,64,96,128,256};
   var parts=new List<byte[]>();int pos=6+16*sizes.Length;
   file.Write((short)0);file.Write((short)1);file.Write((short)sizes.Length);
   foreach(int sz in sizes){
    var layer=new DrawingVisual();
    using(var d=layer.RenderOpen()){
     d.DrawRoundedRectangle(Art.B("112834"),null,new Rect(.5,.5,sz-1,sz-1),sz*.24,sz*.24);
     d.DrawImage(Art.Mark(),new Rect(sz*.095,sz*.095,sz*.81,sz*.81));
    }
    byte[] img=Encode(layer,sz,sz);parts.Add(img);
    file.Write((byte)sz);file.Write((byte)sz);file.Write((short)0);
    file.Write((short)1);file.Write((short)32);file.Write(img.Length);file.Write(pos);pos+=img.Length;
   }
   foreach(var bytes in parts)file.Write(bytes);
  }
 }
}}
