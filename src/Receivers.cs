using System;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using Microsoft.Win32;

partial class Program {
 static int[] ParsePorts(string value,bool sender) {
    string[] parts=value.Split(',');
    if(parts.Length>3 || (sender && parts.Length>1))
       throw new ArgumentException("Use one sender port or up to three receiver ports.");
    int[] ports=new int[parts.Length];
    for(int i=0;i<parts.Length;i++) {
       int port;
       if(!int.TryParse(parts[i].Trim(),System.Globalization.NumberStyles.None,
          System.Globalization.CultureInfo.InvariantCulture,out port) || port<1 || port>65535)
          throw new ArgumentException("UDP ports must be numbers from 1 to 65535.");
       if(Array.IndexOf(ports,port)>=0) throw new ArgumentException("Duplicate UDP port: "+port);
       ports[i]=port;
    }
    return ports;
 }

 // Mixer settings follow the numbered slot across restarts and device changes.
 sealed class ReceiverSlot {
    public readonly int Number,Port;
    public readonly Guid GroupId;
    // Reuse the original single-port session when adding a second receiver.
    // Windows can keep a stopped session visible in the mixer.
    public Guid SessionId { get { return Number==1?Guid.Empty:GroupId; } }
    public readonly string Name,Prefix;
    public long LastFailure,LastPacket;
    public volatile bool Retrying;
    public readonly AudioQuality Quality;
    public UdpClient Socket;
    public Thread Worker;
    public Exception Error;
    public ReceiverSlot(int number,int port,bool tray) {
       if(tray) Quality=new AudioQuality();
       Number=number; Port=port;
       GroupId=new Guid("62ec8b9d-a4a8-452f-a5c6-e06372eac00"+number);
       Name="AudioBridge "+number+" (UDP "+port+")";
       Prefix="[RX "+number+" UDP "+port+"] ";
       try { Socket=new UdpClient(port); }
       catch(SocketException e) { throw new InvalidOperationException(Prefix+"Cannot bind: "+e.Message,e); }
    }
    public void Start(Config config) {
       var thread=new Thread(delegate() {
          try { StreamAudio(config,Socket,this); }
          catch(Exception e) { Error=e; quit=true; if(Quality!=null) failure=Prefix+e.Message; }
       });
       thread.SetApartmentState(ApartmentState.MTA);
       thread.Start();
       Worker=thread;
    }
 }

 static ReceiverSlot[] StartReceivers(Config config,bool tray) {
    var slots=new System.Collections.Generic.List<ReceiverSlot>();
    try {
       slots.Add(new ReceiverSlot(1,config.Port,tray));
       if(config.Port2!=0) slots.Add(new ReceiverSlot(2,config.Port2,tray));
       if(config.Port3!=0) slots.Add(new ReceiverSlot(3,config.Port3,tray));
       NetworkChange.NetworkAddressChanged+=NetworkChanged;
       SystemEvents.PowerModeChanged+=PowerChanged;
       foreach(var slot in slots) slot.Start(config);
       return slots.ToArray();
    } catch { StopReceivers(slots.ToArray()); throw; }
 }

 static void StopReceivers(ReceiverSlot[] slots) {
    quit=true;
    foreach(var slot in slots) {
       if(slot.Worker!=null) slot.Worker.Join();
       slot.Socket.Close();
    }
    SystemEvents.PowerModeChanged-=PowerChanged;
    NetworkChange.NetworkAddressChanged-=NetworkChanged;
 }

 static void RunReceivers(Config config) {
    var slots=StartReceivers(config,false);
    try {
       foreach(var slot in slots) slot.Worker.Join();
       foreach(var slot in slots)
          if(slot.Error!=null) throw new InvalidOperationException(slot.Prefix+slot.Error.Message,slot.Error);
    } finally { StopReceivers(slots); }
 }
}
