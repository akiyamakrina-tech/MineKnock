using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace Redstone {
internal sealed class Endpoint {
 internal string Key,Cost,Latency,Loss,Tag;
 internal IPAddress IP;
 internal int Gate;
 static readonly Regex Label=new Regex(@"\AR([AS])4-(\d{1,5})-([A-Fa-f0-9]{20})\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 internal static IEnumerable<Endpoint> List(List<Dictionary<string,string>> rows,bool invite){
  string self=Mesh.Field(rows.First(d=>Mesh.Field(d,"cost")=="Local"),"ipv4");
  if(String.IsNullOrEmpty(self))yield break;
  foreach(var row in rows){
   string host=Mesh.Field(row,"hostname"),addr=Mesh.Field(row,"ipv4");
   var m=Label.Match(host);IPAddress ip;int port;
   if(!m.Success||m.Groups[1].Value.ToUpperInvariant()!=(invite?"A":"S")||
      self==addr||!addr.StartsWith("10.126.126.",StringComparison.Ordinal)||!IPAddress.TryParse(addr,out ip)||
      ip.ToString()!=addr||!Int32.TryParse(m.Groups[2].Value,out port)||port<1||port>65535)continue;
   yield return new Endpoint{Key=host+"/"+addr,IP=ip,Gate=port,Tag=m.Groups[3].Value.ToUpperInvariant(),
    Cost=Mesh.Field(row,"cost").ToLowerInvariant(),Latency=SafeText.Clean(Mesh.Field(row,"lat_ms"),12),
    Loss=SafeText.Clean(Mesh.Field(row,"loss_rate"),14)};
  }
 }
 internal async Task<SslStream> Open(Mesh mesh,TcpClient client,Device local,string pin,byte[] key){
  mesh.RequireProxy();
  await Wire.Tunnel(client,mesh.Socks,IP,Gate).ConfigureAwait(false);
  await Wire.Prove(client.GetStream(),key,false).ConfigureAwait(false);
  return await local.Secure(client,false,id=>id==pin).ConfigureAwait(false);
 }
}
internal sealed class Remote:IDisposable {
 readonly CancellationTokenSource stop=new CancellationTokenSource();
 readonly Mesh mesh;
 readonly Endpoint peer;
 readonly Device local;
 readonly byte[] key;
 readonly Action<string> update;
 volatile string alias,link,latency,loss;
 volatile WorldInfo room;
 volatile bool ready,active,retired;
 readonly object streams=new object();
 int n;
 public bool InUse{get{lock(streams)return n>0;}}
 public bool Seal(){
  lock(streams){retired=true;active=ready=false;room=null;return n>0;}
 }
 volatile int port;
 public int Skips;
 public readonly string Id;
 public Remote(Mesh path,Endpoint target,string member,Device device,string secret,Action<string> changed){
  mesh=path;peer=target;Id=member;local=device;key=Wire.Key(secret);update=changed;Stats(target);
 }
 public void Stats(Endpoint p){link=p.Cost;latency=p.Latency;loss=p.Loss;Skips=0;}
 public void Start(){Task.Run((Func<Task>)Watch);Task.Run((Func<Task>)Announce);}
 public Friend View(){
  if(!active)return null;
  var w=room;int p=port;bool ok=w!=null&&ready&&p!=0;
  return new Friend{Id=Id,Name=alias,Direct=link=="p2p",Route=link=="p2p"?"P2P 直连":link=="relay"?"中转":"已连接",
   Delay=latency,Loss=loss,World=ok?w:null,Connect=ok?"127.0.0.1:"+p:""};
 }
 async Task Accept(TcpClient c){
  WorldInfo x;
  lock(streams){
   x=room;
   if(retired||x==null||!active||stop.IsCancellationRequested)return;
   n++;
  }
  try{await Join(c,x).ConfigureAwait(false);}
  finally{lock(streams)n--;}
 }
 async Task Join(TcpClient c,WorldInfo x){
  using(var line=new TcpClient(AddressFamily.InterNetwork))
  using(stop.Token.Register(delegate{Wire.Close(line);})){
   using(var tm=new Timer(delegate{Wire.Close(line);},null,9500,Timeout.Infinite))
   using(var ssl=await peer.Open(mesh,line,local,Id,key).ConfigureAwait(false)){
    await Wire.Write(ssl,"RS4 JOIN "+x.Id).ConfigureAwait(false);
    if(await Wire.Read(ssl).ConfigureAwait(false)!="RS4 OK"||stop.IsCancellationRequested)return;
    tm.Change(Timeout.Infinite,Timeout.Infinite);
    await Wire.Bridge(line,c,ssl).ConfigureAwait(false);
   }
  }
 }
 async Task Watch(){
  var ct=stop.Token;
  while(!ct.IsCancellationRequested&&!retired){
   try{
    using(var c=new TcpClient(AddressFamily.InterNetwork))
    using(ct.Register(delegate{Wire.Close(c);}))
    using(var tm=new Timer(delegate{Wire.Close(c);},null,10000,Timeout.Infinite))
    using(var ssl=await peer.Open(mesh,c,local,Id,key).ConfigureAwait(false)){
     await Wire.Write(ssl,"RS4 WATCH").ConfigureAwait(false);
     while(!ct.IsCancellationRequested&&!retired){
      string data=await Wire.Read(ssl).ConfigureAwait(false);
      if(retired)return;
      if(data.StartsWith("ACL ",StringComparison.Ordinal)){update(data.Substring(4));continue;}
      string display;var world=Wire.Decode(data,out display);
      tm.Change(12500,Timeout.Infinite);alias=display;
      var last=room;
      if(world==null||last==null||world.Id!=last.Id)ready=false;
      if(world!=null&&port==0){
       var l=Wire.Listen();port=Wire.Port(l);RunListener(l,ct);
      }
      room=world;active=true;
     }
    }
   }catch{}
   room=null;active=false;ready=false;
   if(!ct.IsCancellationRequested)await Task.Delay(1250).ConfigureAwait(false);
  }
 }
 async void RunListener(TcpListener l,CancellationToken ct){
  try{await Wire.Accept(l,Accept,ct,4).ConfigureAwait(false);}catch{}finally{try{l.Stop();}catch{}}
 }
 async Task Announce(){
  var ct=stop.Token;var sw=Stopwatch.StartNew();long next=0;
  while(!ct.IsCancellationRequested&&!retired){
   var x=room;int p=port;
   if(active&&x!=null&&p>0){
    if(!ready||sw.ElapsedMilliseconds>=next){
     var probe=Minecraft.Ping(p,5800);var now=room;
     if(ct.IsCancellationRequested)break;
     if(now!=null&&x.Id==now.Id&&probe!=null){ready=true;next=sw.ElapsedMilliseconds+25000;}
     else ready=false;
    }
    var r=room;
    if(!retired&&ready&&r!=null&&r.Id==x.Id&&!ct.IsCancellationRequested){
     try{Minecraft.Announce(p,"好友 · "+alias+" 的世界");}catch{}
    }
   }
   await Task.Delay(ready?1300:1050).ConfigureAwait(false);
  }
 }
 public void Dispose(){if(!stop.IsCancellationRequested){stop.Cancel();room=null;active=false;ready=false;}}
}
}
