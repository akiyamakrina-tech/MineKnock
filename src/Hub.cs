using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace Redstone {
internal sealed partial class Hub:IService {
 readonly object sync=new object();
 readonly Profile profile;
 volatile string nickname;
 volatile bool sharing;
 string shareTarget;
 int shareSession;
 void DisableShare(){
  sharing=false;shareSession++;shareTarget=null;
  if(gate!=null)gate.Set(null);
  foreach(var previous in drain)previous.Publisher.Set(null);
 }
 readonly Dictionary<string,Remote> friends=new Dictionary<string,Remote>();
 readonly AutoResetEvent wake=new AutoResetEvent(false);
 readonly AutoResetEvent localWake=new AutoResetEvent(false);
 readonly ManualResetEvent ended=new ManualResetEvent(false);
 volatile bool disposed;
 bool started,rotating;
 volatile int epoch;
 int nodes;
 volatile bool active,failed,refresh;
 Admission request;
 string status="正在连接",message="正在准备好友网络",notice="",result="";
 DateTime resultUntil;
 public Hub(){profile=Profile.Load();nickname=profile.Name;}
 bool Leader{get{return profile.Current.Owner==profile.Me.Id;}}
 public string Invite{get{lock(sync)return request==null?"":request.Code;}}
 public string PreviewCode(string code){
  var pass=Ticket.Parse(code);
  lock(sync)return pass==null||profile.Used(pass)?null:pass.Team.Substring(0,6);
 }
 void Note(string s){result=s;resultUntil=DateTime.UtcNow.AddSeconds(18);}
 const string SaveError="未能保存到本机，请检查用户目录权限。";
 const string Busy="请先结束当前邀请或等待网络切换完成。";
 public string Consent(bool allow){
  lock(sync){
   if(quarantined&&allow)return "本机资料未能保存，请检查权限并重启。";
   if(!allow){Cancel();DisableShare();quarantined=true;Reset();}
   try{profile.Change(profile.Current,profile.Previous,nickname,allow);}
   catch{return SaveError;}
   quarantined=false;Reset();return null;
  }
 }
 public string InviteOne(){
  lock(sync){
   if(!profile.Network||quarantined)return "请先确认连接隐私说明。";
   if(!Leader)return "请让队长为新设备发邀请。";
   if(request!=null||rotating)return Busy;
   try{
    request=new Admission(sync,profile.Me,nickname,Ticket.Make(profile.Current),true,Finish,Accept);
    request.Start();return null;
   }catch{Cancel();return "无法生成邀请，请重试。";}
  }
 }
 public string Change(string code,bool fresh,bool previous){
  lock(sync){
   if(request!=null||rotating)return Busy;
   if(!fresh&&!previous){
    if(!profile.Network||quarantined)return "请先确认连接隐私说明。";
    var pass=Ticket.Parse(code);
    if(pass!=null&&profile.Used(pass))return "这份邀请已经用过。";
    if(pass==null)return "邀请无效或已过期，请找队长获取新的 RS4 邀请。";
    if(pass.Owner==profile.Me.Id)return "这是你自己的邀请，请发给另一台设备。";
    DisableShare();
    request=new Admission(sync,profile.Me,nickname,pass,false,Finish,Accept);
    request.Start();return null;
   }
   var next=fresh?Roster.Create(profile.Me,nickname):profile.Previous;
   if(next==null)return "本机没有上一个小队。";
   try{profile.Change(next,fresh?null:profile.Current,nickname,profile.Network);}catch{return SaveError;}
   DisableShare();Reset();return null;
  }
 }
 void Finish(Admission origin,string note){
  lock(sync){
   if(request!=origin)return;
   request=null;origin.Stop();Note(note);
  }
 }
 bool Accept(Admission origin,Roster received){
  lock(sync){
   if(disposed||request!=origin||origin.Host||origin.Pass.Team!=received.Team||origin.Pass.Owner!=received.Owner)return false;
   var prior=profile.Current;
   foreach(var old in new[]{prior,profile.Previous})
    if(old!=null&&old.Team==received.Team&&(old.Owner!=received.Owner||old.Revision>=received.Revision))return false;
   try{profile.Change(received,received.Team==prior.Team?profile.Previous:prior,nickname,true,origin.Pass);}
   catch{return false;}
   DisableShare();Reset();return true;
  }
 }
 public void CancelInvite(){lock(sync){if(request!=null&&!request.Spent){Cancel();Note("本次邀请已结束。");}}}
 void Cancel(){if(request!=null){var temp=request;request=null;temp.Stop();}}
 public string Vote(string applicant,bool approve){
  lock(sync){
   if(!Leader||request==null||!request.Pending||applicant!=request.Applicant||request.Pass.Team!=profile.Current.Team)
    return "这条申请已经失效。";
   var before=profile.Current;
   if(approve&&before.People.Count>=Roster.Limit&&!before.Contains(applicant))return "小队已满，请先移除旧设备。";
   try{
    var next=approve?before.Add(profile.Me,applicant,request.ApplicantName):null;
    request.Decide(next,delegate{profile.Change(next,profile.Previous,nickname,true,request.Pass);});
    if(next!=null)Apply(next,before);
    return null;
   }catch(InvalidOperationException){Cancel();return "邀请已过期，请重新邀请。";}
    catch{Cancel();return SaveError;}
  }
 }
 public string Remove(string id){
  lock(sync){
   if(!Leader||id==profile.Me.Id||!profile.Current.Contains(id))return "只有队长可以移除其他设备。";
   if(rotating)return Busy;
   var before=profile.Current;
   try{
    var next=before.Without(profile.Me,id);
    profile.Change(next,profile.Previous,nickname,profile.Network);
    Cancel();if(next.People.Count<2)DisableShare();Apply(next,before);Note("已撤销设备权限。错过网络切换的队友可用新邀请重连。");
    return null;
   }catch{return SaveError;}
  }
 }
 void Learn(int generation,string grant){
  Roster before;
  lock(sync){
   before=profile.Current;
   if(epoch!=generation||disposed||Leader||grant==before.Grant)return;
  }
  var fields=grant.Split('\n');long rev;
  if(fields.Length<7||!long.TryParse(fields[3],out rev)||rev<=before.Revision)return;
  var next=Roster.Read(grant,before.Owner,before.Team,profile.Me.Id,before.Revision);
  lock(sync){
   if(disposed||generation!=epoch||profile.Current.Revision>=next.Revision)return;
   var prior=profile.Current;
   try{profile.Change(next,profile.Previous,nickname,profile.Network);}
   catch{
    // If a newer grant cannot be persisted, disconnect rather than keep
    // serving an obsolete list after a possible removal.
    DisableShare();Reset();quarantined=true;Note("无法保存成员更新，联机已暂停。请检查目录权限。");return;
   }
   Apply(next,prior);
  }
 }
 bool quarantined;
 void Apply(Roster next,Roster before){
  if(gate!=null)gate.Apply(next);
  foreach(var previous in drain)previous.Apply(next);
  foreach(string k in friends.Keys.Where(k=>!next.Contains(friends[k].Id)).ToArray()){
   friends[k].Dispose();friends.Remove(k);
  }
  if(next.Secret!=before.Secret){
   if(gate==null||next.People.Count<2){Reset();return;}
   // Existing authorised watchers have a short grace period to receive the
   // signed update over mTLS. There is no grace period for removed devices.
   int generation=epoch;rotating=true;
   Task.Run(async delegate{
    await Task.Delay(6500).ConfigureAwait(false);
    lock(sync)if(!disposed&&generation==epoch)Reset(true);
   });
  }
  wake.Set();localWake.Set();
 }
 void Reset(bool preserve=false){
  epoch++;rotating=failed=active=refresh=false;nodes=0;status="正在连接";message="正在准备好友网络";notice="";
  ClearTransports(preserve);
  wake.Set();localWake.Set();
 }
 public void Run(){
  lock(sync){
   if(started||disposed)return;
   started=true;Task.Run((Action)Loop);
  }
 }
 public void Share(bool value){
  lock(sync){
   if(value&&(!profile.Network||quarantined||(request!=null&&!request.Host)))throw new InvalidOperationException();
   if(!value)DisableShare();
   else if(!sharing){shareTarget=null;shareSession++;sharing=true;}
   localWake.Set();
  }
 }
 public void Rename(string name){
  lock(sync){
   var s=SafeText.Clean(name,16);
   if(s.Length==0)throw new ArgumentException();
   profile.Change(profile.Current,profile.Previous,s,profile.Network);nickname=s;
  }
 }
 public void Retry(){
  lock(sync){
   if(failed)Reset();
   else{refresh=profile.Network&&profile.Current.People.Count>1;wake.Set();localWake.Set();}
  }
 }
 public Lobby Snapshot(){
  lock(sync){
   var mine=gate==null?null:gate.Current;var team=profile.Current;
   bool net=profile.Network&&!quarantined,solo=team.People.Count==1;
   string info=rotating?"已撤销旧权限，正在切换小队网络…":DateTime.UtcNow<resultUntil?result:notice;
   return new Lobby{Name=nickname,Local=mine==null?null:mine.Room,Group=team.Label,Sharing=sharing,Previous=profile.Previous!=null,
    Nodes=nodes,Active=active,Failed=failed,Status=!net?"尚未联网":solo?"小队已创建":status,Message=message,Notice=info,Refreshing=refresh,
    Self=profile.Me.Id,Owner=team.Owner,Leader=Leader,Members=team.People.ToList(),Network=net,Rotating=rotating,
    Enrolling=request!=null,Hosting=request!=null&&request.Host,Pending=request==null?"":request.Applicant,
    ApplicantName=request==null?"":request.ApplicantName,Target=request==null?"":request.Pass.Team.Substring(0,6),
    Seconds=request==null?0:request.Remaining,Check=request==null?"":request.Check,Request=request==null?"":request.State,
    Streams=budget.Count,Discovered=friends.Count,
    Friends=friends.Values.Select(f=>f.View()).Where(f=>f!=null).OrderBy(x=>x.Name).ToList()};
  }
 }
 public void Dispose(){
  lock(sync){
   if(disposed)return;disposed=true;Cancel();Reset();
  }
  if(started)ended.WaitOne(1800);
  profile.Me.Dispose();
 }
}
}
