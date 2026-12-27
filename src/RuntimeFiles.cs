using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Collections.Generic;

namespace Redstone {
// The application is the distribution unit. Keep the unmodified EasyTier executables
// in one stable per-user directory. Changing the GUI build, room or EXE location
// must not change the path that Windows Firewall associates with the core.
internal sealed partial class RuntimeFiles:IDisposable {
 sealed class Asset {
  internal readonly string Name,Hash;
  internal readonly long Size;
  internal Asset(string name,string hash,long size){Name=name;Hash=hash;Size=size;}
 }
 readonly List<FileStream> leases=new List<FileStream>();
 public readonly string Folder;
 RuntimeFiles(string path){Folder=path;}
 static string StableFolder(){
#if LAB
  // Isolated test profiles share the original, pinned test binaries. Never launch
  // a listener from a freshly allocated test directory.
  return LabMode.Engine;
#else
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  if(String.IsNullOrEmpty(local)||!Path.IsPathRooted(local))throw new IOException();
  string home=Path.Combine(local,"RedstoneLink");
  foreach(var dir in new[]{home,Path.Combine(home,"engine")}){
   var d=Directory.CreateDirectory(dir);
   if((d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
  }
  return Path.Combine(home,"engine");
#endif
 }
 public static RuntimeFiles Open(){
  RuntimeFiles files=null;
  try{
   files=new RuntimeFiles(StableFolder());
   foreach(var asset in Assets){
#if LAB
    if(!asset.Name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))continue;
    // The lab engine is immutable. Do not repair it from a test process.
    files.Acquire(asset,false);
#else
    files.Acquire(asset,true);
#endif
   }
   return files;
  }catch(Exception ex){
   if(files!=null)files.Dispose();
   if(ex is LinkError)throw;
   if(ex is InvalidDataException)throw new LinkError("程序文件校验失败，请重新获取完整的 MineKnock.exe。");
   throw new LinkError("联机组件准备失败。请检查本地存储空间、目录权限和安全软件记录，再点「刷新」。");
  }
 }
 // Keep the verified handles until the child process job is shut down.
 static FileStream Verified(string path,Asset asset){
  if(!File.Exists(path))return null;
  if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
  var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan);
  bool good=false;
  try{
   if(f.Length!=asset.Size)return null;
   using(var sha=SHA256.Create()){
    if(Ids.Hex(sha.ComputeHash(f))!=asset.Hash)return null;
   }
   good=true;return f;
  }finally{if(!good)f.Dispose();}
 }
 void Acquire(Asset asset,bool allowInstall){
  string path=Path.Combine(Folder,asset.Name);
  var found=Verified(path,asset);
  if(found==null){
   if(!allowInstall)throw new InvalidDataException();
   string tmp=Path.Combine(Folder,".prepare-"+Guid.NewGuid().ToString("N")+".tmp");
   bool created=false;
   try{
    using(var data=typeof(RuntimeFiles).Assembly.GetManifestResourceStream("Redstone.Files."+asset.Name)){
     if(data==null)throw new InvalidDataException();
     using(var decoded=new GZipStream(data,CompressionMode.Decompress))
     using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      created=true;long count=0;
      var buffer=new byte[65536];int len;
      while((len=decoded.Read(buffer,0,buffer.Length))!=0){
       count+=len;if(count>asset.Size)throw new InvalidDataException();
       output.Write(buffer,0,len);
      }
      if(count!=asset.Size)throw new InvalidDataException();
     }
    }
    using(var check=Verified(tmp,asset)){if(check==null)throw new InvalidDataException();}
    try{
     if(File.Exists(path)){
      if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
      File.Replace(tmp,path,null);
     }else File.Move(tmp,path);
     created=false;
    }catch(IOException){
     // A concurrent session may have installed an identical verified file.
     found=Verified(path,asset);if(found==null)throw;
    }
   }finally{if(created)try{File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
   if(found==null)found=Verified(path,asset);
  }
  if(found==null)throw new LinkError("无法验证联机组件 "+asset.Name+"，请重新获取 MineKnock.exe。");
  leases.Add(found);
 }
 public void Dispose(){foreach(var f in leases)f.Dispose();leases.Clear();}
}
}
