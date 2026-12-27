using System;
using System.IO;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Redstone {
internal static class Ids {
 public static readonly UTF8Encoding Utf=new UTF8Encoding(false,true);
 public static byte[] Random(int size) {
  var bytes=new byte[size];
  using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
  return bytes;
 }
 public static string Hex(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","");}
 public static string New(){return Hex(Random(32));}
 public static bool Valid(string id){return id!=null&&id.Length==64&&Regex.IsMatch(id,@"\A[0-9A-F]+\z");}
 public static string Check(string id){if(!Valid(id))throw new InvalidDataException();return id;}
 public static string Hash(byte[] data){using(var h=SHA256.Create())return Hex(h.ComputeHash(data));}
 public static string Hash(string data){return Hash(Utf.GetBytes(data));}
 public static string Finger(X509Certificate c){return Hash(c.GetRawCertData());}
 public static string Short(string id){return Check(id).Substring(0,4)+" "+id.Substring(4,4)+" "+id.Substring(8,4);}
 public static string Tag(string secret,string id){return Hash("RS4 node "+secret+" "+id).Substring(0,20);}
 public static string Text(string s){return Convert.ToBase64String(Utf.GetBytes(s));}
 public static string Plain(string value){return Utf.GetString(Convert.FromBase64String(value));}
 public static string Name(string s){
  if(s==null||s.Length==0||s!=SafeText.Clean(s,16))throw new InvalidDataException();
  return s;
 }
}

// An installation has a random key. No MAC, hostname, OS user name or hardware serial.
internal sealed class Device:IDisposable {
 readonly X509Certificate2 cert;
 readonly byte[] storage;
 public readonly string Id;
 public string Certificate {get{return Convert.ToBase64String(cert.RawData);}}
 public void Write(BinaryWriter w){w.Write(storage.Length);w.Write(storage);}
 public static Device Create(){
  using(var key=new RSACng(2048)){
   var req=new CertificateRequest("CN=RedstoneLink",key,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
   req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
   req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false,false,0,true));
   using(var c=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2),DateTimeOffset.UtcNow.AddYears(10))){
    return new Device(c.Export(X509ContentType.Pfx));
   }
  }
 }
 public Device(byte[] pfx){
  if(pfx.Length<256||pfx.Length>8192)throw new InvalidDataException();
  storage=pfx;
  // UserKeySet, without PersistKeySet. Windows Schannel needs a key handle.
  cert=new X509Certificate2(pfx,(string)null,X509KeyStorageFlags.UserKeySet);
  if(!cert.HasPrivateKey)throw new InvalidDataException();
  Id=Ids.Finger(cert);
 }
 public string Sign(byte[] body){
  using(var rsa=cert.GetRSAPrivateKey())return Convert.ToBase64String(rsa.SignData(body,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
 }
 public static void Verify(string issuer,string encoded,byte[] body,string signature){
  byte[] der=Convert.FromBase64String(encoded);
  if(der.Length>2048||Ids.Hash(der)!=Ids.Check(issuer))throw new InvalidDataException();
  using(var x=new X509Certificate2(der))
  using(var rsa=x.GetRSAPublicKey()){
   if(rsa==null||rsa.KeySize!=2048||Ids.Finger(x)!=issuer||
      !rsa.VerifyData(body,Convert.FromBase64String(signature),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1))
    throw new InvalidDataException();
  }
 }
 // A private PKI with explicit DER pins. The invitation gateway accepts a new
 // client cert only for an approval request. No global TLS policy is changed.
 static bool Allowed(X509Certificate x,Func<string,bool> member){
  if(x==null)return false;
  using(var c=new X509Certificate2(x)){
   var now=DateTime.UtcNow;
   return now>=c.NotBefore.ToUniversalTime()&&now<=c.NotAfter.ToUniversalTime()&&member(Ids.Finger(c));
  }
 }
 static void Confirm(SslStream stream,Func<string,bool> check){
  if(!stream.IsEncrypted||!stream.IsMutuallyAuthenticated||stream.CipherStrength<128||
     !Allowed(stream.RemoteCertificate,check))throw new AuthenticationException();
 }
 public async Task<SslStream> Secure(TcpClient client,bool server,Func<string,bool> check){
  var ssl=new SslStream(client.GetStream(),false,(s,c,g,e)=>Allowed(c,check),
     server?null:(LocalCertificateSelectionCallback)((s,t,cs,p,isr)=>cert));
  try{
   if(server)await ssl.AuthenticateAsServerAsync(cert,true,SslProtocols.Tls12,false).ConfigureAwait(false);
   else await ssl.AuthenticateAsClientAsync("rslink.invalid",new X509CertificateCollection(new X509Certificate[]{cert}),SslProtocols.Tls12,false).ConfigureAwait(false);
   Confirm(ssl,check);
   return ssl;
  }catch{ssl.Dispose();throw;}
 }
 public void Dispose(){cert.Dispose();Array.Clear(storage,0,storage.Length);}
}
}
