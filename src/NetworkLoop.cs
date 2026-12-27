using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace Redstone {
internal sealed partial class Hub {
 void Detect(int generation,Gateway publisher){
  int lost=0;
  while(!disposed&&epoch==generation){
   Source chosen=null;string info="";string pinned;int session;bool endedWorld=false;
   lock(sync){pinned=shareTarget;session=shareSession;}
   try{
    if(sharing){
     var candidates=TcpOwners.Candidates();
     Source before=publisher.Current;
     if(pinned!=null)candidates=candidates.Where(r=>r.Key==pinned).ToList();
     if(pinned!=null&&candidates.Count==0)endedWorld=true;
     foreach(var t in candidates){
      if(disposed||epoch!=generation)return;if(!sharing)break;
      var ping=Minecraft.Ping(t.Port,2000);
      if(ping==null||!t.Alive())continue;
      if(chosen!=null){info="检测到多个世界，请只保留需要分享的开房。";chosen=null;break;}
      ping.Id=before!=null&&before.Key==t.Key?before.Room.Id:Guid.NewGuid().ToString("N");
      t.Room=ping;chosen=t;
     }
     if(chosen==null&&before!=null&&!endedWorld&&++lost<3)chosen=before;
     else lost=0;
     if(info==""&&chosen==null&&candidates.Count>0)info="正在等待本机游戏响应";
    }
   }catch{info="暂时读不到本机开房状态";chosen=null;}
   lock(sync){
    if(disposed||epoch!=generation)return;
    if(shareSession!=session)continue;
    if(endedWorld){DisableShare();Note("原世界已关闭。进入其他存档时，请重新开启分享。");}
    if(sharing&&chosen!=null)shareTarget=chosen.Key;
    publisher.Set(sharing?chosen:null);notice=info;
   }
   localWake.WaitOne(chosen==null?1700:2900);
  }
 }
 void Update(int gen,Mesh path,List<Dictionary<string,string>> rows){
  var me=rows.First(d=>Mesh.Field(d,"cost")=="Local");
  string self=Mesh.Field(me,"ipv4");
  int publicNodes=rows.Count(r=>r!=me&&Mesh.Field(r,"ipv4")=="");
  var found=Endpoint.List(rows,false).Take(48).ToArray();
  lock(sync){
   if(epoch!=gen||disposed||rotating)return;
   failed=refresh=false;nodes=publicNodes;active=self!=""&&(nodes>0||found.Length>0);
   status=active?"好友网络已就绪":publicNodes==0?"正在连接发现节点":"正在分配联机地址";
   message=active?"等待好友上线":"网络较慢时可能需要十几秒";
   var acl=profile.Current;
   foreach(var r in friends.Values)r.Skips++;
   foreach(var p in found){
    string id=acl.ForTag(p.Tag);if(id==null||id==profile.Me.Id)continue;
    Remote conn;
    if(!friends.TryGetValue(p.Key,out conn)){
     if(friends.Count>=Roster.Limit||friends.Values.Any(x=>x.Id==id))continue;
     conn=new Remote(path,p,id,profile.Me,acl.Secret,grant=>Learn(gen,grant));
     friends[p.Key]=conn;conn.Start();
    }
    conn.Stats(p);
   }
   foreach(var k in friends.Where(z=>z.Value.Skips>=3).Select(z=>z.Key).ToArray()){
    friends[k].Dispose();friends.Remove(k);
   }
  }
 }
 void Loop(){
  try{
   while(!disposed){
    int gen;Roster team;bool idle;
    lock(sync){
     gen=epoch;team=profile.Current;
     idle=!profile.Network||quarantined||team.People.Count<2;
    }
    if(idle){wake.WaitOne(1200);continue;}
    Transport batch=null;
    try{
     batch=new Transport(()=>nickname,profile.Me,team,budget);
     var path=batch.Path;var publisher=batch.Publisher;
     {
      lock(sync){
       if(gen!=epoch||team!=profile.Current||disposed)continue;
       live=batch;
      }
      path.Start(team.Secret,publisher.Port,profile.Me.Id,team.Address(profile.Me.Id));
      Task.Run(delegate{Detect(gen,publisher);});
      int errors=0,waiting=0;
      while(!disposed&&epoch==gen){
       path.EnsureAlive();
       try{
        Update(gen,path,path.Rows());errors=0;
        if(!active&&++waiting>=25){
         lock(sync){if(epoch==gen){status="暂未连上发现节点";message="正在自动重试，请检查两边的网络。";}}
        }else if(active)waiting=0;
       }catch(LinkError){throw;}
        catch{if(++errors>14)throw new LinkError("无法读取联机核心，请检查端口占用或安全软件。");}
       wake.WaitOne(errors>0?650:active?1700:980);
      }
     }
    }catch(Exception ex){
     lock(sync){
      if(epoch==gen&&!disposed){
       DisableShare();failed=true;active=false;refresh=false;status="联机未启动";
       message=ex is LinkError?ex.Message:"请检查用户目录权限和安全软件记录，再点「刷新」重试。";
      }
     }
    }finally{
     lock(sync){
      if(batch!=null&&!batch.Retained)batch.Dispose();
      if(epoch==gen){
       foreach(var f in friends.Values)f.Dispose();friends.Clear();
       if(live==batch)live=null;
      }
     }
    }
    if(!disposed&&epoch==gen&&failed)while(!disposed&&epoch==gen)wake.WaitOne(1500);
   }
  }finally{ended.Set();}
 }
}
}
