using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using Microsoft.Win32;
partial class Program {
 // Keep the user's clipboard untouched when exercising the real CopyButton.
 static class Clipboard {
    public static string Text;
    public static void SetText(string value) { Text=value; }
 }
 static void TestPlaybackMetrics() {
    var q=new AudioQuality();
    q.RecordGap(0,23);
    q.RecordGap(TimeSpan.TicksPerSecond,10);
    q.RecordGap(9*TimeSpan.TicksPerSecond,8);
    if(q.MaxGap!=23) throw new Exception("Early gap expiry");
    q.RecordGap(10*TimeSpan.TicksPerSecond,6);
    if(q.MaxGap!=10) throw new Exception("Gap window");
    q.Incoming(0,260,true);
    if(q.MaxGap!=-1) throw new Exception("Gap reset");
    q.Incoming(12,65,true);
    if(q.MaxGap<0 || q.Jitter!=-1) throw new Exception("Short gap lost on playback reset");
    q.NewSession(null);
    if(q.MaxGap!=-1) throw new Exception("Previous session gap retained");
    q.Render(0,0,480,true);
    q.Render(1920,100,0,false);
    q.Render(960,-40,48,false);
    q.Render(0,0,480,true);
    if(q.Underruns!=0 || q.SilentFrames!=0) throw new Exception("Premature silence count");
    if(!q.AudioDetails(false,q.AutoHistory).Contains("Last underrun: \u2014") ||
       !q.AudioDetails(false,q.AutoHistory).Contains("Last buffer change: \u2014") ||
       !q.AudioDetails(false,q.AutoHistory).Contains("Underruns since buffer change: \u2014") ||
       AudioQuality.Ago(TimeSpan.FromSeconds(86622).Ticks,0)!="1d 00:03:42 ago")
       throw new Exception("Initial diagnostic times");
    q.Incoming(0,249,false);
    q.PublishPlayback();
    var p=q.Playback;
    if(p.Mean!=5 || p.Min!=0 || p.Max!=10 || p.Correction!=20 || q.SilentFrames!=528 || q.Underruns!=1)
       throw new Exception("Playback totals");
    q.AutoTarget=25;
    if(!q.AudioDetails(false,q.AutoHistory).Contains("Underruns since buffer change: 0"))
       throw new Exception("Previous underrun included");
    q.Render(960,10,0,false);
    q.Render(0,0,24,false);
    q.Incoming(0,5,false);
    q.PublishPlayback();
    if(q.Playback.Max!=5 || q.Underruns!=2 || q.SilentFrames!=552) throw new Exception("Refill and resume");
    q.AutoTarget=25;
    string afterChange=q.AudioDetails(false,q.AutoHistory);
    if(!afterChange.Contains("Underruns since buffer change: 1") || afterChange.Contains("Last underrun: \u2014") ||
       afterChange.Contains("Last buffer change: \u2014")) throw new Exception("Target stability");
    q.AutoTarget=20;
    if(!q.AudioDetails(false,q.AutoHistory).Contains("Underruns since buffer change: 0"))
       throw new Exception("Shrink baseline");
    q.Render(0,0,480,true);
    q.Incoming(0,250,false);
    q.Render(0,0,480,true);
    q.Render(960,0,0,false);
    q.Render(0,0,480,false);
    q.Incoming(0,1500000,true);
    if(q.Underruns!=2 || q.SilentFrames!=552) throw new Exception("Idle time counted as silence");
    q.ClearStream();
    if(q.Playback!=null || q.SilentFrames!=552) throw new Exception("Stream reset");
    q.SocketErrors=3; q.Rate=200;
    q.NewSession(null);
    q.UpdateRate();
    if(q.Rate!=0 || q.Total!=0 || q.Missing!=0 || q.SilentFrames!=0 || q.Underruns!=0 ||
       q.SocketErrors!=0 || q.Sessions!=2) throw new Exception("New session counters");
    var plain=new StreamBuffer(10);
    var measured=new StreamBuffer(10) {Quality=new AudioQuality()};
    var packet=new byte[Packet+Header];
    BitConverter.GetBytes(0x324241).CopyTo(packet,0);
    var a=new byte[Packet*2]; var b=new byte[a.Length];
    var random=new Random(123);
    int seq=0;
    for(int tick=0;tick<400;tick++) {
       for(int n=0;n<(tick%20<3?0:2);n++) {
          BitConverter.GetBytes(seq++).CopyTo(packet,8);
          random.NextBytes(a);
          Buffer.BlockCopy(a,0,packet,Header,Packet);
          plain.Push(packet); measured.Push(packet);
       }
       plain.Read(a,a.Length); measured.Read(b,b.Length);
       for(int i=0;i<a.Length;i++) if(a[i]!=b[i]) throw new Exception("Metrics changed PCM");
    }
    if(measured.Quality.Underruns==0 || measured.Quality.SilentFrames==0) throw new Exception("No starvation");
    Console.WriteLine("PASS: gap expiry, queue and correction, refill silence, byte-identical PCM");
 }
 partial class Settings {
    int searches;
    System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<int>> MockSearch(byte[] key,int target) {
       Interlocked.Increment(ref searches);
       var result=new System.Collections.Generic.Dictionary<string,System.Collections.Generic.List<int>>();
       if(target==6001) result.Add("192.168.1.20",new System.Collections.Generic.List<int>{5000,6001});
       if(target==6002) result.Add("192.168.1.22",new System.Collections.Generic.List<int>{6002});
       return result;
    }
    void WaitForSearch(int count) {
       var timer=System.Diagnostics.Stopwatch.StartNew();
       while(searching && timer.ElapsedMilliseconds<3000) { Application.DoEvents(); Thread.Sleep(5); }
       if(searching || searches!=count || destination.DroppedDown || sendPort.DroppedDown)
          throw new Exception("Unexpected automatic search count or dropdown: "+searches);
    }
    public void TestAutoSearch() {
       Opacity=0; ShowInTaskbar=false; Show(); Application.DoEvents();
       WaitForSearch(1);
       if(destination.Items.Count!=1 || sendPort.Items.Count!=2 || sendPort.Text!="6001")
          throw new Exception("Missing initial suggestions");
       receiver.Checked=true;
       WaitForSearch(1);
       sender.Checked=true;
       receiver.Checked=true;
       sender.Checked=true;
       destination.Text="manual-host";
       sendPort.Text="6002";
       WaitForSearch(3);
       if(destination.Items.Count!=1 || !destination.Items.Contains("192.168.1.22") ||
          destination.Text!="manual-host" || sendPort.Text!="6002")
          throw new Exception("Automatic search overwrote manual input");
       receiver.Checked=true;
       securityKey.Text="";
       sender.Checked=true;
       WaitForSearch(3);
       if(search.Enabled || destination.Items.Count!=0) throw new Exception("Search without key");
       securityKey.Text=BridgeKey.Generate();
       sendPort.Text="6001";
       FindReceivers(false);
       sendPort.Focus();
       sendPort.Text="6002";
       WaitForSearch(4);
       if(sendPort.Text!="6002" || destination.Items.Count!=0 || !search.Enabled)
          throw new Exception("Stale manual results after editing port");
       FindReceivers(false);
       destination.Text="new-host";
       WaitForSearch(5);
       if(destination.Text!="new-host" || destination.Items.Count!=0)
          throw new Exception("Stale manual results after editing destination");
       FindReceivers(false);
       var timeout=System.Diagnostics.Stopwatch.StartNew();
       while(searching && timeout.ElapsedMilliseconds<3000) { Application.DoEvents(); Thread.Sleep(5); }
       if(searching || !destination.DroppedDown || !destination.Items.Contains("192.168.1.22"))
          throw new Exception("Unedited manual search did not open results");
       destination.DroppedDown=false;
       Console.WriteLine("PASS: automatic Sender discovery on open and mode switch, rapid switching, no key and manual edits");
    }
    public void CheckSearchControls() {
       WaitForSearch(1);
       if(!search.Visible || !search.Enabled || securityKey.Top>=sender.Top ||
          ipPanel.Bottom>appName.Top || ipPanel.Top<=device.Bottom ||
          versionLink.Left!=ipPanel.Left || versionLink.Top!=appName.Top || appName.Right>versionLink.Left)
          throw new Exception("Search layout");
       destination.Text="192.168.1.21";
       sendPort.Text="6001";
       var commit=typeof(ComboBox).GetMethod("OnSelectionChangeCommitted",
          System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
       commit.Invoke(destination,new object[]{EventArgs.Empty});
       if(destination.Text!="192.168.1.21" || sendPort.Text!="6001")
          throw new Exception("Empty destination list changed manual input");
       string saved=securityKey.Text;
       securityKey.Text="invalid";
       if(search.Enabled) throw new Exception("Search enabled with invalid key");
       securityKey.Text=saved;
       const string host="192.168.1.20";
       found.Add(host,new System.Collections.Generic.List<int>{5000,5001,6000});
       destination.Items.Add(host);
       destination.SelectedIndex=0;
       commit.Invoke(destination,new object[]{EventArgs.Empty});
       if(sendPort.Items.Count!=3 || sendPort.Text!="5000") throw new Exception("Port suggestions");
       sendPort.SelectedIndex=2;
       securityKey.Text=BridgeKey.Generate();
       if(!search.Enabled || destination.Items.Count!=0 || sendPort.Items.Count!=0 ||
          sendPort.Text!="6000" || destination.Text!=host) throw new Exception("Stale results or lost input");
       securityKey.Text=saved;
       Console.WriteLine("PASS: search controls, port suggestions, key changes and manual input");
    }
 }
 sealed partial class SharingNotifications {
    public void TestDialogLifetime(Config c,Icon icon,bool closeButton) {
       using(var form=new Settings(c,icon)) {
          popup=new SharingPopup("127.0.0.1:5000") {Opacity=0};
          popup.FormClosing+=OnPopupClosing;
          var original=popup;
          original.Show();
          original.Activate();
          form.Opacity=0;
          form.ShowInTaskbar=false;
          bool hidden=false;
          form.Shown+=delegate {
             form.BeginInvoke((Action)delegate {
                if(closeButton) original.Close(); else Dismiss();
                hidden=popup==null && !original.IsDisposed && !original.Visible && form.Visible;
                if(form.IsHandleCreated) form.Close();
             });
          };
          ShowSettings(form,true);
          if(!hidden || !original.IsDisposed || previousWindow!=null)
             throw new Exception("Sharing popup lifetime during Settings");
       }
    }
 }
 static void TestSettingsOwner(Config c) {
    using(var icon=new Icon(@"assets\AudioBridge.ico",32,32))
    using(var popup=new SharingPopup("127.0.0.1:5000"))
    using(var form=new Settings(c,icon)) {
       popup.Opacity=0;
       popup.Show();
       popup.Activate();
       form.Opacity=0;
       form.ShowInTaskbar=false;
       bool survived=false;
       form.Shown+=delegate {
          form.BeginInvoke((Action)delegate {
             popup.Dispose();
             if(!form.IsHandleCreated) return;
             survived=form.Visible && !form.TopMost && form.DialogResult==DialogResult.None;
             form.Close();
          });
       };
       ShowSettings(form,true);
       if(!survived) throw new Exception("Sharing popup dismissal closed Settings");
       using(var sharing=new SharingNotifications()) {
          sharing.TestDialogLifetime(c,icon,false);
          sharing.TestDialogLifetime(c,icon,true);
       }
       Console.WriteLine("PASS: deferred disposal on timeout and manual dismissal, Settings reopen");
       Console.WriteLine("PASS: Settings survives sharing popup dismissal after duplicate launch");
    }
 }
 static void TestDiscovery() {
    var ip=System.Net.IPAddress.Loopback;
    byte[] key=BridgeKey.RandomBytes(32),wrong=BridgeKey.RandomBytes(32);
    using(var tx=new UdpClient(new System.Net.IPEndPoint(ip,0)))
    using(var rx=new UdpClient(new System.Net.IPEndPoint(ip,0))) {
       var peer=(System.Net.IPEndPoint)tx.Client.LocalEndPoint;
       int p=((System.Net.IPEndPoint)rx.Client.LocalEndPoint).Port;
       var listener=new Discovery(key,new Config {Port=5000,Port2=p,Port3=6000});
       long now=DateTime.UtcNow.Ticks;
       byte[] request=Discovery.Request(key,ip,now);
       if(listener.Handle(rx,new byte[Program.Packet+28],peer) || listener.Handle(rx,new byte[68],peer))
          throw new Exception("Discovery intercepted AB2");
       listener.Handle(rx,Discovery.Request(wrong,ip,now),peer);
       listener.Handle(rx,Discovery.Request(key,ip,now-TimeSpan.TicksPerMinute*3),peer);
       listener.Handle(rx,Discovery.Request(key,System.Net.IPAddress.Any,now),peer);
       if(tx.Client.Poll(50000,SelectMode.SelectRead)) throw new Exception("Unexpected discovery reply");
       byte[] local=Discovery.Request(key,ip,now);
       Discovery.TrackLocal(local,true);
       try {
          listener.Handle(rx,(byte[])local.Clone(),peer);
          if(tx.Client.Poll(50000,SelectMode.SelectRead)) throw new Exception("Replied to own search");
          // A different request from the same address must still get a reply.
          listener.Handle(rx,request,peer);
       } finally { Discovery.TrackLocal(local,false); }
       tx.Client.ReceiveTimeout=1000;
       System.Net.IPEndPoint source=null;
       byte[] reply=tx.Receive(ref source);
       int[] ports=Discovery.Decode(key,request,reply,source.Port);
       if(ports==null || ports.Length!=3 || ports[0]!=5000 || ports[1]!=p || ports[2]!=6000)
          throw new Exception("Discovery ports");
       if(Discovery.Decode(wrong,request,reply,p)!=null ||
          Discovery.Decode(key,Discovery.Request(key,ip,now),reply,p)!=null)
          throw new Exception("Reply not bound to key and request");
       reply[13]^=1;
       if(Discovery.Decode(key,request,reply,p)!=null) throw new Exception("Modified reply");
       listener.Handle(rx,Discovery.Request(key,ip,now),peer);
       Thread.Sleep(300);
       listener.Handle(rx,request,peer);
       if(tx.Client.Poll(50000,SelectMode.SelectRead)) throw new Exception("Rate limit or replay");
    }
    Console.WriteLine("PASS: authenticated discovery, 3 ports, expiration, wrong key, modified reply, rate limit and replay");
 }
 static void TestStatistics() {
    TestDiscovery();
    TestPlaybackMetrics();
    foreach(string ip in new[]{"10.0.0.1","172.16.0.1","172.31.255.254","192.168.1.10"})
       if(NetworkDiagnostics.Address(System.Net.IPAddress.Parse(ip))!=ip) throw new Exception("Private address");
    foreach(string ip in new[]{"172.15.1.1","172.32.1.1","192.169.0.1","100.64.0.1","203.0.113.7","127.0.0.1","169.254.1.1","::1","::ffff:192.168.0.1"})
       if(NetworkDiagnostics.Address(System.Net.IPAddress.Parse(ip))!="Masked") throw new Exception("Address disclosure");
    var safe=new System.Text.StringBuilder();
    var idle=new AudioQuality();
    NetworkDiagnostics.Append(safe,new Config(),idle);
    if(!safe.ToString().Contains("Last sender IP: \u2014") ||
       !(safe.ToString().Contains("Local IP: ") || safe.ToString().Contains("Local networks:")) ||
       !safe.ToString().Contains("Device selection: Default") || !safe.ToString().Contains("Last packet age: \u2014"))
       throw new Exception("Idle diagnostics");
    var adapters=new System.Collections.Generic.List<NetworkDiagnostics.Adapter>();
    NetworkDiagnostics.AppendAdapters(safe.Clear(),adapters);
    if(!safe.ToString().Contains("Local IP: Unknown")) throw new Exception("No active adapter");
    adapters.Add(new NetworkDiagnostics.Adapter("Wi-Fi","Private",System.Net.IPAddress.Parse("192.168.1.20"),24));
    NetworkDiagnostics.AppendAdapters(safe.Clear(),adapters);
    if(!safe.ToString().Contains("Local IP: 192.168.1.20/24")) throw new Exception("Single adapter");
    adapters.Add(new NetworkDiagnostics.Adapter("Ethernet","Public",System.Net.IPAddress.Parse("203.0.113.8"),27));
    NetworkDiagnostics.AppendAdapters(safe.Clear(),adapters);
    if(!safe.ToString().StartsWith("Local networks:") || !safe.ToString().Contains("Wi-Fi / Private / 192.168.1.20/24") ||
       !safe.ToString().Contains("Ethernet / Public / Masked") || safe.ToString().Contains("203.0.113") ||
       safe.ToString().Contains("/27")) throw new Exception("Multiple adapter privacy");
    safe.Clear();
    idle.PacketCompleted();
    idle.LocalAddress=System.Net.IPAddress.Parse("203.0.113.10");
    NetworkDiagnostics.Append(safe,new Config {Sender=true,Host="203.0.113.11"},idle);
    if(safe.ToString().Contains("203.0.113.") || !safe.ToString().Contains("Destination IP: Masked") ||
       !safe.ToString().Contains("Local IP: Masked") || !idle.PacketAge.EndsWith(" ms"))
       throw new Exception("Masked diagnostics");
    var peer=new System.Net.IPEndPoint(System.Net.IPAddress.Parse("192.168.1.10"),51000);
    var q=new AudioQuality();
    var stream=new StreamBuffer(5) {Quality=q};
    byte[] data=new byte[Packet+Header];
    BitConverter.GetBytes(0x324241).CopyTo(data,0);
    stream.Push(data,peer);
    data[8]=2; stream.Push(data,peer); stream.Push(data,peer);
    if(q.Total!=2 || q.Missing!=1 || q.Peer!=peer || q.Jitter<0) throw new Exception("Gap counters");
    stream.Read(new byte[4*Packet],4*Packet);
    data[8]=3; stream.Push(data,peer);
    if(q.Underruns!=1) throw new Exception("Underrun count");
    data[4]=1; data[8]=30; stream.Push(data,peer);
    if(q.Sessions!=2 || q.Total!=1 || q.Missing!=0 || q.SilentFrames!=0 || q.Underruns!=0 ||
       q.Jitter!=-1 || q.MaxGap!=-1) throw new Exception("Session accounting");
    q.Incoming(0,6,false);
    if(q.Jitter!=1) throw new Exception("Arrival jitter");
    try {
       foreach(bool sender in new[]{false,true}) {
          active=new Config {Sender=sender,AutoBuffer=false,BufferMs=35,Host="private.example",DeviceId="private-device",ProtectedKey="secret-test-key"};
          quality=new AudioQuality {Mmcss="Audio",Total=1005000,Rate=200,Jitter=0.84,Missing=20,Peer=peer,
             Destination=peer.Address,AudioPeak=4866,
             Playback=new AudioQuality.Interval {Mean=15.4,Min=5,Max=25.8,Correction=42},Underruns=1,SilentFrames=48};
          quality.RecordGap(quality.Uptime.Elapsed.Ticks,12.4);
          quality.AudioLoop(); quality.Captured();
          quality.AudioLoop(); quality.Captured(); quality.UdpCompleted(quality.Uptime.Elapsed.Ticks);
          Interlocked.Exchange(ref lastPacket,System.Diagnostics.Stopwatch.GetTimestamp());
          waitingForPeer=false;
          using(var popup=new StatisticsPopup())
          using(var bmp=new Bitmap(popup.Width,popup.Height)) {
             popup.Opacity=0;
             popup.Show();
             Application.DoEvents();
             string report=popup.Diagnostics();
             string nl=Environment.NewLine;
             if(!report.Contains(nl+"Mode: "+(sender?"Sender":"Receiver")+nl+"Encryption: AES-256-GCM"+nl+
                (sender?"Windows build:":"Configured buffer:")) ||
                !report.Contains(nl+nl+"Network type:") || !report.Contains(nl+nl+"Session age:") ||
                !report.Contains(nl+nl+"Control packets sent: 0"+nl+"Control packets received: 0"+nl) ||
                report.IndexOf("Mode:")!=report.LastIndexOf("Mode:")) throw new Exception("Diagnostic grouping");
             if(report.Contains("Last underrun:")==sender || report.Contains("Last buffer change:") ||
                report.Contains("Underruns since buffer change:")) throw new Exception("Receiver detail visibility");
             if(report.Contains("Auto buffer min / max:") || !report.Contains("Control auth failures: 0") ||
                report.Contains("Audio auth failures: 0")==sender) throw new Exception("Mode-specific diagnostics");
             if(!report.StartsWith("AudioBridge "+BuildInfo.Version+Environment.NewLine)) throw new Exception("Diagnostic version");
             if(!report.Contains("MMCSS: Audio") || report.IndexOf("MMCSS:")!=report.LastIndexOf("MMCSS:"))
                throw new Exception("MMCSS status missing or duplicated");
             foreach(string label in new[]{"Max loop interval:","GC collections (Gen 0 / 1 / 2):"})
                if(!report.Contains(label) || report.Contains(label+" \u2014")) throw new Exception("Audio detail: "+label);
             if(report.Contains("Max UDP receive time:")==sender || report.Contains("Max UDP receive time: \u2014"))
                throw new Exception("Receiver UDP timing");
             foreach(string label in new[]{"Max capture gap:","Max UDP send time:"})
                if(report.Contains(label)!=sender || report.Contains(label+" \u2014")) throw new Exception("Sender detail: "+label);
             foreach(string label in new[]{"Max receive gap:","Queue min / max:","Inserted silence:"})
                if(report.Contains(label)==sender) throw new Exception("Receiver metric: "+label);
             if(report.Contains("Configured buffer: 35 ms")==sender || report.Contains("Queued audio:")==sender)
                throw new Exception("Receiver buffer diagnostics");
             if(!report.Contains((sender?"Destination IP: ":"Last sender IP: ")+"192.168.1.10") ||
                !report.Contains((sender?"Destination port: ":"Listening port: ")+"5000") ||
                !report.Contains("Audio peak: 4866/32768") || !report.Contains("Device selection: Specific") ||
                report.Contains("private") || report.Contains("secret-test-key") ||
                !report.Contains(sender?"Mode: Sender":"Mode: Receiver") || report.Contains("Arrival jitter")==sender ||
                report.Contains("Max send gap: "+12.4.ToString("F2")+" ms")!=sender ||
                report.Contains("Socket errors")!=sender) throw new Exception("Diagnostics content");
             popup.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
             bmp.Save(Path.Combine("artifacts",sender?"stats-sender.png":"stats-receiver.png"));
             Clipboard.Text=null;
             ((Button)popup.Controls[0]).PerformClick();
             if(Clipboard.Text!=report) throw new Exception("Copy diagnostics");
             var elapsed=System.Diagnostics.Stopwatch.StartNew();
             while(!popup.IsDisposed && elapsed.ElapsedMilliseconds<2000) {
                Application.DoEvents();
                Thread.Sleep(10);
             }
             if(!popup.IsDisposed || elapsed.ElapsedMilliseconds<700) throw new Exception("Copy dismissal");
          }
          if(!sender) {
             active.AutoBuffer=true;
             foreach(int target in new[]{25,30,25,25}) quality.AutoTarget=target;
             quality.ControlAuthFailures=3; quality.AudioAuthFailures=2;
             using(var autoPopup=new StatisticsPopup()) {
                string report=autoPopup.Diagnostics();
                foreach(string item in new[]{"Configured buffer: Auto (25 ms)","Auto buffer min / max: 20 / 30 ms",
                   "Auto increases: 2","Auto decreases: 1","Control auth failures: 3","Audio auth failures: 2",
                   "Last buffer change: 00:","Underruns since buffer change: 0"})
                   if(!report.Contains(item)) throw new Exception("Auto diagnostic: "+item);
             }
             quality.NewSession(quality.Peer);
             var history=quality.AutoHistory;
             if(history.ChangedAt!=-1 || !quality.AudioDetails(false,history).Contains("Last underrun: \u2014"))
                throw new Exception("Session timestamp reset");
             if(history.Min!=20 || history.Max!=20 || history.Target!=20 || history.Increases!=0 || history.Decreases!=0 ||
                quality.ControlAuthFailures!=0 || quality.AudioAuthFailures!=0) throw new Exception("Session diagnostics reset");
          }
       }
    } finally { active=null; quality=null; Interlocked.Exchange(ref lastPacket,0); }
    Console.WriteLine("PASS: statistics, packet gaps, session reset, jitter, underruns and diagnostic privacy");
 }
 static void TestSharing(string key) {
    var state=new SharingState();
    var sender=new Config {Sender=true,Host="192.168.1.20",ProtectedKey=BridgeKey.Protect(key)};
    var same=new Config {Sender=true,Host="192.168.1.20",ProtectedKey=BridgeKey.Protect(key),DeviceId="other"};
    if(state.Update(sender,false,false,false,false) || !state.Update(sender,true,false,false,false) ||
       state.Update(sender,true,false,false,false)) throw new Exception("First authenticated connection");
    if(state.Update(sender,false,false,false,false) || state.Update(sender,true,false,false,false) ||
       state.Update(same,true,false,false,false)) throw new Exception("Unnecessary sharing notification");
    if(state.Update(same,true,true,false,false) || !state.Update(same,true,false,true,false) ||
       state.Update(same,true,false,false,false)) throw new Exception("Session unlock");
    if(state.Update(same,false,true,false,true) || state.Update(same,true,true,false,false) ||
       !state.Update(same,true,false,true,false) || state.Update(same,true,false,false,false))
       throw new Exception("Resume while locked");
    if(state.Update(same,false,false,false,true) || !state.Update(same,true,false,false,false))
       throw new Exception("Resume before authentication");
    if(state.Update(same,false,false,true,false) || state.Update(same,true,false,false,false))
       throw new Exception("Unlock without a connection");
    var host=new Config {Sender=true,Host="192.168.1.21",ProtectedKey=same.ProtectedKey};
    var port=new Config {Sender=true,Host=host.Host,Port=5100,ProtectedKey=host.ProtectedKey};
    var changed=new Config {Sender=true,Host=port.Host,Port=5100,ProtectedKey=BridgeKey.Protect(BridgeKey.Generate())};
    if(!state.Update(host,true,false,false,false) || !state.Update(port,true,false,false,false) ||
       state.Update(changed,false,false,false,false) || !state.Update(changed,true,false,false,false))
       throw new Exception("Destination or key change");
    if(state.Update(new Config(),true,false,true,true) || !state.Update(sender,true,false,false,false))
       throw new Exception("Receiver / Sender switch");
    using(var popup=new SharingPopup(sender.Host+":5000"))
    using(var bmp=new Bitmap(popup.Width,popup.Height)) {
       popup.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
       bmp.Save(Path.Combine("artifacts","sharing.png"));
    }
    Console.WriteLine("PASS: sharing notifications, authenticated changes, resume, unlock and suppression");
 }
 static void TestSenderStatus() {
    active=new Config {Sender=true};
    using(var rx=new UdpClient(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback,0)))
    using(var tx=new UdpClient()) {
       tx.Connect((System.Net.IPEndPoint)rx.Client.LocalEndPoint);
       var shared=BridgeKey.RandomBytes(32);
       using(var sender=new SecureAudio(shared,true))
       using(var receiver=new SecureAudio(shared,false)){
       var stream=new StreamBuffer(20,sender) {Quality=new AudioQuality()};
       System.Net.IPEndPoint peer=null;
       rx.Client.ReceiveTimeout=2000;
       sender.Poll(tx);
       byte[] hello=rx.Receive(ref peer);
       receiver.Receive(rx,hello,peer,stream);
       WaitForAudio(delegate{sender.Poll(tx);return sender.Ready;},"negotiate");

       var data=new byte[Packet];
       SendAudio(stream,tx,data,Packet-4);
       if(TrayStatus()!="Waiting for audio") throw new Exception("partial packet");
       SendAudio(stream,tx,data,4);
       if(TrayStatus()!="Sending" || !rx.Client.Poll(1000000,SelectMode.SelectRead)) throw new Exception("send");
       if(stream.Quality.Total!=1 || stream.Quality.MaxGap!=-1) throw new Exception("First audio send");
       if(stream.Quality.AudioDetails(true).Contains("Max UDP send time: \u2014")) throw new Exception("Missing UDP timing");
       SendAudio(stream,tx,data,Packet);
       if(stream.Quality.Total!=2 || stream.Quality.MaxGap<0) throw new Exception("Send gap missing");
       WaitForAudio(()=>TrayStatus()=="No recent packets","sender timeout");
       SendAudio(stream,tx,data,Packet);
       if(stream.Quality.MaxGap!=-1) throw new Exception("Send gap includes pause");
       if(TrayStatus()!="Sending") throw new Exception("sender recovery");
       stream.Quality.NewSession(null);
       if(!stream.Quality.AudioDetails(true).Contains("Max UDP send time: \u2014")) throw new Exception("Stale UDP timing");
    }
    }
    active=null;
    Console.WriteLine("PASS: sender waiting, UDP send, timeout and recovery");
 }
 static void WaitForAudio(Func<bool> condition,string step) {
    if(!SpinWait.SpinUntil(condition,5000)) throw new Exception(step+": "+failure);
 }
 static void TestRecovery(Config config) {
    using(var tx=new UdpClient())
    using(var channel=new SecureAudio(BridgeKey.Read(config.ProtectedKey),true)){
       tx.Connect("127.0.0.1",config.Port);
       var output=new StreamBuffer(20,channel);
       byte[] packet=new byte[Packet];
       for(int i=0;i<3;i++) {
          WaitForAudio(delegate {
             channel.Poll(tx);
             if(channel.Ready) output.Send(tx,packet,packet.Length);
             Thread.Sleep(25);
             return TrayStatus()=="Receiving";
          },"receive after restart");
          if(i==2) break;
          if(i==0) PowerChanged(null,new PowerModeChangedEventArgs(PowerModes.Resume));
          else NetworkChanged(null,EventArgs.Empty);
          WaitForAudio(()=>TrayStatus()=="Waiting for audio","clear stale state");
       }
    }
    StopAudio();
    quit=false; retrying=false;
    using(var occupied=new UdpClient(config.Port)) {
       worker=new Thread(delegate() {
          try { StreamAudio(config,null); }
          catch(Exception e) { failure=e.Message; }
       });
       worker.Start();
       WaitForAudio(()=>retrying,"retry socket error");
    }
    WaitForAudio(()=>!retrying && worker.IsAlive,"rebind UDP");
    Console.WriteLine("PASS: simulated resume, address change, UDP retry and rebind");
 }
 static void CheckRows(Settings form,Button add,Button remove,Button third,int count) {
    int rows=0;
    Button[] actions={add,remove,third};
    foreach(Control ctrl in form.Controls) {
       if(!ctrl.Visible) continue;
       if(ctrl is PictureBox && ((PictureBox)ctrl).Image!=null) rows++;
       for(int i=0;i<count;i++)
          if(ctrl.AccessibleName=="Port "+(i+1) && Math.Abs(ctrl.Top-actions[i].Top)>8)
             throw new Exception("Action on wrong row");
    }
    if(rows!=count || !add.Visible || add.Enabled!=(count<3) || remove.Visible!=(count>1) ||
       remove.Enabled!=(count==2) || third.Visible!=(count==3) || third.Enabled!=(count==3) ||
       add.Left!=remove.Left || add.Left!=third.Left)
       throw new Exception("Unexpected buttons for "+count+" ports");
    using(var bmp=new Bitmap(form.Width,form.Height)) {
       form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));
       bmp.Save(Path.Combine("artifacts","test-receiver-"+count+".png"));
    }
 }
 [STAThread]
 static void TestMultiSettings(Config c) {
    using(var icon=new Icon(@"assets\AudioBridge.ico",32,32))
    using(var form=new Settings(c,icon)) {
       form.Opacity=0; form.ShowInTaskbar=false; form.Show(); Application.DoEvents();
       Button add=null,remove=null,third=null,apply=null;
       RadioButton tx=null,rx=null;
       Control destination=null,buffer=null;
       foreach(Control ctrl in form.Controls) {
          if(ctrl.AccessibleName=="Add port") add=(Button)ctrl;
          if(ctrl.AccessibleName=="Remove port 2") remove=(Button)ctrl;
          if(ctrl.AccessibleName=="Remove port 3") third=(Button)ctrl;
          if(ctrl.Text=="Apply") apply=(Button)ctrl;
          if(ctrl.Text=="Sender") tx=(RadioButton)ctrl;
          if(ctrl.Text=="Receiver") rx=(RadioButton)ctrl;
          if(ctrl.Text=="Destination") destination=ctrl;
          if(ctrl.Text=="Buffer (ms)") buffer=ctrl;
       }
       int height=form.Height;
       CheckRows(form,add,remove,third,1);
       add.PerformClick(); CheckRows(form,add,remove,third,2);
       add.PerformClick(); CheckRows(form,add,remove,third,3);
       add.PerformClick(); remove.PerformClick(); CheckRows(form,add,remove,third,3);
       if(destination.Visible || !buffer.Visible || form.Height<=height) throw new Exception("Port layout");
       third.PerformClick(); CheckRows(form,add,remove,third,2);
       remove.PerformClick(); CheckRows(form,add,remove,third,1);
       if(form.Height!=height) throw new Exception("Port layout drift");
       add.PerformClick();
       tx.Checked=true;
       if(!destination.Visible || buffer.Visible || add.Visible || remove.Visible || third.Visible || form.Height!=height) throw new Exception("Sender layout");
       form.CheckSearchControls();
       foreach(Control ctrl in form.Controls) {
          if(ctrl.AccessibleName=="Destination") ctrl.Text="127.0.0.1";
          if(ctrl.AccessibleName=="Sender port") ctrl.Text="49195";
       }
       using(var bmp=new Bitmap(form.Width,form.Height)) {
          form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));
          bmp.Save(@"artifacts\sender-dev2.png");
       }
       apply.PerformClick();
       if(!active.Sender || active.Port!=49195 || Config.Load().Port2!=c.Port+1) throw new Exception("Sender with saved receivers");
       rx.Checked=true; apply.PerformClick();
       var saved=Config.Load();
       if(saved.Sender || saved.Port!=c.Port || saved.Port2!=c.Port+1 || saved.Port3!=0 ||
          saved.OtherPort!=49195 || receivers.Length!=2 || receivers[1].Number!=2) throw new Exception("Saved ports");
       var first=NextReceiver(null);
       var second=NextReceiver(first);
       if(first.SessionId!=Guid.Empty || second.SessionId==first.SessionId ||
          first.GroupId==Guid.Empty || first.GroupId==second.GroupId) throw new Exception("Mixer identity");
       if(first.Number!=1 || second.Number!=2 || NextReceiver(second)!=first) throw new Exception("Cycle");
       using(var popup=new StatisticsPopup(second)) {
          if(!popup.Diagnostics().Contains("Listening port: "+saved.Port2)) throw new Exception("Wrong copied port");
       }
       using(var busy=new UdpClient(49191)) {
          try { ApplyConfig(new Config {Port=c.Port,Port2=49191,ProtectedKey=c.ProtectedKey},false); throw new Exception("Busy accepted"); }
          catch(InvalidOperationException e) { if(!(e.InnerException is SocketException)) throw; }
          if(receivers.Length!=2 || receivers[1].Number!=2 || Config.Load().Port2!=c.Port+1) throw new Exception("Multi rollback");
       }
       add.PerformClick(); apply.PerformClick();
       if(receivers.Length!=3 || receivers[1].Port!=c.Port+1 || receivers[2].Port!=c.Port+2) throw new Exception("Restore slot 3");
       var three=active;
       var senderMode=new Config {Sender=true,Host="127.0.0.1"};
       if(form.RestartRequired || RemovedReceiver(null,three) || RemovedReceiver(saved,three) ||
          RemovedReceiver(three,senderMode) || RemovedReceiver(senderMode,c) ||
          RemovedReceiver(three,new Config {Port=5080,Port2=5081,Port3=5082}) ||
          !RemovedReceiver(three,saved) || !RemovedReceiver(three,c) || !RemovedReceiver(saved,c))
          throw new Exception("Restart policy");
       var originalSlots=receivers;
       using(var busy=new UdpClient(49195)) {
          try { ApplyConfig(new Config {Port=49194,Port2=49195,ProtectedKey=c.ProtectedKey},false); throw new Exception("Busy removal accepted"); }
          catch(InvalidOperationException e) { if(!(e.InnerException is SocketException)) throw; }
          using(new UdpClient(49194)) {}
          if(receivers!=originalSlots || Config.Load().Port3!=three.Port3) throw new Exception("Busy removal interrupted playback");
       }
       string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AudioBridge","settings.json");
       using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)) {
          try { ApplyConfig(c,false); throw new Exception("Locked settings replaced"); }
          catch(IOException) {}
       }
       if(active!=three || receivers!=originalSlots || Config.Load().Port3!=three.Port3)
          throw new Exception("Failed save must restore all receivers");
       if(!ApplyConfig(saved,false) || active!=three || receivers!=originalSlots || Config.Load().Port3!=0)
          throw new Exception("Removal started new receivers before restart");
       StopAudio();
       Console.WriteLine("PASS: restart only on receiver removal and rollback on locked settings");
       Console.WriteLine("PASS: fixed port actions 1-2-3-2-1, disabled buttons, persistence, cycling, copy and rollback");
    }
 }
 static int TestSettings() {
    try { return RunSettingsTests(); }
    catch(Exception ex) {
       Console.Error.WriteLine("Settings test failed: {0} (0x{1:X8})",ex.GetType().Name,ex.HResult);
       try { Console.Error.WriteLine(ex.Message); } catch { }
       Console.Error.WriteLine(ex.StackTrace);
       return 1;
    }
 }
 class TestResetDialog:ResetSettingsDialog {
    public TestResetDialog():base(null) { Opacity=0; ShowInTaskbar=false; }
    public void Escape() { ProcessDialogKey(Keys.Escape); }
 }
 static void TestReset() {
    string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AudioBridge");
    string path=Path.Combine(folder,"settings.json");
    Func<bool> unexpected=delegate { throw new Exception("Unexpected reset"); };
    if(Config.Load(unexpected)!=null) throw new Exception("First launch");
    Directory.CreateDirectory(folder);
    foreach(string invalid in new[]{"","null","{","[]","{}","{\"Sender\":false,\"Port\":0,\"BufferMs\":20}",
       "{\"Sender\":false,\"Port\":5000,\"BufferMs\":501}","{\"Sender\":true,\"Port\":5000,\"BufferMs\":20}"}) {
       File.WriteAllText(path,invalid);
       try { Config.Load(); throw new Exception("CLI accepted invalid settings"); } catch(InvalidDataException) {}
       try { Config.Load(()=>false); throw new Exception("Reset not cancelled"); } catch(OperationCanceledException) {}
       if(File.ReadAllText(path)!=invalid) throw new Exception("Cancel changed settings");
    }
    foreach(int action in new[]{0,1,2}) {
       using(var prompt=new TestResetDialog()) {
          prompt.Shown+=delegate {
             if(action==0) prompt.Close();
             else if(action==1) prompt.Escape();
             else ((Button)prompt.Controls[1]).PerformClick();
          };
          if((prompt.ShowDialog()==DialogResult.OK)!=(action==2)) throw new Exception("Reset dialog");
       }
    }
    if(Config.Load(()=>true)!=null || File.Exists(path)) throw new Exception("Reset failed");
    if(!(Config.Load()??new Config()).AutoBuffer) throw new Exception("Reset must restore Auto");
    File.WriteAllText(path,"{\"Sender\":false,\"Port\":5000,\"Port2\":0,\"Port3\":5002,\"BufferMs\":37}");
    var migrated=Config.Load(unexpected);
    if(migrated.Port2!=5002 || migrated.Port3!=0) throw new Exception("Legacy sparse port migration");
    File.WriteAllText(path,"{\"Sender\":false,\"Port\":5000,\"BufferMs\":37}");
    var legacy=Config.Load(unexpected);
    if(legacy.AutoBuffer || legacy.BufferMs!=37) throw new Exception("Legacy buffer changed");
    legacy.SaveKeyOnly();
    if(Config.Load().AutoBuffer || Config.Load().BufferMs!=37) throw new Exception("Fixed buffer persistence");
    legacy.AutoBuffer=true;
    legacy.SaveKeyOnly();
    var savedAuto=Config.Load(unexpected);
    if(!savedAuto.AutoBuffer || savedAuto.BufferMs!=37) throw new Exception("Auto persistence");
    var c=new Config {Sender=true,Host="example.org",Port=5999,ProtectedKey="invalid"};
    File.WriteAllText(path,"{");
    try { Config.Load(delegate { c.SaveKeyOnly(); return true; }); throw new Exception("Changed file deleted"); }
    catch(IOException) {}
    using(File.Open(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
       try { Config.Load(unexpected); throw new Exception("Lock ignored"); } catch(IOException) {}
    }
    var saved=Config.Load(unexpected);
    if(!saved.Sender || saved.Host!=c.Host || saved.Port!=5999 || BridgeKey.Read(saved.ProtectedKey)!=null)
       throw new Exception("Unreadable key lost settings");
    Console.WriteLine("PASS: first launch, corruption, reset, cancel, concurrent changes, locks and unreadable key");
 }
 static void TestTrayModePersistence() {
    foreach(bool auto in new[]{false,true}) {
       var rx=new Config {Port=5100,Port2=5101,Port3=5102,BufferMs=37,AutoBuffer=auto,OtherPort=5200};
       rx.SaveKeyOnly();
       var tx=new Config {Sender=true,Host="127.0.0.1",Port=5101,AutoBuffer=false};
       tx.RestoreOtherMode(Config.Load());
       tx.Validate();
       tx.SaveKeyOnly();
       var saved=Config.Load();
       if(saved.OtherPort!=5100 || saved.Port2!=5101 || saved.Port3!=5102 ||
          saved.AutoBuffer!=auto || saved.BufferMs!=37 || saved.Port!=5101)
          throw new Exception("CLI sender lost receiver settings");
       var next=new Config {Port=5300,Port2=5301};
       next.RestoreOtherMode(saved);
       next.Validate();
       next.SaveKeyOnly();
       saved=Config.Load();
       if(saved.Host!=tx.Host || saved.OtherPort!=5101 || saved.Port!=5300 || saved.Port2!=5301 || saved.Port3!=0)
          throw new Exception("CLI receiver lost sender settings");
       var same=new Config {Port=5400};
       same.RestoreOtherMode(saved);
       if(same.OtherPort!=5101 || same.Host!=tx.Host) throw new Exception("Repeated CLI receiver lost sender");
    }
    Console.WriteLine("PASS: CLI tray mode persistence, overlapping ports, Auto and fixed buffer");
 }
 static int RunSettingsTests() {
    Application.EnableVisualStyles();
    TestReset();
    TestTrayModePersistence();
    TestStatistics();
    TestSenderStatus();
    string key=BridgeKey.Generate();
    TestSharing(key);
    Config c=new Config {Port=49189,ProtectedKey=BridgeKey.Protect(key)};
    c.SaveKeyOnly();
    if(Convert.ToBase64String(BridgeKey.Read(Config.Load().ProtectedKey))!=key) throw new Exception("DPAPI");
    if(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AudioBridge","settings.json")).Contains(key)) throw new Exception("Plain key on disk");
    try {BridgeKey.Parse("invalid");throw new Exception("Bad key accepted");}catch(ArgumentException){}
    Console.WriteLine("PASS: DPAPI key roundtrip, storage and validation");
    int launches=0;
    System.Diagnostics.ProcessStartInfo browser=null;
    using(var icon=new Icon(@"assets\AudioBridge.ico",32,32))
    using(var form=new Settings(c,icon,delegate(System.Diagnostics.ProcessStartInfo request) { launches++; browser=request; })) {
       form.Opacity=0; form.ShowInTaskbar=false; form.Show(); Application.DoEvents();
       using(var bmp=new Bitmap(form.Width,form.Height)){
          form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));

          foreach(bool dark in new[]{true,false}) {
             form.ApplyTheme(dark,Color.FromArgb(0,103,192));
             form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));
             bmp.Save(Path.Combine("artifacts",dark?"dark.png":"light.png"));
          }
       }
       LinkLabel release=null;
       foreach(Control control in form.Controls) if(control is LinkLabel) release=(LinkLabel)control;
       if(launches!=0 || release==null || !release.TabStop ||
          release.Text.Substring(release.LinkArea.Start,release.LinkArea.Length)!=BuildInfo.Version+" \u2197")
          throw new Exception("Version link or unexpected browser launch");
       ((IButtonControl)release).PerformClick();
       if(launches!=1 || !browser.UseShellExecute || browser.FileName!="https://github.com/sato-mas/audio-bridge/releases/latest" ||
          browser.Arguments!="" || form.IsDisposed || !form.Visible) throw new Exception("Release link activation");
       Console.WriteLine("PASS: manual GitHub release link, no browser launched");
       CheckBox automatic=null;
       NumericUpDown manual=null;
       foreach(Control control in form.Controls) {
          if(control.Text=="Auto") automatic=(CheckBox)control;
          if(control is NumericUpDown && ((NumericUpDown)control).Maximum==500) manual=(NumericUpDown)control;
       }
       if(!automatic.Checked || !automatic.Enabled || manual.Enabled || manual.Value!=20)
          throw new Exception("New receivers must default to Auto");
       automatic.Checked=false;
       manual.Value=37; automatic.Checked=true;
       if(manual.Enabled || !automatic.Enabled) throw new Exception("Receiver Auto");
       automatic.Checked=false;
       if(!manual.Enabled || manual.Value!=37) throw new Exception("Lost manual buffer");
       foreach(Control control in form.Controls)
          if(control.Text=="Sender") ((RadioButton)control).Checked=true;
       if(automatic.Enabled) throw new Exception("Sender Auto enabled");
       foreach(Control control in form.Controls)
          if((control is TextBox && !control.Enabled)||(control is NumericUpDown && ((NumericUpDown)control).Maximum==500 && control.Enabled)) throw new Exception("mode");
    }
    try {
       using(var icon=new Icon(@"assets\AudioBridge.ico",32,32))
       using(var form=new Settings(new Config {Sender=true,Host="192.168.1.20",Port=6001,ProtectedKey=c.ProtectedKey},icon))
          form.TestAutoSearch();
       TestSettingsOwner(c);
       TestMultiSettings(c);
       ApplyConfig(c,false);
       if(Config.Load().Port!=49189) throw new Exception("load");
       TestRecovery(c);
       ApplyConfig(c,false);
       using(var occupied=new UdpClient(49190)) {
          try { ApplyConfig(new Config {Port=49190,ProtectedKey=c.ProtectedKey},false); throw new Exception("busy"); }
          catch(SocketException) { if(active!=c) throw new Exception("rollback"); }
       }
       ApplyConfig(new Config {ProtectedKey=c.ProtectedKey,Sender=true,Host="127.0.0.1",Port=49191},false);
       if(!Config.Load().Sender) throw new Exception("send");
       Console.WriteLine("PASS: settings, mode, save, reload, rollback and live switch");
    } finally { StopAudio(); }
    string name="AudioBridge.Test."+Guid.NewGuid();
    using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,name)) {
       try { StopForUninstall(name,100); throw new Exception("Missing timeout"); }
       catch(TimeoutException) { if(!signal.WaitOne(0)) throw new Exception("No stop signal"); }
    }
    StopForUninstall(name,1000);
    string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AudioBridge");
    string other=Path.Combine(folder,"keep.txt");
    File.WriteAllText(other,"keep");
    Config.RemoveUserSettings();
    if(Config.Load()!=null || !File.Exists(other)) throw new Exception("Unsafe cleanup");
    File.Delete(other);
    Config.RemoveUserSettings();
    Config.RemoveUserSettings();
    if(Directory.Exists(folder)) throw new Exception("Empty folder left");
    Console.WriteLine("PASS: stop timeout, settings cleanup and unrelated file preservation");
    return 0;
 }
}
