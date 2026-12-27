using System;
using System.Text;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Linq;
namespace Redstone {
internal static class SafeText {
 public static string Clean(string s,int n) {
  if(string.IsNullOrWhiteSpace(s))return "";
  var t=new StringBuilder();
  string a=Regex.Replace(s,@"§.|[\x00-\x1f\x7f-\x9f\u200b-\u200f\u2028-\u202e\u2066-\u2069]","");
  for(int i=0;i<a.Length&&t.Length<n;i++){
   char c=a[i];
   if(Char.IsSurrogate(c)){
    if(i+1<a.Length&&Char.IsSurrogatePair(a,i)&&t.Length+2<=n)t.Append(a[i]).Append(a[++i]);
    continue;
   }
   if(c=='['||c==']')c=(c=='['?'【':'】');
   t.Append(c);
  }
  return t.ToString().Trim();
 }
}
internal sealed class Source {
 public int Port,Pid; public WorldInfo Room;
 public string Key{get{return Pid.ToString()+":"+Port;}}
 public bool Alive(){
#if LAB
  if(LabMode.Enabled && LabMode.SourcePort!=0) return LabMode.SourcePort==Port && TcpOwners.Read().Any(t=>t.Port==Port);
#endif
  return TcpOwners.Read().Any(t=>t.Port==Port && t.Pid==Pid) && TcpOwners.Minecraft(Pid);
 }
}
internal static class TcpOwners {
 [DllImport("iphlpapi.dll",SetLastError=true)] static extern uint GetExtendedTcpTable(IntPtr p,ref int s,bool order,int af,int type,uint reserved);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
 delegate bool EnumProc(IntPtr h,IntPtr lp);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc callback,IntPtr lp);
 public static bool Minecraft(int pid){
  try{
   using(var p=Process.GetProcessById(pid)){
    if(p.SessionId!=Session || !(p.ProcessName.Equals("javaw",StringComparison.OrdinalIgnoreCase)||p.ProcessName.Equals("java",StringComparison.OrdinalIgnoreCase)))return false;
   }
   bool found=false;
   EnumWindows(delegate(IntPtr h,IntPtr param){
    int id;GetWindowThreadProcessId(h,out id);
    if(id!=pid)return true;
    var cls=new StringBuilder(128);GetClassName(h,cls,cls.Capacity);
    // Window titles can be arbitrary (for example a modpack name). A Java
    // game window only nominates the local process. Confirm via server status.
    var t=cls.ToString();
    if(t.Equals("SDL_app",StringComparison.OrdinalIgnoreCase)||t.StartsWith("GLFW",StringComparison.OrdinalIgnoreCase)||t.StartsWith("LWJGL",StringComparison.OrdinalIgnoreCase))found=true;
    return !found;
   },IntPtr.Zero);
   return found;
  }catch{return false;}
 }
 static int GetSession(){using(var p=Process.GetCurrentProcess())return p.SessionId;}
 static readonly int Session=GetSession();
 public static List<Source> Read() {
  var all=new List<Source>();
  foreach(int af in new int[]{2,23}){
   int size=0;GetExtendedTcpTable(IntPtr.Zero,ref size,false,af,3,0);
   for(int attempt=0;size>0&&size<16000000&&attempt<3;attempt++){
    int alloc=size+4096;IntPtr m=Marshal.AllocHGlobal(alloc);
    try{
     size=alloc;uint result=GetExtendedTcpTable(m,ref size,false,af,3,0);
     if(result==122)continue;
     if(result!=0)break;
     int stride=af==2?24:56, count=Marshal.ReadInt32(m);
     for(int i=0;i<count&&4+(i+1)*stride<=alloc;i++){
      int at=4+i*stride;
      int pid=Marshal.ReadInt32(m,at+(af==2?20:52));
      if(pid<=4)continue;
      byte[] buf=new byte[af==2?4:16];
      Marshal.Copy(IntPtr.Add(m,at+(af==2?4:0)),buf,0,buf.Length);
      var ip=new IPAddress(buf);
      if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
      if(!ip.Equals(IPAddress.Any)&&!ip.Equals(IPAddress.IPv6Any)&&!ip.Equals(IPAddress.Loopback))continue;
      int o=at+(af==2?8:20);
      int port=Marshal.ReadByte(m,o)*256+Marshal.ReadByte(m,o+1);
      if(port>0)all.Add(new Source{Pid=pid,Port=port});
     }
     break;
    }finally{Marshal.FreeHGlobal(m);}
   }
  }
  return all;
 }
 public static bool Owns(int pid,int port) {return Read().Any(t=>t.Pid==pid&&t.Port==port);}
 public static List<Source> Candidates(){
  var all=Read();
#if LAB
  if(LabMode.Enabled){
   if(LabMode.ReceiveOnly)return new List<Source>();
   if(LabMode.SourcePort!=0)return all.Where(x=>x.Port==LabMode.SourcePort).Take(1).ToList();
   if(LabMode.GamePid!=0)all=all.Where(x=>x.Pid==LabMode.GamePid).ToList();
  }
#endif
  // Only listening sockets from the current desktop's Minecraft window, never a subnet search.
  return all.GroupBy(x=>x.Pid).Where(x=>Minecraft(x.Key)).SelectMany(x=>x)
            .GroupBy(x=>x.Port).Select(x=>x.First()).OrderBy(x=>x.Port).Take(12).ToList();
 }
}
internal static class Minecraft {
 static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
 public static int ReadInt(Stream s){
  int n=0;for(int i=0;i<5;i++){
   int b=s.ReadByte();if(b<0||(i==4&&(b&240)!=0))throw new InvalidDataException();
   n|=(b&127)<<(7*i);if(b<128)return n;
  }throw new InvalidDataException();
 }
 static int Count(Dictionary<string,object> d,string key){
  if(d==null||!d.ContainsKey(key)||!(d[key] is int))return 0;
  return Math.Min(100000,Math.Max(0,(int)d[key]));
 }
 public static WorldInfo Ping(int port,int timeout){
  try{
   using(var tc=new TcpClient(AddressFamily.InterNetwork))
   using(var guard=new Timer(delegate{try{tc.Close();}catch{}},null,timeout,Timeout.Infinite)){
    tc.NoDelay=true;tc.Connect(IPAddress.Loopback,port);
    using(var s=tc.GetStream()){
     s.ReadTimeout=timeout;s.WriteTimeout=timeout;
     var msg=new List<byte>{0,255,255,255,255,15,9};
     msg.AddRange(Encoding.ASCII.GetBytes("127.0.0.1"));msg.Add((byte)(port>>8));msg.Add((byte)port);
     msg.Add(1);msg.Insert(0,(byte)msg.Count);msg.Add(1);msg.Add(0);
     s.Write(msg.ToArray(),0,msg.Count);
     int size=ReadInt(s);if(size<3||size>1024*1024)return null;
     byte[] packet=new BinaryReader(s).ReadBytes(size);
     if(packet.Length!=size)return null;
     using(var stream=new MemoryStream(packet)){
      if(ReadInt(stream)!=0)return null;int n=ReadInt(stream);
      if(n<2||n!=stream.Length-stream.Position)return null;
      var obj=new JavaScriptSerializer{RecursionLimit=24,MaxJsonLength=1024*1024}.DeserializeObject(Utf8.GetString(packet,(int)stream.Position,n)) as Dictionary<string,object>;
      // This is discovery, not login. Neither the remote game version,
      // a protocol number nor a particular mod list is required or compared.
      if(obj==null||!obj.ContainsKey("description"))return null;
      var ver=obj.ContainsKey("version")?obj["version"] as Dictionary<string,object>:null;
      var players=obj.ContainsKey("players")?obj["players"] as Dictionary<string,object>:null;
      if(ver==null&&players==null)return null;
      string version=ver==null||!ver.ContainsKey("name")?"":SafeText.Clean(ver["name"] as string,32);
      if(version.Length==0)version="版本未报告";
      // Do not derive a public title from the MOTD or save name.
      const string title="好友的世界";
      return new WorldInfo{Title=title,Version=version,Players=Count(players,"online"),Max=Count(players,"max")};
     }
    }
   }
  }catch{return null;}
 }
 public static void Announce(int port,string title){
  string label=SafeText.Clean(title,52);
  byte[] data=Encoding.UTF8.GetBytes("[MOTD]"+label+"[/MOTD][AD]"+port+"[/AD]");
  using(var s=new UdpClient(new IPEndPoint(IPAddress.Loopback,0))){
   s.Send(data,data.Length,new IPEndPoint(IPAddress.Loopback,4445));
  }
 }
}
}
