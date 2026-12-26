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
 static long lastPacket;
 static string TrayStatus() {
    if(active==null) return "Stopped";
    if(retrying) return "Reconnecting";
    long last=Interlocked.Read(ref lastPacket);
    if(last==0) return "Waiting for audio";
    if(Stopwatch.GetTimestamp()-last>=2*Stopwatch.Frequency) return "No recent packets";
    return active.Sender?"Sending":"Receiving";
 }
 static void StopAudio() {
    quit=true;
    if(worker!=null) worker.Join();
    worker=null;
    active=null;
 }
 static void StartAudio(Config config) {
    quit=false; retrying=false; failure=null;
    Interlocked.Exchange(ref lastPacket,0);
    id=config.DeviceId; delay=config.BufferMs;
    var socket=new UdpClient(config.Sender?0:config.Port);
    try {
       string host=config.Host;
       // Leave room for a five-digit port and the longest status in 63 characters.
       if(config.Sender && host.Length>16) host=host.Substring(0,13)+"...";
       title=config.Sender ? "AudioBridge  Send to "+host+":"+config.Port
                           : "AudioBridge  Receive on UDP "+config.Port;
       worker=new Thread(delegate() {
          try { StreamAudio(config,socket); }
          catch(Exception e) { failure=e.Message; }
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
    bool created;
    using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,QuitName+".ShowSettings",out created)) {
       if(!created) { show.Set(); return; }
       RunTrayWindow(initial,show);
    }
 }
 static void RunTrayWindow(Config initial,EventWaitHandle show) {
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
          if(dialog!=null) {
             if(dialog.WindowState==FormWindowState.Minimized) dialog.WindowState=FormWindowState.Normal;
             dialog.BringToFront();
             dialog.Activate();
             return;
          }
          try {
             using(dialog=new Settings(active??initial??new Config(),icon)) {
#if TRAY_TEST
                dialog.Opacity=0;
                dialog.Shown+=delegate { LogTray("Settings shown"); };
#endif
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
          string state=TrayStatus();
          status.Text=state;
          tray.Text=active==null?"AudioBridge  Stopped":title+" ("+state+")";
#if TRAY_TEST
          if(state!=previousState) { LogTray(tray.Text); previousState=state; }
          if(Environment.TickCount-startTick>10000) { exit.PerformClick(); return; }
#endif
          if(show.WaitOne(0)) edit();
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
 static string previousState;
 static void LogTray(string line) {
    System.IO.File.AppendAllText(System.IO.Path.ChangeExtension(Application.ExecutablePath,"log"),line+Environment.NewLine);
 }
 static int startTick=Environment.TickCount;
#endif
}
