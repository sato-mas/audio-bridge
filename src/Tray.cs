using System;
using System.Diagnostics;
using System.Drawing;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;

partial class Program {
 static Thread worker;
 static Config active;
 static volatile string failure;
 static string title;
 static void StopAudio() {
    quit=true;
    if(worker!=null) worker.Join();
    worker=null;
    active=null;
 }
 static void StartAudio(Config config) {
    quit=false; retrying=false; failure=null;
    id=config.DeviceId; delay=config.BufferMs;
    var socket=new UdpClient(config.Sender?0:config.Port);
    try {
       if(config.Sender) socket.Connect(config.Host,config.Port);
       title=config.Sender ? "AudioBridge  Send to "+socket.Client.RemoteEndPoint
                           : "AudioBridge  Receive on UDP "+config.Port;
       worker=new Thread(delegate() {
          using(socket) {
             try { devices=(Devices)new Enumerator(); StreamAudio(config.Sender,socket); }
             catch(Exception e) { failure=e.Message; }
          }
       });
       worker.SetApartmentState(ApartmentState.MTA);
       worker.Start();
       active=config;
    } catch { socket.Dispose(); worker=null; throw; }
 }
 static void ApplyConfig(Config next,bool startup) {
    Config previous=active;
    StopAudio();
    try {
       StartAudio(next);
       next.Save(startup);
    } catch {
       StopAudio();
       if(previous!=null) StartAudio(previous);
       throw;
    }
 }
 static void RunTray(Config initial) {
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    using(var stop=ListenForQuit())
    using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
    using(var menu=new ContextMenuStrip())
    using(var tray=new NotifyIcon())
    using(var timer=new System.Windows.Forms.Timer()) {
       var status=menu.Items.Add("Stopped");
       status.Enabled=false;
       Settings dialog=null;
       Action edit=delegate {
          if(dialog!=null) { dialog.Activate(); return; }
          try {
             using(dialog=new Settings(active??initial??new Config(),icon)) {
                dialog.ShowDialog();
             }
          } catch(Exception e) { MessageBox.Show(e.Message,"AudioBridge"); }
          finally { dialog=null; }
       };
       menu.Items.Add("Settings...",null,delegate { edit(); });
       menu.Items.Add(new ToolStripSeparator());
       var exit=menu.Items.Add("Exit",null,delegate {
          if(dialog!=null) dialog.Close();
          Application.ExitThread();
       });
       tray.Icon=icon;
       tray.Text="AudioBridge";
       tray.ContextMenuStrip=menu;
       tray.Visible=true;
       timer.Interval=250;
       timer.Tick+=delegate {
          if(stop.WaitOne(0)) { exit.PerformClick(); return; }
          if(failure!=null) {
             string error=failure; failure=null;
             initial=active; StopAudio();
             tray.ShowBalloonTip(5000,"AudioBridge",error,ToolTipIcon.Error);
          }
          status.Text=active==null?"Stopped":retrying?"Reconnecting":"Running";
          tray.Text=active==null?"AudioBridge  Stopped":title+(retrying?" (Reconnecting)":"");
#if TRAY_TEST
          if(Environment.TickCount-startTick>2500) exit.PerformClick();
#endif
       };
       try {
          try {
             initial=initial??Config.Load();
             if(initial!=null) StartAudio(initial);
          } catch(Exception e) { MessageBox.Show(e.Message,"AudioBridge"); }
          timer.Start();
#if TRAY_TEST
          startTick=Environment.TickCount;
#endif
          if(active==null) edit();
          if(active!=null && !stop.WaitOne(0)) Application.Run();
       } finally { tray.Visible=false; StopAudio(); }
    }
 }
#if TRAY_TEST
 static int startTick=Environment.TickCount;
#endif
}
