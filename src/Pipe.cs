using System;
using System.Text;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Collections.Generic;
using System.Linq;
namespace Redstone {
internal static class Wire {
 static readonly UTF8Encoding utf=new UTF8Encoding(false,true);
 public static void Close(TcpClient c){try{c.Close();}catch{}}
 public static TcpListener Listen(){
  var l=new TcpListener(IPAddress.Loopback,0);l.ExclusiveAddressUse=true;l.Start(32);return l;
 }
 public static int Port(TcpListener l){return ((IPEndPoint)l.LocalEndpoint).Port;}
 public static async Task<byte[]> Get(Stream s,int n){
  var b=new byte[n];
  for(int p=0;p<n;){
   int k=await s.ReadAsync(b,p,n-p).ConfigureAwait(false);
   if(k<=0)throw new EndOfStreamException();
   p+=k;
  }
  return b;
 }
 public static async Task<string> Read(Stream s){
  var head=await Get(s,2).ConfigureAwait(false); int n=head[0]*256+head[1];
  if(n==0||n>12288)throw new InvalidDataException();
  return utf.GetString(await Get(s,n).ConfigureAwait(false));
 }
 public static Task Write(Stream s,string text){
  var b=utf.GetBytes(text);
  if(b.Length<1||b.Length>12288)throw new InvalidDataException();
  var msg=new byte[b.Length+2];msg[0]=(byte)(b.Length>>8);msg[1]=(byte)b.Length;
  Buffer.BlockCopy(b,0,msg,2,b.Length);return s.WriteAsync(msg,0,msg.Length);
 }
 public static async Task Tunnel(TcpClient socket,int socks,IPAddress address,int gate) {
  socket.NoDelay=true;
  await socket.ConnectAsync(IPAddress.Loopback,socks).ConfigureAwait(false);
  NetworkStream s=socket.GetStream();
  await s.WriteAsync(new byte[]{5,1,0},0,3).ConfigureAwait(false);
  var reply=await Get(s,2).ConfigureAwait(false);
  if(reply[0]!=5||reply[1]!=0)throw new IOException();
  var ip=address.GetAddressBytes();
  if(ip.Length!=4||ip[0]!=10||ip[1]!=126||ip[2]!=126||ip[3]==0||ip[3]==255)throw new IOException();
  var connect=new byte[]{5,1,0,1,ip[0],ip[1],ip[2],ip[3],(byte)(gate>>8),(byte)gate};
  await s.WriteAsync(connect,0,10).ConfigureAwait(false);
  var h=await Get(s,4).ConfigureAwait(false);
  if(h[0]!=5||h[1]!=0)throw new IOException();
  int l=h[3]==1?4:h[3]==4?16:h[3]==3?(await Get(s,1).ConfigureAwait(false))[0]:0;
  if(l==0)throw new IOException();
  await Get(s,l+2).ConfigureAwait(false);
 }
 // Additional group-membership check. EasyTier handles encryption. Before
 // sharing any metadata or opening a game stream, require a fresh proof
 // from both peers. A network name, port, or gateway banner is insufficient.
 public static byte[] Key(string secret){return Encoding.ASCII.GetBytes(Ids.Hash("RS4 gate "+Ids.Check(secret)));}
 static byte[] Proof(byte[] key,byte direction,byte[] fromServer,byte[] fromClient){
  byte[] pair=new byte[65];pair[0]=direction;
  Buffer.BlockCopy(fromServer,0,pair,1,32);Buffer.BlockCopy(fromClient,0,pair,33,32);
  using(var hmac=new HMACSHA256(key))return hmac.ComputeHash(pair);
 }
 static void Check(byte[] expected,byte[] actual){
  if(actual==null||actual.Length!=32)throw new InvalidDataException();
  int diff=0;for(int i=0;i<32;i++)diff|=expected[i]^actual[i];
  if(diff!=0)throw new InvalidDataException();
 }
 public static async Task Prove(Stream s,byte[] key,bool server){
  if(server){
   var a=Ids.Random(32);await s.WriteAsync(a,0,32).ConfigureAwait(false);
   var b=await Get(s,32).ConfigureAwait(false);
   Check(Proof(key,1,a,b),await Get(s,32).ConfigureAwait(false));
   await s.WriteAsync(Proof(key,2,a,b),0,32).ConfigureAwait(false);
  }else{
   var a=await Get(s,32).ConfigureAwait(false);var b=Ids.Random(32);
   byte[] reply=new byte[64];Buffer.BlockCopy(b,0,reply,0,32);
   Buffer.BlockCopy(Proof(key,1,a,b),0,reply,32,32);
   await s.WriteAsync(reply,0,64).ConfigureAwait(false);
   Check(Proof(key,2,a,b),await Get(s,32).ConfigureAwait(false));
  }
 }
 public static async Task Bridge(TcpClient a,TcpClient b,Stream sa){
  a.NoDelay=b.NoDelay=true;var sb=b.GetStream();
  var up=sa.CopyToAsync(sb,32768);var down=sb.CopyToAsync(sa,32768);
  var end=await Task.WhenAny(up,down).ConfigureAwait(false);
  if(end.Status==TaskStatus.RanToCompletion){
   try{(end==up?b:a).Client.Shutdown(SocketShutdown.Send);}catch{}
   await Task.WhenAny(end==up?down:up,Task.Delay(1100)).ConfigureAwait(false);
  }
  Close(a);Close(b);
  try{await Task.WhenAll(up,down).ConfigureAwait(false);}catch{}
 }
 public static async Task Accept(TcpListener l,Func<TcpClient,Task> handle,CancellationToken ct,int max=40){
  var cap=new SemaphoreSlim(max);
  using(ct.Register(delegate{try{l.Stop();}catch{}})){
   while(!ct.IsCancellationRequested){
    try{
     var c=await l.AcceptTcpClientAsync().ConfigureAwait(false);
     if(!cap.Wait(0)){Close(c);continue;}
     Handle(c,handle,cap,ct);continue;
    }catch{if(ct.IsCancellationRequested)break;}
    await Task.Delay(400).ConfigureAwait(false);
   }
  }
 }
 static async void Handle(TcpClient c,Func<TcpClient,Task> handle,SemaphoreSlim cap,CancellationToken ct){
  try{
   using(c)using(ct.Register(delegate{Close(c);})){
    c.NoDelay=true;
    await handle(c).ConfigureAwait(false);
   }
  }catch{}finally{cap.Release();}
 }
 public static string Status(string nickname,WorldInfo w){
  return "R4\t"+nickname+(w==null?"":"\t"+w.Id+"\t"+"好友的世界"+"\t"+w.Version+"\t"+w.Players+"\t"+w.Max);
 }
 public static WorldInfo Decode(string data,out string nickname){
  var a=data.Split('\t');
  if((a.Length!=2&&a.Length!=7)||a[0]!="R4")throw new InvalidDataException();
  nickname=SafeText.Clean(a[1],16);
  if(nickname.Length==0)throw new InvalidDataException();
  if(a.Length==2)return null;
  Guid g;
  if(!Guid.TryParseExact(a[2],"N",out g))throw new InvalidDataException();
  var info=new WorldInfo{Id=g.ToString("N"),Title="好友的世界",Version=SafeText.Clean(a[4],32),Players=Int32.Parse(a[5]),Max=Int32.Parse(a[6])};
  if(info.Title.Length==0||info.Version.Length==0||info.Players<0||info.Max<0||info.Max>100000||info.Players>100000)throw new InvalidDataException();
  return info;
 }
}
}
