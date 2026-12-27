using System;
using System.Collections.Generic;
namespace Redstone {
internal sealed class WorldInfo {
 public string Id,Title,Version;
 public int Players,Max;
 public string Pretty {
  get {return Max>0 ? Players+" / "+Max+" 人" : "人数未公开";}
 }
}
internal sealed class Friend {
 public string Id,Name,Route,Delay,Loss,Connect;
 public WorldInfo World;
 public bool Direct;
}
internal sealed class Lobby {
 public string Status,Message,Notice,Name,Group;
 public bool Previous,Network,Leader,Enrolling,Hosting,Rotating;
 public string Self,Owner,Check,Pending,ApplicantName,Request,Target;
 public int Seconds,Streams;
 public List<Member> Members=new List<Member>();
 public bool Active,Failed,Sharing,Refreshing;
 public int Nodes,Discovered;
 public WorldInfo Local;
 public List<Friend> Friends=new List<Friend>();
}
internal interface IService : IDisposable {
 Lobby Snapshot();
 void Run();
 void Share(bool state);
 void Retry();
 void Rename(string name);
 string Invite {get;}
 string InviteOne();
 string Consent(bool allow);
 string Vote(string applicant,bool approve);
 string Remove(string id);
 void CancelInvite();
 string PreviewCode(string code);
 string Change(string code,bool fresh,bool previous);
}
}
