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
 static long lastPacket,lastFailure;
 static volatile bool waitingForPeer;
 static AudioQuality quality;
 static string TrayStatus() {
    if(active==null) return "Stopped";
    if(retrying) return "Reconnecting";
    long last=Interlocked.Read(ref lastPacket);
    long failed=Interlocked.Read(ref lastFailure);
    if(failed>last && Stopwatch.GetTimestamp()-failed<2*Stopwatch.Frequency) return "Authentication failed";
    if(active.Sender && waitingForPeer) return "Waiting for receiver";
    if(last==0) return "Waiting for audio";
    if(Stopwatch.GetTimestamp()-last>=2*Stopwatch.Frequency) return "No recent packets";
    return active.Sender?"Sending":"Receiving";
 }
 static void StopAudio() {
    quit=true;
    if(worker!=null) worker.Join();
    worker=null;
    active=null;
    quality=null;
 }
 static void StartAudio(Config config) {
    if(BridgeKey.Read(config.ProtectedKey)==null) throw new InvalidOperationException(BridgeKey.Missing);
    waitingForPeer=config.Sender;
    Interlocked.Exchange(ref lastFailure,0);
    quit=false; retrying=false; failure=null;
    Interlocked.Exchange(ref lastPacket,0);
    id=config.DeviceId; delay=config.BufferMs;
    var socket=new UdpClient(config.Sender?0:config.Port);
    try {
       string host=config.Host;
       // Keep the endpoint readable within NotifyIcon's 63-character limit.
       if(config.Sender && host.Length>16) host=host.Substring(0,13)+"...";
       title=config.Sender ? "AudioBridge  TX "+host+":"+config.Port
                           : "AudioBridge  RX UDP "+config.Port;
       quality=new AudioQuality();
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
 class ResetSettingsDialog:Form {
    public ResetSettingsDialog(Icon icon) {
       Text="AudioBridge"; Icon=icon;
       Font=new Font("Segoe UI",10);
       FormBorderStyle=FormBorderStyle.FixedDialog;
       MaximizeBox=MinimizeBox=false;
       StartPosition=FormStartPosition.CenterScreen;
       AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
       ClientSize=new Size(410,156);
       Controls.Add(new Label {Text="The settings file is damaged or invalid.\n\nResetting will delete your settings and security key. Start with Windows will stay unchanged.",
                               Bounds=new Rectangle(18,14,374,92)});
       Controls.Add(new Button {Text="Reset Settings",DialogResult=DialogResult.OK,
                                Bounds=new Rectangle(252,108,140,34)});
    }
    protected override bool ProcessDialogKey(Keys key) {
       if(key!=Keys.Escape) return base.ProcessDialogKey(key);
       DialogResult=DialogResult.Cancel;
       return true;
    }
 }
 static void RunTrayWindow(Config initial,EventWaitHandle show) {
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    using(var stop=ListenForQuit())
    using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
    using(var menu=new ContextMenuStrip())
    using(var tray=new NotifyIcon())
    using(var sharing=new SharingNotifications())
    using(var timer=new System.Windows.Forms.Timer()) {
       var status=menu.Items.Add("Stopped");
       StatisticsPopup stats=null;
       Action showStatistics=delegate {
          if(stats!=null && !stats.IsDisposed) { stats.Activate(); return; }
          stats=new StatisticsPopup();
          stats.Show();
          stats.Activate();
       };
       status.Click+=delegate { showStatistics(); };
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
       MouseEventHandler trayClick=delegate(object sender,MouseEventArgs e) {
          if(e.Button==MouseButtons.Left) showStatistics();
       };
       tray.MouseClick+=trayClick;
       timer.Interval=250;
       timer.Tick+=delegate {
          if(stop.WaitOne(0)) { exit.PerformClick(); return; }
          if(failure!=null) {
             string error=failure; failure=null;
             initial=active; StopAudio();
             tray.ShowBalloonTip(5000,"AudioBridge",error,ToolTipIcon.Error);
          }
          string state=TrayStatus();
          if(quality!=null) quality.UpdateRate();
          sharing.Update(active);
          status.Text=state+"...";
          string detail=(state=="Sending" || state=="Receiving")?state+", Encrypted":state;
          tray.Text=active==null?"AudioBridge  Stopped":title+" ("+detail+")";
#if TRAY_TEST
          if(state!=previousState) { LogTray(tray.Text); previousState=state; }
          if(Environment.TickCount-startTick>10000) { exit.PerformClick(); return; }
#endif
          if(show.WaitOne(0)) edit();
       };
       try {
          try {
             initial=initial??Config.Load(delegate {
                using(var prompt=new ResetSettingsDialog(icon)) return prompt.ShowDialog()==DialogResult.OK;
             });
          } catch(OperationCanceledException) { return; }
          catch(Exception e) {
             MessageBox.Show(e.Message,"AudioBridge",MessageBoxButtons.OK,MessageBoxIcon.Error);
             return;
          }
          tray.Visible=true;
#if TRAY_TEST
          trayClick(tray,new MouseEventArgs(MouseButtons.Right,1,0,0,0));
          if(stats==null && tray.ContextMenuStrip==menu) {
             trayClick(tray,new MouseEventArgs(MouseButtons.Left,1,0,0,0));
             if(stats!=null && stats.Visible && !stats.ShowInTaskbar && !menu.Visible)
                LogTray("Left click opened statistics without tray menu or taskbar button");
             if(stats!=null) stats.Close();
          }
#endif
          try {
             if(initial!=null && BridgeKey.Read(initial.ProtectedKey)!=null) StartAudio(initial);
          } catch(Exception e) { MessageBox.Show(e.Message,"AudioBridge"); }
          timer.Start();
#if TRAY_TEST
          startTick=Environment.TickCount;
#endif
          if(active==null) edit();
          if(active!=null && !stop.WaitOne(0)) Application.Run();
       } finally {
          if(stats!=null) stats.Dispose();
          tray.Visible=false; StopAudio();
       }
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
