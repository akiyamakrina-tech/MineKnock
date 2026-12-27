// All sockets here belong to this test. Probe only the assigned synthetic
// endpoints. No real games, bootstrap services or unrelated listeners.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Sockets;
namespace Redstone {
internal static class Boundaries {
 static void Need(bool ok){if(!ok)throw new InvalidDataException("isolation check");}
 static int Main(string[] args){
  LabMode.Engine=Path.GetFullPath(args[0]);
  var allowed=Wire.Listen();var privateService=Wire.Listen();var other=Wire.Listen();
  try{
   using(var main=new Mesh())using(var friend=new Mesh())using(var outsider=new Mesh()){
    string secret=Ids.New();string owner=Ids.New();
    int seed=Mesh.Free();
    LabMode.MainPort=seed;LabMode.Seeds="";
    main.Start(secret,Wire.Port(allowed),owner,1);
    LabMode.Seeds=seed.ToString();LabMode.MainPort=Mesh.Free();
    friend.Start(secret,Wire.Port(other),Ids.New(),2);
    LabMode.MainPort=Mesh.Free();
    outsider.Start(Ids.New(),Wire.Port(other),Ids.New(),3);
    Endpoint peer=null;
    for(int i=0;i<70&&peer==null;i++){
     Thread.Sleep(240);
     try{peer=Endpoint.List(friend.Rows(),false).FirstOrDefault(x=>x.Tag==Ids.Tag(secret,owner));}
     catch(IOException){}
    }
    Need(peer!=null&&peer.Gate==Wire.Port(allowed));
    var reception=Task.Run(delegate{
     using(var c=allowed.AcceptTcpClient()){c.ReceiveTimeout=4200;return c.GetStream().ReadByte();}
    });
    using(var c=new TcpClient(AddressFamily.InterNetwork))
    using(var timer=new Timer(delegate{Wire.Close(c);},null,5000,Timeout.Infinite)){
     Wire.Tunnel(c,friend.Socks,peer.IP,peer.Gate).GetAwaiter().GetResult();
     c.GetStream().WriteByte(31);
     Need(reception.Wait(5000)&&reception.Result==31);
    }
    Console.WriteLine("PASS local test gate reachable across a real isolated EasyTier overlay");
    using(var c=new TcpClient(AddressFamily.InterNetwork))
    using(var timer=new Timer(delegate{Wire.Close(c);},null,4200,Timeout.Infinite)){
     try{
      Wire.Tunnel(c,friend.Socks,peer.IP,Wire.Port(privateService)).GetAwaiter().GetResult();
      c.GetStream().WriteByte(31);Thread.Sleep(500);
     }catch(IOException){}catch(SocketException){}catch(ObjectDisposedException){}
    }
    Thread.Sleep(900);
    Need(!privateService.Pending());
    Need(!Endpoint.List(outsider.Rows(),false).Any());
    Console.WriteLine("PASS private loopback canary not reached, unrelated temporary group isolated");
    return 0;
   }
  }catch(Exception e){Console.Error.WriteLine(e.GetType().Name+" "+e.StackTrace);return 1;}
  finally{allowed.Stop();privateService.Stop();other.Stop();}
 }
}
}
