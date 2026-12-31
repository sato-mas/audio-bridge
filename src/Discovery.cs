using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;

// One authenticated request per interface. All receiver slots share the replay window.
// Discovery never enters the AB2 handshake or changes the active audio peer.
sealed class Discovery {
 const int RequestSize=64, Payload=6, ReplySize=12+Payload+16;
 const long Window=120*TimeSpan.TicksPerSecond;
 readonly byte[] secret;
 readonly int[] ports;
 public Discovery(byte[] key,Config config) {
    secret=key;
    ports=new[]{config.Port,config.Port2,config.Port3};
 }
 static byte[] Hash(byte[] key,byte[] request,byte purpose) {
    byte[] context=new byte[32];
    Buffer.BlockCopy(request,0,context,0,32);
    context[3]=purpose;
    using(var mac=new HMACSHA256(key)) return mac.ComputeHash(context);
 }
 internal static byte[] Request(byte[] key,IPAddress local,long utc) {
    byte[] q=new byte[RequestSize];
    q[0]=65; q[1]=66; q[2]=68; q[3]=1; // ABD1
    Buffer.BlockCopy(local.GetAddressBytes(),0,q,4,4);
    Buffer.BlockCopy(BitConverter.GetBytes(utc),0,q,8,8);
    Buffer.BlockCopy(BridgeKey.RandomBytes(16),0,q,16,16);
    Buffer.BlockCopy(Hash(key,q,1),0,q,32,32);
    return q;
 }
 static readonly Dictionary<string,long> seen=new Dictionary<string,long>();
 // Suppress only our own in-flight broadcasts, including on multihomed PCs.
 // Another receiver process on the same IP has its own set.
 static readonly HashSet<string> localRequests=new HashSet<string>();
 internal static void TrackLocal(byte[] request,bool pending) {
    string id=Convert.ToBase64String(request,16,16);
    lock(seen) {
       if(pending) localRequests.Add(id);
       else localRequests.Remove(id);
    }
 }
 static readonly Dictionary<IPAddress,long> nextReply=new Dictionary<IPAddress,long>();
 static bool Accept(byte[] q,long now,IPAddress sender) {
    string id=Convert.ToBase64String(q,16,16);
    lock(seen) {
       if(localRequests.Contains(id)) return false;
       long next,tick=Stopwatch.GetTimestamp();
       if(nextReply.TryGetValue(sender,out next) && tick<next) return false;
       foreach(var ip in new List<IPAddress>(nextReply.Keys)) if(nextReply[ip]<=tick) nextReply.Remove(ip);
       foreach(string old in new List<string>(seen.Keys)) if(seen[old]<now) seen.Remove(old);
       if(seen.Count>=1024 || seen.ContainsKey(id)) return false;
       seen.Add(id,BitConverter.ToInt64(q,8)+Window);
       nextReply[sender]=tick+Stopwatch.Frequency/4;
       return true;
    }
 }
 static bool Crypt(byte[] key,byte[] q,bool encrypt,byte[] plain,byte[] wire) {
    byte[] derived=Hash(key,q,2);
    try {
       using(var gcm=new PacketGcm(derived)) return gcm.Transform(encrypt,plain,wire,Payload);
    } finally { Array.Clear(derived,0,derived.Length); }
 }
 public bool Handle(UdpClient socket,byte[] q,IPEndPoint from) {
    if(q.Length!=RequestSize || q[0]!=65 || q[1]!=66 || q[2]!=68 || q[3]!=1) return false;
    long now=DateTime.UtcNow.Ticks,stamp=BitConverter.ToInt64(q,8);
    if(stamp<now-Window || stamp>now+Window || from.Port==0) return true;
    byte[] ip=from.Address.GetAddressBytes();
    for(int i=0;i<4;i++) if(ip[i]!=q[4+i]) return true;
    try {
       byte[] mac=Hash(secret,q,1);
       int diff=0;
       for(int i=0;i<32;i++) diff|=mac[i]^q[32+i];
       if(diff!=0 || !Accept(q,now,from.Address)) return true;
       byte[] plain=new byte[12+Payload],wire=new byte[ReplySize];
       Buffer.BlockCopy(BridgeKey.RandomBytes(12),0,plain,0,12);
       for(int i=0;i<3;i++) {
          plain[12+i*2]=(byte)(ports[i]>>8);
          plain[13+i*2]=(byte)ports[i];
       }
       Crypt(secret,q,true,plain,wire);
       socket.Send(wire,wire.Length,from);
    } catch(SocketException) { /* A failed discovery reply must not restart playback. */ }
      catch(CryptographicException) {}
    return true;
 }
 internal static int[] Decode(byte[] key,byte[] q,byte[] wire,int sourcePort) {
    if(wire.Length!=ReplySize) return null;
    byte[] plain=new byte[12+Payload];
    Buffer.BlockCopy(wire,0,plain,0,12);
    if(!Crypt(key,q,false,plain,wire)) return null;
    var result=new List<int>();
    for(int i=12;i<plain.Length;i+=2) {
       int port=plain[i]*256+plain[i+1];
       if(port!=0 && !result.Contains(port)) result.Add(port);
    }
    return result.Contains(sourcePort)?result.ToArray():null;
 }
 internal static Dictionary<string,List<int>> Search(byte[] key,int port) {
    var results=new Dictionary<string,List<int>>();
    var pending=new Dictionary<UdpClient,byte[]>();
    var targets=new HashSet<int>{5000,5001,5002,port};
    try {
       foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
          if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
          try { if(NetworkDiagnostics.Profile(new Guid(nic.Id))!="Private") continue; }
          catch(Exception) { continue; }
          foreach(var addr in nic.GetIPProperties().UnicastAddresses) {
             if(addr.Address.AddressFamily!=AddressFamily.InterNetwork || addr.PrefixLength<1 || addr.PrefixLength>30) continue;
             byte[] b=addr.Address.GetAddressBytes(),mask=addr.IPv4Mask.GetAddressBytes();
             for(int i=0;i<4;i++) b[i]=(byte)(b[i]|~mask[i]);
             try {
                byte[] q=Request(key,addr.Address,DateTime.UtcNow.Ticks);
                var udp=new UdpClient(new IPEndPoint(addr.Address,0));
                pending.Add(udp,q);
                TrackLocal(q,true);
                udp.EnableBroadcast=true;
                foreach(int p in targets) udp.Send(q,q.Length,new IPEndPoint(new IPAddress(b),p));
             } catch(SocketException) { continue; }
          }
       }
       var timer=Stopwatch.StartNew();
       while(pending.Count!=0 && timer.ElapsedMilliseconds<1200) {
          foreach(var item in pending) {
             try {
                if(item.Key.Available==0) continue;
                IPEndPoint peer=null;
                byte[] wire=item.Key.Receive(ref peer);
                if(!targets.Contains(peer.Port)) continue;
                int[] found=Decode(key,item.Value,wire,peer.Port);
                if(found==null) continue;
                string host=peer.Address.ToString();
                List<int> list;
                if(!results.TryGetValue(host,out list)) results.Add(host,list=new List<int>());
                foreach(int p in found) if(!list.Contains(p)) list.Add(p);
             } catch(SocketException) { continue; }
          }
          System.Threading.Thread.Sleep(10);
       }
       return results;
    } finally {
       foreach(var item in pending) {
          TrackLocal(item.Value,false);
          item.Key.Close();
       }
    }
 }
}
