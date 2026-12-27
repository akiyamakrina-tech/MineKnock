using System;
using System.Linq;
using System.IO;
using System.Net.Sockets;
namespace Redstone {
internal static class LabMode {
 internal static bool Enabled=true;
 internal static string Dir,Engine;
 internal static int SourcePort,GamePid;
 internal static bool ReceiveOnly;
 internal static int MainPort,InvitePort;
 internal static string Seeds,Hosts;
 internal static int[] Alternatives=new int[0];
 public static void Set(string[] args){
  if(args.Length!=7&&args.Length!=8)throw new ArgumentException("Expected isolated test parameters");
  Dir=Path.GetFullPath(args[0]);Engine=Path.GetFullPath(args[1]);
  if(!File.Exists(Path.Combine(Dir,"sandbox.flag")))throw new InvalidOperationException("Not a sandbox");
  var options=args[2].Split(',').Select(int.Parse).ToArray();
  MainPort=options[0];Alternatives=options.Skip(1).ToArray();Seeds=args[3];InvitePort=int.Parse(args[4]);Hosts=args[5];
  SourcePort=int.Parse(args[6]);ReceiveOnly=SourcePort<0;GamePid=args.Length==8?int.Parse(args[7]):0;
 }
 internal static string Route(bool invite){
  var list=(invite?Hosts:Seeds).Split(new char[]{','},StringSplitOptions.RemoveEmptyEntries);
  int listen=invite?InvitePort:MainPort;
  if(!invite&&Alternatives.Length>0){
   var bound=TcpOwners.Read();
   listen=new[]{MainPort}.Concat(Alternatives).First(port=>!bound.Any(s=>s.Port==port));
  }
  return " --disable-ipv6 --stun-servers --disable-udp-hole-punching --disable-tcp-hole-punching -l tcp://127.0.0.1:"+listen
    +(list.Length==0?"":" -p "+String.Join(" ",list.Select(x=>"tcp://127.0.0.1:"+int.Parse(x))));
 }
}
}
