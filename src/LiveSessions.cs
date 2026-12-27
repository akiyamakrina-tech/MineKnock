using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
namespace Redstone {
// All transport generations on this desktop share one incoming game budget.
internal sealed class SessionBudget {
 const int PerDevice=3,Total=16;
 readonly object guard=new object();
 readonly Dictionary<string,Queue<DateTime>> starts=new Dictionary<string,Queue<DateTime>>();
 readonly Dictionary<string,int> sessions=new Dictionary<string,int>();
 int count;
 public int Count{get{lock(guard)return count;}}
 public bool Reserve(string id){
  lock(guard){
   int uses;sessions.TryGetValue(id,out uses);
   if(count>=Total||uses>=PerDevice)return false;
   Queue<DateTime> rate;DateTime now=DateTime.UtcNow;
   foreach(string k in starts.Keys.ToArray()){
    rate=starts[k];
    while(rate.Count!=0&&(now-rate.Peek()).TotalSeconds>=10)rate.Dequeue();
    if(rate.Count==0)starts.Remove(k);
   }
   if(!starts.TryGetValue(id,out rate))starts[id]=rate=new Queue<DateTime>();
   if(rate.Count>=16)return false;
   rate.Enqueue(now);sessions[id]=uses+1;count++;return true;
  }
 }
 public void Release(string id){
  lock(guard){if(--sessions[id]==0)sessions.Remove(id);count--;}
 }
}

// Minecraft connections are not resumable after TCP teardown. At a key change
// retire the previous listeners, not the remaining players' live TLS streams.
// The old overlay accepts no new game or status sessions. Hold its bound gate
// until the underlying core exits so that no other process can reuse that port.
internal sealed class Transport:IDisposable {
 public readonly Mesh Path=new Mesh();
 public readonly Gateway Publisher;
 readonly List<Remote> outgoing=new List<Remote>();
 public bool Retained{get;private set;}
 public bool InUse{get{return Publisher.Streams>0||outgoing.Any(r=>r.InUse);}}
 bool closed;
 internal Transport(Func<string> nickname,Device local,Roster team,SessionBudget budget){
  Publisher=new Gateway(nickname,local,team,budget);
 }
 public bool Retire(IEnumerable<Remote> friends){
  Publisher.Seal();
  foreach(var f in friends){
   if(f.Seal())outgoing.Add(f);else f.Dispose();
  }
  Retained=InUse;return Retained;
 }
 public void Apply(Roster next){
  Publisher.Apply(next);
  foreach(var peer in outgoing.Where(p=>!next.Contains(p.Id)).ToArray()){
   peer.Dispose();outgoing.Remove(peer);
  }
 }
 public void Dispose(){
  if(closed)return;closed=true;
  Publisher.Seal();
  foreach(var f in outgoing)f.Dispose();
  Path.Dispose();Publisher.Dispose();
 }
}

internal sealed partial class Hub {
 readonly SessionBudget budget=new SessionBudget();
 readonly List<Transport> drain=new List<Transport>();
 Transport live;
 Gateway gate{get{return live==null?null:live.Publisher;}}
 void ClearTransports(bool preserve){
  var old=live;live=null;
  if(!preserve){
   foreach(var t in drain)t.Dispose();
   drain.Clear();
  }
  if(old!=null&&preserve&&old.Retire(friends.Values)){
   // Cap transient old cores even if many removals occur in a row.
   if(drain.Count>=2){drain[0].Dispose();drain.RemoveAt(0);}
   drain.Add(old);Task.Run(()=>Reap(old));
  }else{
   foreach(var f in friends.Values)f.Dispose();
   if(old!=null)old.Dispose();
  }
  friends.Clear();
 }
 async Task Reap(Transport prior){
  while(true){
   await Task.Delay(550).ConfigureAwait(false);
   lock(sync){
    if(!drain.Contains(prior))return;
    if(!prior.InUse){drain.Remove(prior);prior.Dispose();return;}
   }
  }
 }
}
}
