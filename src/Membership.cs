using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Diagnostics;

namespace Redstone {
internal sealed class Member {
 public readonly string Id,Name;
 internal Member(string id,string name){Id=Ids.Check(id);Name=Ids.Name(name);}
}

// Authoritative membership is signed by the creator. The first grant pins the
// creator via the out-of-band invitation. Every subsequent update must have
// the same owner and group, contain the receiver and strictly advance revision.
internal sealed class Roster {
 internal const int Limit=12;
 internal readonly string Team,Owner,Secret,Grant;
 internal readonly long Revision;
 internal readonly ReadOnlyCollection<Member> People;
 internal string Label{get{return Team.Substring(0,6);}}
 internal int Address(string id){return People.ToList().FindIndex(x=>x.Id==id)+1;}
 internal bool Contains(string id){return People.Any(m=>m.Id==id);}
 internal string ForTag(string tag){
  Member m=People.FirstOrDefault(x=>Ids.Tag(Secret,x.Id)==tag);
  return m==null?null:m.Id;
 }
 Roster(string team,string owner,long rev,string secret,List<Member> list,string grant){
  Team=Ids.Check(team);Owner=Ids.Check(owner);Secret=Ids.Check(secret);
  if(list.Count<1||list.Count>Limit||list[0].Id!=owner||list.Select(p=>p.Id).Distinct().Count()!=list.Count||
      rev<1||rev>Int64.MaxValue-2)throw new InvalidDataException();
  People=list.AsReadOnly();Revision=rev;Grant=grant;
 }
 static Roster Issue(Device device,string team,long revision,string secret,List<Member> members){
  string body="RS4/roster\n"+device.Certificate+"\n"+team+"\n"+revision.ToString(CultureInfo.InvariantCulture)+"\n"+secret;
  foreach(Member m in members)body+="\n"+m.Id+" "+Ids.Text(m.Name);
  string grant=body+"\n"+device.Sign(Ids.Utf.GetBytes(body));
  return new Roster(team,device.Id,revision,secret,members,grant);
 }
 internal static Roster Create(Device device,string name){
  return Issue(device,Ids.New(),1,Ids.New(),new List<Member>{new Member(device.Id,name)});
 }
 internal Roster Add(Device leader,string id,string label){
  if(leader.Id!=Owner||id==Owner)throw new InvalidOperationException();
  // Re-enrolling the same physical device after a missed key change is allowed.
  var list=People.ToList();int slot=list.FindIndex(p=>p.Id==id);
  if(slot<0)list.Add(new Member(id,label));else list[slot]=new Member(id,label);
  return Issue(leader,Team,checked(Revision+1),Secret,list);
 }
 internal Roster Without(Device leader,string id){
  if(leader.Id!=Owner||id==Owner||!Contains(id))throw new InvalidOperationException();
  return Issue(leader,Team,checked(Revision+1),Ids.New(),People.Where(p=>p.Id!=id).ToList());
 }
 internal static Roster Read(string grant,string owner,string team,string receiver,long after){
  if(grant==null||grant.Length>10240)throw new InvalidDataException();
  var a=grant.Split('\n');long rev;
  if(a.Length<7||a.Length>Limit+6||a[0]!="RS4/roster"||a[2]!=team||
    !long.TryParse(a[3],NumberStyles.None,CultureInfo.InvariantCulture,out rev)||rev<=after)throw new InvalidDataException();
  string body=grant.Substring(0,grant.LastIndexOf('\n'));
  Device.Verify(owner,a[1],Ids.Utf.GetBytes(body),a.Last());
  var members=new List<Member>();
  for(int i=5;i<a.Length-1;i++){
   var p=a[i].Split(' ');if(p.Length!=2)throw new InvalidDataException();
   members.Add(new Member(p[0],Ids.Plain(p[1])));
  }
  var roster=new Roster(team,owner,rev,a[4],members,grant);
  if(!roster.Contains(receiver))throw new InvalidDataException();
  return roster;
 }
}

internal sealed class Ticket {
 internal const int Lifetime=600;
 internal readonly string Owner,Team,Seed,Code;
 internal readonly long Until;
 readonly int original;
 readonly Stopwatch watch=Stopwatch.StartNew();
 internal static long Now {get{return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}}
 internal int Remaining{get{return (int)Math.Max(0,Math.Min(Until-Now,original-watch.ElapsedMilliseconds/1000));}}
 internal bool Open{get{return Remaining>0;}}
 Ticket(string owner,string team,long until,string code){
  Owner=Ids.Check(owner);Team=Ids.Check(team);Until=until;Code=code;
  original=(int)Math.Min(Lifetime,Math.Max(0,Until-Now));
  // All invitation fields, including expiry and randomness, select the temporary mesh.
  Seed=Ids.Hash("RS4 invitation "+code);
 }
 internal static Ticket Make(Roster r){
  long until=Now+Lifetime;
  var data=new byte[104];Buffer.BlockCopy(Ids.Random(32),0,data,64,32);
  for(int i=0;i<32;i++){
   data[i]=Convert.ToByte(r.Owner.Substring(2*i,2),16);
   data[32+i]=Convert.ToByte(r.Team.Substring(2*i,2),16);
  }
  for(int i=0;i<8;i++)data[96+i]=(byte)(until>>(8*i));
  return new Ticket(r.Owner,r.Team,until,Encode(data));
 }
 static string Encode(byte[] data){
  string text=Convert.ToBase64String(data).TrimEnd('=').Replace('/','_').Replace('+','-');
  return "RS4-"+text+Ids.Hash(data).Substring(0,8);
 }
 internal static Ticket Parse(string s){
  if(s==null||s.Length>200)return null;s=s.Trim();
  if(s.Length!=151||!s.StartsWith("RS4-",StringComparison.Ordinal))return null;
  try{
   var data=Convert.FromBase64String(s.Substring(4,139).Replace('-','+').Replace('_','/')+"=");
   if(data.Length!=104||Encode(data)!=s)return null;
   long until=0;
   for(int i=0;i<8;i++)until|=((long)data[96+i])<<(8*i);
   if(until<=Now||until>Now+Lifetime+60)return null;
   string raw=Ids.Hex(data);
   return new Ticket(raw.Substring(0,64),raw.Substring(64,64),until,s);
  }catch(FormatException){return null;}
 }
 internal string Compare(string device){
  return Ids.Short(Ids.Hash("RS4 confirm "+Seed+" "+Ids.Check(device)));
 }
}
}
