using System;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace Redstone {
// Two independent networks. A temporary network has no game gateway, peer
// list, roster request method or forwarding path. Even the first caller must
// prove possession of a fresh key and obtain explicit desktop approval.
internal sealed class Admission {
 internal readonly Ticket Pass;
 internal readonly bool Host;
 readonly object sync;
 readonly Device device;
 readonly string name;
 readonly CancellationTokenSource stop=new CancellationTokenSource();
 readonly Action<Admission,string> finish;
 readonly Func<Admission,Roster,bool> accept;
 readonly byte[] key;
 readonly Stopwatch drain=new Stopwatch();
 string applicant,label;
 Roster delivery;
 bool spent,closed;
 internal string State{get;private set;}
 internal bool Pending{get{return Host&&applicant!=null&&!spent&&Pass.Open;}}
 internal string Applicant{get{return Pending?applicant:"";}}
 internal string ApplicantName{get{return Pending?label:"";}}
 internal string Code{get{return Host&&!spent&&applicant==null&&Pass.Open?Pass.Code:"";}}
 internal int Remaining{get{return spent?0:Pass.Remaining;}}
 internal string Check{get{return Pending?Pass.Compare(applicant):Host||spent?"":Pass.Compare(device.Id);}}
 internal bool Spent{get{return spent;}}
 internal Admission(object guard,Device local,string nick,Ticket ticket,bool hosting,
    Action<Admission,string> done,Func<Admission,Roster,bool> join){
  sync=guard;device=local;name=nick;Pass=ticket;Host=hosting;finish=done;accept=join;
  key=Wire.Key(ticket.Seed);State=hosting?"正在准备邀请":"正在寻找队长";
 }
 internal void Start(){Task.Run((Func<Task>)Run);}
 // These state transitions and the profile write share the Hub's monitor.
 // Each ticket binds to one connection. No fallback to another claimant.
 internal bool Claim(string id,string nick){
  lock(sync){
   if(closed||spent||!Host||!Pass.Open||applicant!=null||id==device.Id)return false;
   label=Ids.Name(nick);applicant=Ids.Check(id);State="请核对双方校验码";return true;
  }
 }
 internal void Decide(Roster grant,Action persist){
  lock(sync){
   if(closed||!Pending||(grant!=null&&(grant.Team!=Pass.Team||grant.Owner!=Pass.Owner||!grant.Contains(applicant))))
    throw new InvalidOperationException();
   spent=true;drain.Start();
   if(grant!=null)persist();
   delivery=grant;State=grant!=null?"已同意，邀请已失效":"已拒绝，邀请已失效";
  }
 }
 internal void Stop(){
  lock(sync){if(closed)return;closed=spent=true;stop.Cancel();}
 }
 async Task Serve(TcpClient c){
  if(!Host)return;
  lock(sync)if(closed||spent||applicant!=null||!Pass.Open)return;
  bool bound=false;string outcome="对方已离线。此邀请已失效，请重新邀请。";
  try{
   using(var clock=new Timer(delegate{Wire.Close(c);},null,9000,Timeout.Infinite)){
    await Wire.Prove(c.GetStream(),key,true).ConfigureAwait(false);
    using(var ssl=await device.Secure(c,true,id=>id!=device.Id).ConfigureAwait(false)){
     var line=await Wire.Read(ssl).ConfigureAwait(false);
     var id=Ids.Finger(ssl.RemoteCertificate);
     if(line.Length>64||!line.StartsWith("APPLY ",StringComparison.Ordinal)||!Claim(id,line.Substring(6))){
      await Wire.Write(ssl,"CLOSED").ConfigureAwait(false);return;
     }
     bound=true;
     while(true){
      bool voted;Roster approved;
      lock(sync){
       if(closed||(!spent&&!Pass.Open))return;
       voted=spent;approved=delivery;
      }
      clock.Change(7500,Timeout.Infinite);
      if(voted){
       outcome=approved==null?"已拒绝，邀请已作废。":"已批准，但没收到对方的确认。可重新邀请同一设备。";
       if(approved==null){await Wire.Write(ssl,"DENIED").ConfigureAwait(false);return;}
       await Wire.Write(ssl,"GRANT "+approved.Grant).ConfigureAwait(false);
       if(await Wire.Read(ssl).ConfigureAwait(false)=="SAVED")outcome="新设备已加入，邀请已失效。";
       return;
      }
      await Wire.Write(ssl,"WAIT").ConfigureAwait(false);
      if(await Wire.Read(ssl).ConfigureAwait(false)!="HERE")return;
      await Task.Delay(550,stop.Token).ConfigureAwait(false);
     }
    }
   }
  }finally{if(bound)finish(this,outcome);}
 }
 async Task<string> Apply(Endpoint target,Mesh path){
  bool connected=false;
  try{
   using(var c=new TcpClient(AddressFamily.InterNetwork))
   using(stop.Token.Register(delegate{Wire.Close(c);}))
   using(var clock=new Timer(delegate{Wire.Close(c);},null,9500,Timeout.Infinite))
   using(var ssl=await target.Open(path,c,device,Pass.Owner,key).ConfigureAwait(false)){
    connected=true;
    await Wire.Write(ssl,"APPLY "+name).ConfigureAwait(false);
    while(!stop.IsCancellationRequested){
     var reply=await Wire.Read(ssl).ConfigureAwait(false);
     clock.Change(9500,Timeout.Infinite);
     if(reply=="WAIT"){
      lock(sync)State="等待队长核对校验码";
      await Wire.Write(ssl,"HERE").ConfigureAwait(false);continue;
     }
     if(reply=="DENIED")return "队长已拒绝。请使用新邀请。";
     if(!reply.StartsWith("GRANT ",StringComparison.Ordinal))return "邀请已被使用或撤销。";
     var list=Roster.Read(reply.Substring(6),Pass.Owner,Pass.Team,device.Id,0);
     if(!accept(this,list))return "未能保存入队授权，原小队未变。";
     lock(sync){spent=true;State="已入队，邀请已失效";}
     try{await Wire.Write(ssl,"SAVED").ConfigureAwait(false);await Task.Delay(180).ConfigureAwait(false);}catch{}
     return "已加入小队，世界分享默认关闭。";
    }
   }
  }catch{
   if(connected)return "邀请通道已断开，请向队长索取新邀请。";}
  return null;
 }
 async Task Run(){
  string note="邀请已到期，请重新生成。";TcpListener listener=null;Task serve=null;
  try{
   using(var path=new Mesh()){
    listener=Wire.Listen();
    serve=Wire.Accept(listener,Serve,stop.Token,4);
    // Invitation host always uses slot 1. Different, random slots let a second
    // claimant reach the gate for an immediate refusal without a DHCP wait.
    path.Start(Pass.Seed,Wire.Port(listener),device.Id,Host?1:2+Ids.Random(1)[0]%253,true);
    lock(sync)if(Host&&!spent&&applicant==null)State="等待好友使用";
    int errors=0;var search=Stopwatch.StartNew();
    while(!stop.IsCancellationRequested){
     lock(sync){
      if(spent){
       if(drain.ElapsedMilliseconds>9500){note=State;break;}
      }else if(!Pass.Open)break;
     }
     path.EnsureAlive();
     if(!Host){
      if(search.Elapsed.TotalSeconds>=45){note="找不到队长。邀请可能已作废，或对方暂时离线。";break;}
      Endpoint endpoint=null;
      try{
       string pin=Ids.Tag(Pass.Seed,Pass.Owner);
       var rows=path.Rows();
       endpoint=Endpoint.List(rows,true).FirstOrDefault(x=>x.Tag==pin);errors=0;
      }catch{if(++errors>15)throw new IOException();}
      if(endpoint!=null){
       string result=await Apply(endpoint,path).ConfigureAwait(false);
       if(result!=null){note=result;break;}
      }
     }
     await Task.Delay(Host?230:690,stop.Token).ConfigureAwait(false);
    }
   }
  }catch(OperationCanceledException){}
   catch(LinkError e){note=e.Message;}
   catch{note="临时邀请网络未能启动，请刷新后再试。";}
  finally{
   finish(this,note);Stop();
   if(listener!=null)try{listener.Stop();}catch{}
   if(serve!=null&&serve.IsFaulted)try{serve.Wait(0);}catch{}
  }
 }
}
}
