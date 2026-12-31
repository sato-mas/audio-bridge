using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

// Collect adapter information only when the user copies the report.
static class NetworkDiagnostics {
 const string Unknown="Unknown";
 internal static string Address(IPAddress ip) {
    if(ip==null) return Unknown;
    if(ip.AddressFamily!=AddressFamily.InterNetwork) return "Masked";
    byte[] b=ip.GetAddressBytes();
    return b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31) ||
           (b[0]==192 && b[1]==168) ? ip.ToString() : "Masked";
 }
 internal sealed class Adapter {
    public string Type=Unknown,Profile=Unknown,IP=Unknown;
    public Adapter() {}
    public Adapter(string type,string profile,IPAddress ip,int prefix) {
       Type=type; Profile=profile; IP=Address(ip);
       if(IP!="Masked" && IP!=Unknown && prefix>=0 && prefix<=32) IP+="/"+prefix;
    }
 }
 internal static void AppendAdapters(StringBuilder text,List<Adapter> adapters) {
    if(adapters.Count>1) {
       text.AppendLine("Local networks:");
       foreach(var a in adapters) text.AppendLine("  "+a.Type+" / "+a.Profile+" / "+a.IP);
       return;
    }
    var one=adapters.Count==0?new Adapter():adapters[0];
    text.AppendLine("Network type: "+one.Type);
    text.AppendLine("Network profile: "+one.Profile);
    text.AppendLine("Local IP: "+one.IP);
 }
 public static void Append(StringBuilder text,Config config,AudioQuality q,bool inactive=false,int port=0) {
    var peer=q.Peer;
    IPAddress remote=config.Sender?q.Destination:(peer==null?null:peer.Address);
    if(config.Sender && remote==null) IPAddress.TryParse(config.Host,out remote);
    IPAddress local=config.Sender?q.LocalAddress:null;
    bool listAll=!config.Sender && (peer==null || inactive);
    var adapters=new List<Adapter>();
    try {
       // A wildcard listener has no unique local address. Ask Windows for the
       // reply route to the authenticated peer. No DNS lookup or packet send.
       if(!config.Sender && !listAll) {
          using(var route=new UdpClient(AddressFamily.InterNetwork)) {
             route.Connect(peer);
             local=((IPEndPoint)route.Client.LocalEndPoint).Address;
          }
       }
       if(listAll || (local!=null && !local.Equals(IPAddress.Any))) {
          foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
             if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
             string type=nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?"Wi-Fi":nic.NetworkInterfaceType.ToString();
             string profile=null;
             try {
                foreach(var entry in nic.GetIPProperties().UnicastAddresses) {
                   var ip=entry.Address;
                   if(ip.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) ||
                      ip.Equals(IPAddress.Any) || (!listAll && !ip.Equals(local))) continue;
                   if(profile==null) {
                      try { profile=Profile(new Guid(nic.Id)); }
                      catch(Exception) { profile=Unknown; }
                   }
                   adapters.Add(new Adapter(type,profile,ip,entry.PrefixLength));
                }
             } catch(NetworkInformationException) { continue; }
             if(!listAll && adapters.Count>0) break;
          }
       }
    } catch(Exception) { /* Network changes and unavailable NLM must not prevent copying. */ }
    if(adapters.Count==0 && local!=null) adapters.Add(new Adapter(Unknown,Unknown,local,-1));
    AppendAdapters(text,adapters);
    if(config.Sender) text.AppendLine("Destination IP: "+Address(remote));
    text.AppendLine((config.Sender?"Destination port: ":"Listening port: ")+(port==0?config.Port:port));
    if(!config.Sender) text.AppendLine("Last sender IP: "+(remote==null?"\u2014":Address(remote)));
    text.AppendLine("Device selection: "+(string.IsNullOrEmpty(config.DeviceId)?"Default":"Specific"));
    int peak=q.AudioPeak;
    text.AppendLine("Audio peak: "+(peak<0?"\u2014":peak+"/32768"));
    text.AppendLine("Last packet age: "+q.PacketAge);
 }

 // Windows Network List Manager, netlistmgr.h. Match the adapter GUID only.
 internal static string Profile(Guid adapter) {
    var manager=(IManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")));
    var connections=manager.GetNetworkConnections();
    IConnection connection;
    uint fetched;
    while(connections.Next(1,out connection,out fetched)==0 && fetched==1) {
       if(connection.GetAdapterId()!=adapter) continue;
       switch(connection.GetNetwork().GetCategory()) {
          case 0:return "Public";
          case 1:return "Private";
          case 2:return "DomainAuthenticated";
       }
    }
    return Unknown;
 }
 [ComImport,Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
 interface IManager {
    void GetNetworks(); void GetNetwork();
    IConnections GetNetworkConnections();
 }
 [ComImport,Guid("DCB00006-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
 interface IConnections {
    void NewEnum();
    [PreserveSig] int Next(uint count,out IConnection connection,out uint fetched);
 }
 [ComImport,Guid("DCB00005-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
 interface IConnection {
    INetwork GetNetwork();
    void IsConnectedToInternet(); void IsConnected(); void GetConnectivity(); void GetConnectionId();
    Guid GetAdapterId();
 }
 [ComImport,Guid("DCB00002-570F-4A9B-8D69-199FDBA5723B"),InterfaceType(ComInterfaceType.InterfaceIsDual)]
 interface INetwork {
    void GetName(); void SetName(); void GetDescription(); void SetDescription();
    void GetNetworkId(); void GetDomainType(); void GetNetworkConnections(); void GetTimeCreatedAndConnected();
    void IsConnectedToInternet(); void IsConnected(); void GetConnectivity();
    int GetCategory();
 }
}
