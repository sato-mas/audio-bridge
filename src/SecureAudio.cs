using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

sealed class PacketGcm:IDisposable {
 [StructLayout(LayoutKind.Sequential)]
 struct Info {public int size,version;public IntPtr nonce;public int n;public IntPtr aad;public int a;public IntPtr tag;public int t;public IntPtr mac;public int m,ad;public ulong bytes;public int flags;}
 const string Lib="bcrypt.dll";
 [DllImport(Lib,CharSet=CharSet.Unicode)]static extern int BCryptOpenAlgorithmProvider(out IntPtr p,string alg,string impl,int flags);
 [DllImport(Lib,CharSet=CharSet.Unicode)]static extern int BCryptSetProperty(IntPtr p,string name,byte[] val,int len,int flags);
 [DllImport(Lib)]static extern int BCryptGenerateSymmetricKey(IntPtr p,out IntPtr key,IntPtr obj,int len,byte[] secret,int size,int flags);
 [DllImport(Lib)]static extern int BCryptEncrypt(IntPtr k,byte[] src,int n,ref Info i,IntPtr iv,int v,[Out]byte[] dst,int cap,out int count,int flags);
 [DllImport(Lib)]static extern int BCryptDecrypt(IntPtr k,byte[] src,int n,ref Info i,IntPtr iv,int v,[Out]byte[] dst,int cap,out int count,int flags);
 [DllImport(Lib)]static extern int BCryptDestroyKey(IntPtr k);
 [DllImport(Lib)]static extern int BCryptCloseAlgorithmProvider(IntPtr p,int flags);
 IntPtr alg,key;
 byte[] meta=new byte[40],temp=new byte[Program.Packet];
 GCHandle pin;
 static void Check(int code){if(code!=0)throw new CryptographicException(code);}
 public PacketGcm(byte[] secret){
  if(secret.Length!=32) throw new CryptographicException();
  try{
   Check(BCryptOpenAlgorithmProvider(out alg,"AES",null,0));
   byte[] mode=System.Text.Encoding.Unicode.GetBytes("ChainingModeGCM\0");
   Check(BCryptSetProperty(alg,"ChainingMode",mode,mode.Length,0));
   Check(BCryptGenerateSymmetricKey(alg,out key,IntPtr.Zero,0,secret,secret.Length,0));
   pin=GCHandle.Alloc(meta,GCHandleType.Pinned);
  } catch{Dispose();throw;}
 }
 // AB2: 12 authenticated header bytes, 960 ciphertext bytes, 16 tag bytes.
 // Each direction has a distinct purpose. Only the Sender encrypts audio.
 public bool Transform(bool encrypt,byte[] pcm,byte[] wire,int P=Program.Packet){
    const int H=Program.Header;
    Buffer.BlockCopy(pcm,0,meta,0,H);
    Buffer.BlockCopy(pcm,0,meta,12,H);
    if(!encrypt) Buffer.BlockCopy(wire,H+P,meta,24,16);
    var ptr=pin.AddrOfPinnedObject();
    var info=new Info{size=Marshal.SizeOf(typeof(Info)),version=1,nonce=ptr,n=12,aad=ptr+12,a=12,tag=ptr+24,t=16};
    int count;
    byte[] source=encrypt?pcm:wire;
    Buffer.BlockCopy(source,H,temp,0,P);
    int status=encrypt?BCryptEncrypt(key,temp,P,ref info,IntPtr.Zero,0,body,P,out count,0)
                      :BCryptDecrypt(key,temp,P,ref info,IntPtr.Zero,0,body,P,out count,0);
    if(!encrypt && status==unchecked((int)0xC000A002)) return false; // STATUS_AUTH_TAG_MISMATCH
    Check(status);
    if(count!=P) throw new CryptographicException();
    if(encrypt){
       Buffer.BlockCopy(pcm,0,wire,0,H);
       Buffer.BlockCopy(meta,24,wire,H+P,16);
    }
    Buffer.BlockCopy(body,0,encrypt?wire:pcm,H,P);
    return true;
 }
 readonly byte[] body=new byte[Program.Packet];
 public void Dispose(){
    if(pin.IsAllocated) pin.Free();
    if(key!=IntPtr.Zero) BCryptDestroyKey(key);
    if(alg!=IntPtr.Zero) BCryptCloseAlgorithmProvider(alg,0);
    key=alg=IntPtr.Zero;
    Array.Clear(temp,0,temp.Length); Array.Clear(body,0,body.Length);
 }
}

// HMAC-SHA256 authenticates the handshake and derives a per-connection key
// with separate labels. Fresh 128-bit contributions from both peers prevent
// captured audio from being accepted by a new receiver instance.
sealed class SecureAudio:IDisposable {
 const int Control=68, H=Program.Header, Size=H+Program.Packet+16;
 readonly HMACSHA256 mac;
 readonly bool sender;
 readonly byte[] wire=new byte[Size], plain=new byte[H+Program.Packet];
 readonly Stopwatch clock=Stopwatch.StartNew();
 byte[] hello,reply,pending;
 PacketGcm cipher,candidate;
 long nextHello,expires;
 uint highest;
 bool seen;
 public bool Failed;
 public int SessionCount {get;private set;}
 public bool Ready {get{return cipher!=null && (!sender || clock.ElapsedMilliseconds<expires);}}
 readonly AudioQuality diagnostics;
 public SecureAudio(byte[] secret,bool send,AudioQuality diagnostics=null){
    this.diagnostics=diagnostics;
    if(secret==null || secret.Length!=32) throw new CryptographicException("Security key required.");
    mac=new HMACSHA256(secret);
    sender=send;
    if(send) {
       hello=new byte[Control];
       hello[0]=65;hello[1]=66;hello[2]=50;
       Buffer.BlockCopy(BridgeKey.RandomBytes(16),0,hello,4,16);
       Sign(hello,1);
    }
 }
 static bool Same(byte[] a,byte[] b,int offset,int length){
    if(a==null || b==null) return false;
    int diff=0;
    for(int i=offset;i<offset+length;i++) diff|=a[i]^b[i];
    return diff==0;
 }
 void Sign(byte[] msg,byte label){
    msg[3]=label;
    Buffer.BlockCopy(mac.ComputeHash(msg,0,36),0,msg,36,32);
 }
 PacketGcm Derive(byte[] msg){
    var context=(byte[])msg.Clone();
    context[3]=3;
    byte[] key=mac.ComputeHash(context,0,36);
    try{return new PacketGcm(key);} finally{Array.Clear(key,0,key.Length);}
 }
 void SendControl(UdpClient udp,byte[] message,IPEndPoint destination){
    udp.Send(message,Control,destination);
    if(diagnostics!=null) System.Threading.Interlocked.Increment(ref diagnostics.ControlSent);
 }
 public void Poll(UdpClient udp){
    if(!sender) return;
    long now=clock.ElapsedMilliseconds;
    if(now>=nextHello){
       SendControl(udp,hello,null);
       nextHello=now+(Ready?1000:200);
    }
    IPEndPoint from=null;
    for(int j=0;j<8 && udp.Available>0;j++) ControlMessage(udp,udp.Receive(ref from),from);
 }
 public void ControlMessage(UdpClient udp,byte[] msg,IPEndPoint from){
    if(msg.Length!=Control || msg[0]!=65 || msg[1]!=66 || msg[2]!=50 || msg[3]!=(sender?2:1)) return;
    // Count recognizable messages before authentication to distinguish wrong keys from silence.
    if(diagnostics!=null) System.Threading.Interlocked.Increment(ref diagnostics.ControlReceived);
    byte[] check=(byte[])msg.Clone();
    Sign(check,msg[3]);
    if(!Same(check,msg,36,32)){
       if(diagnostics!=null) System.Threading.Interlocked.Increment(ref diagnostics.ControlAuthFailures);
       Failed=true;return;
    }
    if(sender){
       if(!Same(hello,msg,4,16)) return;
       bool changed=!Same(reply,msg,4,32);
       if(changed || !Ready) SessionCount++;
       if(changed){
          if(cipher!=null) cipher.Dispose();
          cipher=Derive(msg); reply=msg;
       }
       expires=clock.ElapsedMilliseconds+4000;
       return;
    }
    // Do not switch an active stream on a hello alone.
    if(Same(reply,msg,4,16)){SendControl(udp,reply,from);return;}
    if(!Same(pending,msg,4,16)){
       pending=(byte[])msg.Clone();
       Buffer.BlockCopy(BridgeKey.RandomBytes(16),0,pending,20,16);
       Sign(pending,2);
       if(candidate!=null) candidate.Dispose();
       candidate=Derive(pending);
    }
    SendControl(udp,pending,from);
 }
 public void Send(UdpClient udp,byte[] pcm,AudioQuality quality=null){
    if(!sender || !Ready) throw new InvalidOperationException("Handshake required.");
    cipher.Transform(true,pcm,wire);
    long start=quality==null?0:quality.Uptime.Elapsed.Ticks;
    udp.Send(wire,Size);
    if(quality!=null) quality.UdpCompleted(start);
 }
 public void Receive(UdpClient udp,byte[] data,IPEndPoint from,StreamBuffer stream){
    if(data.Length==Control){ControlMessage(udp,data,from);return;}
    // Audio from a previous connection may arrive before the next hello.
    if(cipher==null && candidate==null) return;
    if(data.Length!=Size || data[0]!=65 || data[1]!=66 || data[2]!=50 || data[3]!=0) return;
    Buffer.BlockCopy(data,0,plain,0,H);
    uint number=BitConverter.ToUInt32(data,8);
    if(cipher==null || !cipher.Transform(false,plain,data)){
       if(candidate==null || !candidate.Transform(false,plain,data)){
          if(diagnostics!=null) System.Threading.Interlocked.Increment(ref diagnostics.AudioAuthFailures);
          Failed=true;return;
       }
       if(cipher!=null) cipher.Dispose();
       cipher=candidate; candidate=null; reply=pending; pending=null;
       seen=false;
    }
    if(seen && number<=highest) return;
    highest=number; seen=true;
    stream.Push(plain,from);
 }
 public void Dispose(){
    if(cipher!=null) cipher.Dispose();
    if(candidate!=null) candidate.Dispose();
    mac.Dispose(); Array.Clear(plain,0,plain.Length);
 }
}
