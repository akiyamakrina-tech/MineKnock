using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Windows;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Redstone {
internal static class Checks {
 static int count;
 static void Check(bool ok,string description){
  if(!ok)throw new Exception(description);
  count++;
 }
 static void Deny(Action f,string name){
  try{f();}catch(Exception e){
   if(e is InvalidDataException||e is InvalidOperationException||e is IOException||e is CryptographicException||e is FormatException||e is ArgumentException){count++;return;}
   throw;
  }
  throw new Exception("Expected refusal: "+name);
 }
 static void Identities(Device a,Device b,Device c){
  var initial=Roster.Create(a,"Leader");
  var enrolled=initial.Add(a,b.Id,"Same Name");
  var full=enrolled.Add(a,c.Id,"Same Name");
  var grant=Roster.Read(full.Grant,a.Id,initial.Team,c.Id,0);
  Check(grant.People.Count==3&&grant.Address(c.Id)==3&&grant.Address(b.Id)==2,"signed names");
  Check(full.Add(a,b.Id,"Changed").Address(b.Id)==2,"replacement keeps slot");
  Check(grant.ForTag(Ids.Tag(grant.Secret,b.Id))==b.Id,"private routing");
  Check(grant.ForTag(Ids.Tag(grant.Secret,Ids.New()))==null,"unapproved routing");
  Deny(()=>initial.Add(b,c.Id,"Other"),"non-owner add");
  Deny(()=>full.Without(c,b.Id),"non-owner remove");
  Deny(()=>full.Without(a,a.Id),"remove leader");
  Deny(()=>Roster.Read(full.Grant,b.Id,full.Team,c.Id,0),"different owner");
  Deny(()=>Roster.Read(full.Grant,a.Id,Ids.New(),c.Id,0),"different team");
  Deny(()=>Roster.Read(full.Grant.Replace(full.Secret,Ids.New()),a.Id,full.Team,c.Id,0),"tampered key");
  Deny(()=>Roster.Read(full.Grant.Replace(c.Id,Ids.New()),a.Id,full.Team,b.Id,0),"tampered membership");
  Deny(()=>Roster.Read(enrolled.Grant,a.Id,full.Team,b.Id,full.Revision),"downgrade");
  Deny(()=>Roster.Read(full.Grant,a.Id,full.Team,b.Id,full.Revision),"same revision");
  Deny(()=>Roster.Read(full.Grant,a.Id,full.Team,Ids.New(),0),"absent claimant");
  var removed=full.Without(a,b.Id);
  Deny(()=>Roster.Read(removed.Grant,a.Id,full.Team,b.Id,0),"kicked device");
  Check(!removed.Contains(b.Id)&&removed.Contains(c.Id)&&removed.Secret!=full.Secret,"secret rotation");
  var x=initial;
  for(int i=1;i<Roster.Limit;i++)x=x.Add(a,Ids.New(),"New");
  Deny(()=>x.Add(a,Ids.New(),"overflow"),"member cap");
  string name=SafeText.Clean("x\t\n\u202E\u2069[AD]§2",16);
  Check(name=="x【AD】","nickname sanitization");
  var prior=Ticket.Make(full);var other=Ticket.Make(full);
  string bad=prior.Code.Substring(0,150)+(prior.Code.EndsWith("E")?"A":"E");
  Check(prior.Seed!=other.Seed&&!prior.Code.Contains(full.Secret),"ticket separation");
  Check(Ticket.Parse(bad)==null&&Ticket.Parse("RS3-test")==null&&Ticket.Parse(new string('x',20000))==null,"invalid tickets");
  var restored=Ticket.Parse("  "+prior.Code+"\r\n");
  Check(restored.Open&&restored.Owner==a.Id&&restored.Team==full.Team&&restored.Remaining<=600,"ticket round trip");
  Check(restored.Compare(b.Id)==prior.Compare(b.Id)&&restored.Compare(b.Id)!=prior.Compare(c.Id),"confirmation");
  var gate=new Admission(new object(),a,"owner",prior,true,(x0,msg)=>{},(x0,acl)=>false);
  int claims=0,approved=0;
  Parallel.For(0,64,i=>{if(gate.Claim(i%2==0?b.Id:c.Id,"Same Name"))Interlocked.Increment(ref claims);});
  Check(claims==1&&gate.Pending&&gate.Code=="","one claim across 64 calls");
  Parallel.For(0,64,i=>{try{gate.Decide(full,()=>Interlocked.Increment(ref approved));}catch(InvalidOperationException){}});
  Check(approved==1&&gate.Spent&&!gate.Pending&&gate.Remaining==0&&gate.Code=="","atomic consumption");
  Check(!gate.Claim(c.Id,"late"),"no later claim");gate.Stop();
  var fail=new Admission(new object(),a,"owner",other,true,(x0,msg)=>{},(x0,acl)=>false);
  Check(fail.Claim(b.Id,"B"),"new claim");
  Deny(()=>fail.Decide(full,()=>{throw new IOException();}),"persistence error");
  Check(fail.Spent&&!fail.Claim(c.Id,"C"),"save failure consumes admission");
  fail.Stop();
  Console.WriteLine("PASS device identity, signed roster, caps, rollback, tampering, claim and approval races");
 }
 static void Store(){
  var p=Profile.Load();string id=p.Me.Id;
  var token=Ticket.Make(p.Current);
  var group=p.Current;
  p.Change(group,null,"LocalCanaryName",true,token);p.Me.Dispose();
  string path=Profile.FileName;
  var bytes=File.ReadAllBytes(path);
  string text=Encoding.ASCII.GetString(bytes);
  foreach(string privateText in new[]{id,group.Secret,group.Grant,token.Code,"LocalCanaryName",token.Seed})
   Check(!text.Contains(privateText),"plain at rest");
  byte[] decoded=ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser);
  Check(!Encoding.ASCII.GetString(decoded).Contains(token.Code),"no stored invitation");
  Array.Clear(decoded,0,decoded.Length);
  var q=Profile.Load();
  Check(q.Me.Id==id&&q.Used(token)&&q.Name=="LocalCanaryName","profile reload");
  q.Me.Dispose();
  bytes[bytes.Length/2]^=1;File.WriteAllBytes(path,bytes);
  Deny(()=>Profile.Load(),"damaged DPAPI file");
  Check(File.ReadAllBytes(path).SequenceEqual(bytes),"do not overwrite corrupt profile");
  Console.WriteLine("PASS local encrypted profile, ticket receipts, no raw code, corrupt file kept");
 }
 static void Protocol(Device a,Device b,Device c){
  string lobby=Wire.Status("nick",new WorldInfo{Id=Guid.NewGuid().ToString("N"),Title="PRIVATE-CANARY",Players=1,Max=3,Version="Java"});
  string name;
  Check(!lobby.Contains("PRIVATE-CANARY")&&Wire.Decode(lobby,out name).Players==1&&name=="nick","no save title");
  Deny(()=>Wire.Decode("R4\tx\tinvalid\tX\tv\t0\t0",out name),"corrupt world");
  Deny(()=>Wire.Read(new MemoryStream(new byte[]{255,255})).GetAwaiter().GetResult(),"frame cap");
  Deny(()=>Wire.Read(new MemoryStream(new byte[]{0,1,255})).GetAwaiter().GetResult(),"bad utf-8");
  Deny(()=>Wire.Write(new MemoryStream(),new string('x',12289)),"outgoing frame cap");
  var clip=Desk.PrivateInvite("LAB");
  foreach(string flag in new[]{"CanIncludeInClipboardHistory","CanUploadToCloudClipboard","ExcludeClipboardContentFromMonitorProcessing"}){
   var data=clip.GetData(flag,false) as MemoryStream;Check(data!=null&&data.ToArray().SequenceEqual(new byte[4]),"clipboard exclusion");
  }
  for(int pass=0;pass<3;pass++){
   int mode=pass;
   var listener=Wire.Listen();
   try{
    var result=Task.Run(async delegate{
     try{
      using(var s=await listener.AcceptTcpClientAsync())
      using(var ssl=await a.Secure(s,true,id=>id==b.Id)){
       await Wire.Write(ssl,"hello");return await Wire.Read(ssl)=="ack";
      }
     }catch{return false;}
    });
    bool good=false;
    try{
     using(var line=new TcpClient("127.0.0.1",Wire.Port(listener)))
     using(var ssl=(mode==1?c:b).Secure(line,false,id=>id==(mode==2?c.Id:a.Id)).GetAwaiter().GetResult()){
      good=Wire.Read(ssl).GetAwaiter().GetResult()=="hello";Wire.Write(ssl,"ack").Wait();
     }
    }catch{}
    Check(result.Wait(10000)&&good==(mode==0)&&result.Result==(mode==0),"mutual TLS pinning");
   }finally{listener.Stop();}
  }
  Console.WriteLine("PASS metadata, frame bounds, clipboard policy and both TLS identity checks");
 }
 [STAThread] static int Main(){
  try{
   LabMode.Dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"checks-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(LabMode.Dir);
   using(var a=Device.Create())using(var b=Device.Create())using(var c=Device.Create()){
    Identities(a,b,c);Protocol(a,b,c);
   }
   Store();
   Console.WriteLine("PASS "+count+" checks");return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex.GetType().Name+" "+ex.Message+" "+ex.StackTrace);return 1;}
 }
}
}
