using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Net.Security;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Redstone {
// Only the loopback gateway is exposed inside the overlay. No remote request
// accepts an IP, destination port, executable or file path.
internal sealed class Gateway:IDisposable {
 readonly object sync=new object();
 readonly CancellationTokenSource stop=new CancellationTokenSource();
 readonly TcpListener listener;
 readonly Task accepting;
 readonly Func<string> nick;
 readonly Device local;
 readonly byte[] key;
 readonly Dictionary<TcpClient,string> watches=new Dictionary<TcpClient,string>();
 readonly Dictionary<TcpClient,string> games=new Dictionary<TcpClient,string>();
 readonly Dictionary<TcpClient,TcpClient> paths=new Dictionary<TcpClient,TcpClient>();
 readonly SessionBudget budget;
 volatile bool retired;
 volatile Roster acl;
 volatile Source current;
 public Source Current{get{return current;}}
 public int Port{get{return Wire.Port(listener);}}
 public int Streams{get{lock(sync)return games.Count;}}
 public Gateway(Func<string> nickname,Device device,Roster initial,SessionBudget limits){
  budget=limits;
  nick=nickname;local=device;acl=initial;key=Wire.Key(initial.Secret);
  listener=Wire.Listen();accepting=Wire.Accept(listener,Serve,stop.Token);
 }
 public void Seal(){
  lock(sync){
   retired=true;
   foreach(var c in watches.Keys.ToArray())Wire.Close(c);
  }
 }
 bool Trusted(string id){return !retired&&!stop.IsCancellationRequested&&id!=local.Id&&acl.Contains(id);}
 void CloseGame(TcpClient c){
  Wire.Close(c);TcpClient path;if(paths.TryGetValue(c,out path))Wire.Close(path);
 }
 // Re-check under the same lock that registers streams. A completed handshake
 // must not win a race with a kick or a change of world.
 public void Apply(Roster next){
  lock(sync){
   if(next.Team!=acl.Team||next.Owner!=acl.Owner||next.Revision<acl.Revision)throw new InvalidDataException();
   acl=next;
   foreach(var p in games.ToArray())if(!next.Contains(p.Value))CloseGame(p.Key);
   foreach(var p in watches.ToArray())if(!Trusted(p.Value))Wire.Close(p.Key);
  }
 }
 public void Set(Source next){
  lock(sync){
   if(stop.IsCancellationRequested)next=null;
   var before=current;current=next;
   if(before!=null&&(next==null||next.Room.Id!=before.Room.Id)){
    foreach(var c in games.Keys.ToArray())CloseGame(c);
   }
  }
 }
 async Task Serve(TcpClient c){
  if(retired)return;
  SslStream ssl;string hello;
  using(var timeout=new Timer(delegate{Wire.Close(c);},null,8000,Timeout.Infinite)){
   await Wire.Prove(c.GetStream(),key,true).ConfigureAwait(false);
   ssl=await local.Secure(c,true,Trusted).ConfigureAwait(false);
   try{hello=await Wire.Read(ssl).ConfigureAwait(false);}catch{ssl.Dispose();throw;}
  }
  using(ssl){
   string id=Ids.Finger(ssl.RemoteCertificate);
   if(hello=="RS4 WATCH")await Watch(c,ssl,id).ConfigureAwait(false);
   else await Join(c,ssl,id,hello).ConfigureAwait(false);
  }
 }
 async Task Watch(TcpClient c,SslStream ssl,string id){
  lock(sync){
   if(!Trusted(id))return;
   foreach(var old in watches.Where(x=>x.Value==id).Select(x=>x.Key).ToArray())Wire.Close(old);
   watches.Add(c,id);
  }
  try{
   string last=null;long sent=0;
   using(var clock=new Timer(delegate{Wire.Close(c);},null,12000,Timeout.Infinite)){
    for(int frame=0;Trusted(id);frame++){
     var version=acl;
     if(!version.Contains(id))return;
     if(version.Revision!=sent){
      // A new transport secret is sent only over an authenticated, encrypted
      // channel to members of the new roster. Removed devices receive nothing.
      await Wire.Write(ssl,"ACL "+version.Grant).ConfigureAwait(false);
      sent=version.Revision;
     }
     var src=current;
     string data=Wire.Status(nick(),src==null?null:src.Room);
     if(last!=data||frame%10==0){
      await Wire.Write(ssl,data).ConfigureAwait(false);last=data;clock.Change(12000,Timeout.Infinite);
     }
     await Task.Delay(300,stop.Token).ConfigureAwait(false);
    }
   }
  }finally{lock(sync)watches.Remove(c);}
 }
 async Task Join(TcpClient c,SslStream ssl,string id,string hello){
  var room=current;
  if(room==null||hello!="RS4 JOIN "+room.Room.Id||!room.Alive())return;
  using(var game=new TcpClient(AddressFamily.InterNetwork)){
   lock(sync){
    if(!Trusted(id)||current==null||current.Room.Id!=room.Room.Id||!budget.Reserve(id))return;
    games.Add(c,id);paths.Add(c,game);
   }
   try{
    using(var timer=new Timer(delegate{Wire.Close(game);Wire.Close(c);},null,4000,Timeout.Infinite)){
     await game.ConnectAsync(System.Net.IPAddress.Loopback,room.Port).ConfigureAwait(false);
     if(!room.Alive()||!Trusted(id)||current==null||current.Room.Id!=room.Room.Id)return;
     await Wire.Write(ssl,"RS4 OK").ConfigureAwait(false);
    }
    await Wire.Bridge(c,game,ssl).ConfigureAwait(false);
   }finally{lock(sync){games.Remove(c);paths.Remove(c);budget.Release(id);}}
  }
 }
 public void Dispose(){
  stop.Cancel();Set(null);try{listener.Stop();if(accepting.IsFaulted)accepting.Wait(0);}catch{}
 }
}
}
