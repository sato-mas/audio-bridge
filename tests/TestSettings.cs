using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using Microsoft.Win32;
partial class Program {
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
       var stream=new StreamBuffer(20,sender);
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
       WaitForAudio(()=>TrayStatus()=="No recent packets","sender timeout");
       SendAudio(stream,tx,data,Packet);
       if(TrayStatus()!="Sending") throw new Exception("sender recovery");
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
 [STAThread]
 static int TestSettings() {
    try { return RunSettingsTests(); }
    catch(Exception ex) {
       Console.Error.WriteLine("Settings test failed: {0} (0x{1:X8})",ex.GetType().Name,ex.HResult);
       try { Console.Error.WriteLine(ex.Message); } catch { }
       Console.Error.WriteLine(ex.StackTrace);
       return 1;
    }
 }
 static int RunSettingsTests() {
    Application.EnableVisualStyles();
    TestSenderStatus();
    string key=BridgeKey.Generate();
    TestSharing(key);
    Config c=new Config {Port=49189,ProtectedKey=BridgeKey.Protect(key)};
    c.SaveKeyOnly();
    if(Convert.ToBase64String(BridgeKey.Read(Config.Load().ProtectedKey))!=key) throw new Exception("DPAPI");
    if(File.ReadAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AudioBridge","settings.json")).Contains(key)) throw new Exception("Plain key on disk");
    try {BridgeKey.Parse("invalid");throw new Exception("Bad key accepted");}catch(ArgumentException){}
    Console.WriteLine("PASS: DPAPI key roundtrip, storage and validation");
    using(var icon=new Icon(@"assets\AudioBridge.ico",32,32))
    using(var form=new Settings(c,icon)) {
       form.Opacity=0; form.ShowInTaskbar=false; form.Show(); Application.DoEvents();
       using(var bmp=new Bitmap(form.Width,form.Height)){
          form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));

          foreach(bool dark in new[]{true,false}) {
             form.ApplyTheme(dark,Color.FromArgb(0,103,192));
             form.DrawToBitmap(bmp,new Rectangle(0,0,form.Width,form.Height));
             bmp.Save(Path.Combine("artifacts",dark?"dark.png":"light.png"));
          }
       }
       foreach(Control control in form.Controls)
          if(control.Text=="Sender") ((RadioButton)control).Checked=true;
       foreach(Control control in form.Controls)
          if((control is TextBox && !control.Enabled)||(control is NumericUpDown && ((NumericUpDown)control).Maximum==500 && control.Enabled)) throw new Exception("mode");
    }
    try {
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
