using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Redstone {
internal sealed class Profile {
 public readonly Device Me;
 public Roster Current{get;private set;}
 public Roster Previous{get;private set;}
 public string Name{get;private set;}
 public bool Network{get;private set;}
 // Expiring, one-way receipts only. The share switch, invitation codes,
 // waiting requests and live sockets are not persisted.
 Dictionary<string,long> receipts=new Dictionary<string,long>();
 public bool Used(Ticket pass){
  long until;
  return receipts.TryGetValue(Ids.Hash("receipt "+pass.Seed),out until)&&until>Ticket.Now;
 }
 internal static string FileName {
  get {
#if LAB
   return Path.Combine(LabMode.Dir,"profile.bin");
#else
   var root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   if(String.IsNullOrEmpty(root)||!Path.IsPathRooted(root))throw new IOException();
   return Path.Combine(root,"RedstoneLink","v4","profile.bin");
#endif
  }
 }
 Profile(Device me){Me=me;}
 static Roster Read(BinaryReader reader,string self){
  if(!reader.ReadBoolean())return null;
  string owner=reader.ReadString(),team=reader.ReadString();
  return Roster.Read(reader.ReadString(),owner,team,self,0);
 }
 static void Write(BinaryWriter writer,Roster r){
  writer.Write(r!=null);
  if(r!=null){writer.Write(r.Owner);writer.Write(r.Team);writer.Write(r.Grant);}
 }
 static void CheckPath(string file){
  string dir=Path.GetDirectoryName(file);
  Directory.CreateDirectory(dir);
  foreach(var path in new[]{Path.GetDirectoryName(dir),dir,file}){
   if((Directory.Exists(path)||File.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
    throw new IOException();
  }
 }
 public static Profile Load(){
  string path=FileName;CheckPath(path);
  if(!File.Exists(path)){
   string[] names={"云杉","白桦","青石","火把","小麦","萤火","雪松","橡木","石英","蓝冰","琥珀","溪谷","苔原","紫晶","灯笼","海风"};
   string name=names[Ids.Random(1)[0]%names.Length]+" "+Ids.New().Substring(0,3);
   var fresh=new Profile(Device.Create());
   fresh.Change(Roster.Create(fresh.Me,name),null,name,false);
   return fresh;
  }
  if(new FileInfo(path).Length>65536)throw new InvalidDataException();
  var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
  try{
   using(var reader=new BinaryReader(new MemoryStream(bytes),Ids.Utf)){
    if(reader.ReadInt32()!=4)throw new InvalidDataException();
    int n=reader.ReadInt32();if(n<256||n>8192)throw new InvalidDataException();
    var p=new Profile(new Device(reader.ReadBytes(n)));
    p.Name=Ids.Name(reader.ReadString());p.Network=reader.ReadBoolean();
    p.Current=Read(reader,p.Me.Id);p.Previous=Read(reader,p.Me.Id);
    int count=reader.ReadInt32();
    if(count<0||count>96)throw new InvalidDataException();
    for(int i=0;i<count;i++)p.receipts.Add(Ids.Check(reader.ReadString()),reader.ReadInt64());
    if(p.Current==null||reader.BaseStream.Position!=reader.BaseStream.Length||
       (p.Previous!=null&&p.Current.Team==p.Previous.Team))throw new InvalidDataException();
    return p;
   }
  }finally{Array.Clear(bytes,0,bytes.Length);}
 }
 public void Change(Roster active,Roster back,string name,bool network,Ticket consumed=null){
  string file=FileName;CheckPath(file);
  if(active==null||!active.Contains(Me.Id)||(back!=null&&(!back.Contains(Me.Id)||back.Team==active.Team)))
   throw new InvalidDataException();
  var live=receipts.Where(r=>r.Value>Ticket.Now).OrderByDescending(r=>r.Value).Take(95).ToDictionary(r=>r.Key,r=>r.Value);
  if(consumed!=null)live[Ids.Hash("receipt "+consumed.Seed)]=consumed.Until;
  byte[] data;
  using(var buf=new MemoryStream())
  using(var writer=new BinaryWriter(buf,Ids.Utf,true)){
   try{
    writer.Write(4);Me.Write(writer);writer.Write(Ids.Name(name));writer.Write(network);
    Write(writer,active);Write(writer,back);writer.Write(live.Count);
    foreach(var r in live){writer.Write(r.Key);writer.Write(r.Value);}
    writer.Flush();
    var raw=buf.ToArray();
    try{data=ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser);}
    finally{Array.Clear(raw,0,raw.Length);}
   }finally{Array.Clear(buf.GetBuffer(),0,(int)buf.Length);}
  }
  string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    output.Write(data,0,data.Length);output.Flush(true);
   }
   if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
  }finally{if(File.Exists(temp))File.Delete(temp);}
  Current=active;Previous=back;Name=name;Network=network;receipts=live;
 }
}
}
