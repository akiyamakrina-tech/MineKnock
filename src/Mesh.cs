using System;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Diagnostics;
using System.Threading;
using System.Net.Sockets;
namespace Redstone {
internal class LinkError:Exception{public LinkError(string text):base(text){}}
internal sealed class Mesh:IDisposable {
 RuntimeFiles runtime;
 string engine {get{return runtime.Folder;}}
 Process core;int rpc; public int Socks{get;private set;}
 IntPtr job; readonly object sync=new object();
 bool closed;
 internal int CoreId {get{lock(sync){return core==null?-1:core.Id;}}}
 [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr CreateJobObject(IntPtr attr,string name);
 [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetInformationJobObject(IntPtr h,int cls,IntPtr buf,uint size);
 [DllImport("kernel32.dll")]static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 void InitJob(){
  job=CreateJobObject(IntPtr.Zero,null);
  int size=IntPtr.Size==8?144:112;
  var data=Marshal.AllocHGlobal(size);
  try{
   Marshal.Copy(new byte[size],0,data,size);Marshal.WriteInt32(data,16,0x2000);
   if(job==IntPtr.Zero||!SetInformationJobObject(job,9,data,(uint)size))throw new LinkError("无法托管联机进程，请在普通桌面运行。");
  }finally{Marshal.FreeHGlobal(data);}
 }
 public static int Free(){
  TcpListener t=new TcpListener(IPAddress.Loopback,0);t.ExclusiveAddressUse=true;
  try{t.Start();return ((IPEndPoint)t.LocalEndpoint).Port;}finally{t.Stop();}
 }
 ProcessStartInfo Proc(string name,string args){
  var si=new ProcessStartInfo(Path.Combine(engine,name+".exe"),args){WorkingDirectory=engine,CreateNoWindow=true,UseShellExecute=false,
   RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
  si.EnvironmentVariables.Clear();
  foreach(var key in new[]{"SystemRoot","WINDIR","TEMP","TMP"}){
   var value=Environment.GetEnvironmentVariable(key);
   if(!String.IsNullOrEmpty(value))si.EnvironmentVariables[key]=value;
  }
  si.EnvironmentVariables["PATH"]=Environment.SystemDirectory;
  return si;
 }
 public void Start(string key,int gate,string device,int address,bool invitation=false){
  Ids.Check(key);Ids.Check(device);
  if(gate<1||gate>65535||address<1||address>254)throw new InvalidDataException();
  var ready=RuntimeFiles.Open();
  lock(sync){
   if(closed){ready.Dispose();throw new OperationCanceledException();}
   runtime=ready;
  }
  rpc=Free(); do{Socks=Free();}while(Socks==rpc);
  string node=(invitation?"RA4-":"RS4-")+gate+"-"+Ids.Tag(key,device);
  string args="-c - --no-tun --secure-mode true --enable-encryption true --use-smoltcp --bind-device false --disable-upnp --disable-relay-data --private-mode --disable-kcp-input --disable-quic-input --console-log-level error --udp-whitelist 0 --tcp-whitelist "+gate+" --ipv4 10.126.126."+address+"/24 --rpc-portal-whitelist 127.0.0.1/32 -r 127.0.0.1:"+rpc+" --hostname "+node;
  string route=" -l udp://0.0.0.0:0 tcp://0.0.0.0:0 -p tcp://easytier.weiai.org.cn:11010 tcp://225284.xyz:11010";
#if LAB
  route=LabMode.Route(invitation);
#endif
  var si=Proc("easytier-core",args+route);
  si.RedirectStandardInput=true;
  si.EnvironmentVariables["ET_MACHINE_ID"]=Guid.NewGuid().ToString("D");
  string network="rs4-"+Ids.Hash("RS4 discovery "+key).Substring(0,24).ToLowerInvariant();
  string secret=Ids.Hash("RS4 transport "+key);
  lock(sync){
   if(closed)throw new OperationCanceledException();
   InitJob();core=Process.Start(si);
   if(!AssignProcessToJobObject(job,core.Handle)){try{core.Kill();}catch{}throw new LinkError("无法托管联机核心，请在普通桌面启动。");}
   core.BeginOutputReadLine();core.BeginErrorReadLine();
   // Using --socks5 here would listen on all interfaces. The TOML stream
   // explicitly binds the internal transport to 127.0.0.1, never 0.0.0.0.
   // Keep credentials out of arguments, environment, disk and CLI output.
   var input=Encoding.ASCII.GetBytes("socks5_proxy=\"socks5://127.0.0.1:"+Socks+"\"\n"+
    "[network_identity]\nnetwork_name=\""+network+"\"\nnetwork_secret=\""+secret+"\"\n");
   try{core.StandardInput.BaseStream.Write(input,0,input.Length);}
   finally{Array.Clear(input,0,input.Length);core.StandardInput.Close();}
  }
 }
 public void RequireProxy(){
  if(!TcpOwners.Owns(CoreId,Socks))throw new IOException();
 }
 public void EnsureAlive(){
  lock(sync){
   if(closed)throw new OperationCanceledException();
   if(core==null||core.HasExited){
    string err=core==null?"":core.ExitCode.ToString("X8");
    string help=err=="C0000135"?"请检查 Windows 运行库。":"请检查安全软件记录，再点「刷新」。";
    throw new LinkError("联机核心退出 ("+err+")，"+help);
   }
  }
 }
 public static string Field(Dictionary<string,string> d,string k){
  string v;return d.TryGetValue(k,out v)&&v!=null?v:"";
 }
 static async System.Threading.Tasks.Task<string> ReadBounded(StreamReader output){
  char[] buffer=new char[4096];var text=new StringBuilder();
  int count;
  while((count=await output.ReadAsync(buffer,0,buffer.Length).ConfigureAwait(false))!=0){
   if(text.Length+count>262144)throw new InvalidDataException();
   text.Append(buffer,0,count);
  }
  return text.ToString();
 }
 public List<Dictionary<string,string>> Rows(){
  EnsureAlive();
  var ports=TcpOwners.Read();int id=CoreId;
  if(!ports.Any(a=>a.Port==rpc&&a.Pid==id)||!ports.Any(a=>a.Port==Socks&&a.Pid==id))throw new IOException("waiting for core");
  using(var p=Process.Start(Proc("easytier-cli","-p 127.0.0.1:"+rpc+" -o json peer"))){
   var body=ReadBounded(p.StandardOutput);p.BeginErrorReadLine();
   if(!p.WaitForExit(3300)){try{p.Kill();}catch{}throw new IOException();}
   if(p.ExitCode!=0||!body.Wait(800))throw new IOException();
   var data=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=8}.Deserialize<List<Dictionary<string,string>>>(body.Result);
   if(data==null||!data.Any(d=>Field(d,"cost")=="Local"))throw new IOException();
   return data;
  }
 }
 public void Dispose(){
  lock(sync){
   if(closed)return;closed=true;
   if(job!=IntPtr.Zero){CloseHandle(job);job=IntPtr.Zero;}
   if(core!=null){try{core.Dispose();}catch{}core=null;}
   if(runtime!=null)runtime.Dispose();
  }
 }
}
}
