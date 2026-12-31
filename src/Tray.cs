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
 static ReceiverSlot[] receivers;
 static string TrayStatus(ReceiverSlot slot=null) {
    if(active==null) return "Stopped";
    if(slot==null?retrying:slot.Retrying) return "Reconnecting";
    long last=slot==null?Interlocked.Read(ref lastPacket):Interlocked.Read(ref slot.LastPacket);
    long failed=slot==null?Interlocked.Read(ref lastFailure):Interlocked.Read(ref slot.LastFailure);
    if(failed>last && Stopwatch.GetTimestamp()-failed<2*Stopwatch.Frequency) return "Authentication failed";
    if(active.Sender && waitingForPeer) return "Waiting for receiver";
    if(last==0) return "Waiting for audio";
    if(Stopwatch.GetTimestamp()-last>=2*Stopwatch.Frequency) return "No recent packets";
    return active.Sender?"Sending":"Receiving";
 }
 static void StopAudio() {
    quit=true;
    if(worker!=null) worker.Join();
    if(receivers!=null) { StopReceivers(receivers); receivers=null; }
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
    if(config.MultipleReceivers()) {
       receivers=StartReceivers(config,true);
       active=config;
       return;
    }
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
 static bool ApplyConfig(Config next,bool startup) {
    Config previous=active;
    bool restart=RemovedReceiver(previous,next);
    next.Validate();
    if(restart) {
       // Keep the current receivers running until exit. Probe only new ports,
       // holding them through the save without creating any WASAPI sessions.
       if(BridgeKey.Read(next.ProtectedKey)==null) throw new InvalidOperationException(BridgeKey.Missing);
       var probes=new System.Collections.Generic.List<UdpClient>();
       try {
          foreach(int port in new[]{next.Port,next.Port2}) {
             if(port==0 || port==previous.Port || port==previous.Port2 || port==previous.Port3) continue;
             try { probes.Add(new UdpClient(port)); }
             catch(SocketException e) { throw new InvalidOperationException("Cannot bind UDP "+port+": "+e.Message,e); }
          }
          next.Save(startup);
          return true;
       } finally { foreach(var probe in probes) probe.Dispose(); }
    }
    StopAudio();
    try {
       StartAudio(next);
       next.Save(startup);
       return false;
    } catch {
       StopAudio();
       if(previous!=null) StartAudio(previous);
       throw;
    }
 }
 static bool RemovedReceiver(Config previous,Config next) {
    return previous!=null && !previous.Sender && !next.Sender &&
       ((previous.Port2!=0 && next.Port2==0) || (previous.Port3!=0 && next.Port3==0));
 }
 const string ReopenVariable="AUDIOBRIDGE_REOPEN_SETTINGS";
 static void RunTray(Config initial) {
    bool created;
    bool? restart;
    using(var stop=ListenForQuit()) {
       using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,QuitName+".ShowSettings",out created)) {
          if(!created) { show.Set(); return; }
          if(Environment.GetEnvironmentVariable(ReopenVariable)=="1") {
             Environment.SetEnvironmentVariable(ReopenVariable,null);
             show.Set();
          }
          restart=RunTrayWindow(initial,show,stop);
       }
       // Release the audio workers and singleton before launching the replacement.
       // Do not replay --tray arguments: the saved port list supersedes them.
       if(restart.HasValue && !stop.WaitOne(0)) {
          var start=new ProcessStartInfo(Application.ExecutablePath) {UseShellExecute=false};
          if(restart.Value) start.EnvironmentVariables[ReopenVariable]="1";
          try { using(Process.Start(start)) {} }
          catch(Exception ex) {
             MessageBox.Show("Settings saved. Please start AudioBridge again.\n\n"+ex.Message,
                             "AudioBridge",MessageBoxButtons.OK,MessageBoxIcon.Warning);
          }
       }
    }
 }
 [System.Runtime.InteropServices.DllImport("shell32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
 static extern uint ExtractIconEx(string file,int index,IntPtr[] large,IntPtr[] small,uint count);
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool DestroyIcon(IntPtr handle);
 static Bitmap PortIcon(int number) {
    var handles=new IntPtr[1];
    ExtractIconEx(Application.ExecutablePath,number,handles,null,1);
    if(handles[0]==IntPtr.Zero) return null;
    try { using(var icon=Icon.FromHandle(handles[0])) return icon.ToBitmap(); }
    finally { DestroyIcon(handles[0]); }
 }
 static ReceiverSlot NextReceiver(ReceiverSlot previous) {
    if(receivers==null) return null;
    int index=Array.IndexOf(receivers,previous);
    return receivers[(index+1)%receivers.Length];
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
 static void ShowSettings(Settings dialog,bool externalLaunch) {
    if(externalLaunch) {
       // A second launch can leave Explorer in front of the resident process.
       dialog.TopMost=true;
       dialog.Shown+=delegate { dialog.TopMost=false; };
    }
    // A parameterless ShowDialog can pick the five-second sharing popup as
    // its native owner. Pass a zero handle so disposing it cannot close Settings.
    dialog.ShowDialog(new NativeWindow());
 }
 // null = ordinary exit, true = restart after Apply, false = restart after OK.
 static bool? RunTrayWindow(Config initial,EventWaitHandle show,EventWaitHandle stop) {
    bool? restart=null;
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    using(var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
    using(var menu=new ContextMenuStrip())
    using(var tray=new NotifyIcon())
    using(var sharing=new SharingNotifications())
    using(var timer=new System.Windows.Forms.Timer()) {
       var status=menu.Items.Add("Stopped");
       StatisticsPopup stats=null;
       ReceiverSlot selected=null;
       Action<ReceiverSlot> showStatistics=delegate(ReceiverSlot slot) {
          selected=slot;
          if(stats!=null && !stats.IsDisposed) stats.Close();
          stats=new StatisticsPopup(slot);
          stats.Show();
          stats.Activate();
       };
       status.Click+=delegate { showStatistics(null); };
       var ports=new ToolStripMenuItem[3];
       for(int i=0;i<ports.Length;i++) {
          var item=new ToolStripMenuItem {Available=false,Image=PortIcon(i+1)};
          item.Click+=delegate {
             var slot=item.Tag as ReceiverSlot;
             if(receivers!=null && Array.IndexOf(receivers,slot)>=0) showStatistics(slot);
          };
          ports[i]=item;
          menu.Items.Add(item);
       }
       var separator=new ToolStripSeparator {Available=false};
       menu.Items.Add(separator);
       Action updateMenu=delegate {
          status.Available=receivers==null;
          separator.Available=receivers!=null;
          foreach(var item in ports) { item.Available=false; item.Tag=null; }
          if(receivers!=null) foreach(var slot in receivers) {
             var item=ports[slot.Number-1];
             item.Tag=slot;
             item.Text="UDP "+slot.Port+"    "+TrayStatus(slot)+"...";
             item.Available=true;
          }
       };
       menu.Opening+=delegate { updateMenu(); };
       Settings dialog=null;
       Action<bool> edit=delegate(bool externalLaunch) {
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
                TestRestartDialog(dialog);
#endif
                sharing.ShowSettings(dialog,externalLaunch);
                if(dialog.RestartRequired) {
                   restart=dialog.ReopenSettings;
                   Application.ExitThread();
                }
             }
          } catch(Exception e) { MessageBox.Show(e.Message,"AudioBridge"); }
          finally { dialog=null; }
       };
       menu.Items.Add("Settings...",null,delegate { edit(false); });
       menu.Items.Add(new ToolStripSeparator());
       var exit=menu.Items.Add("Exit",null,delegate {
          if(dialog!=null) dialog.Close();
          Application.ExitThread();
       });
       tray.Icon=icon;
       tray.Text="AudioBridge";
       tray.ContextMenuStrip=menu;
       MouseEventHandler trayClick=delegate(object sender,MouseEventArgs e) {
          if(e.Button==MouseButtons.Left) showStatistics(NextReceiver(selected));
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
          if(receivers==null) tray.Text=active==null?"AudioBridge  Stopped":title+" ("+detail+")";
          else {
             int count=0;
             foreach(var slot in receivers) {
                slot.Quality.UpdateRate();
                string current=TrayStatus(slot);
                if(current=="Receiving") count++;
                if(menu.Visible) ports[slot.Number-1].Text="UDP "+slot.Port+"    "+current+"...";
             }
             tray.Text="AudioBridge  RX ("+count+"/"+receivers.Length+" Receiving, Encrypted)";
          }
#if TRAY_TEST
          if(receivers!=null) state=tray.Text;
          if(state!=previousState) { LogTray(tray.Text); previousState=state; }
          if(Environment.TickCount-startTick>10000) { exit.PerformClick(); return; }
#endif
          if(show.WaitOne(0)) edit(true);
       };
       try {
          try {
             initial=initial??Config.Load(delegate {
                using(var prompt=new ResetSettingsDialog(icon)) return prompt.ShowDialog()==DialogResult.OK;
             });
          } catch(OperationCanceledException) { return null; }
          catch(Exception e) {
             MessageBox.Show(e.Message,"AudioBridge",MessageBoxButtons.OK,MessageBoxIcon.Error);
             return null;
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
          TestRestartStartup(show);
          if(receivers!=null) {
             updateMenu();
             if(status.Available || !separator.Available) throw new Exception("Wrong multi-port menu");
             for(int i=0;i<=receivers.Length;i++) {
                trayClick(tray,new MouseEventArgs(MouseButtons.Left,1,0,0,0));
                var slot=receivers[i%receivers.Length];
                if(selected!=slot || !stats.Diagnostics().Contains("Listening port: "+slot.Port))
                   throw new Exception("Wrong left-click target");
             }
             foreach(var slot in receivers) {
                var item=ports[slot.Number-1];
                if(!item.Available || !item.Text.Contains("UDP "+slot.Port)) throw new Exception("Missing port");
                item.PerformClick();
                if(selected!=slot || !stats.Diagnostics().Contains("Listening port: "+slot.Port))
                   throw new Exception("Wrong menu target");
             }
             stats.Close();
             LogTray("Multi-port tray cycle and direct selection passed");
          }
#endif
          if(active==null) edit(false);
          if(active!=null && !restart.HasValue && !stop.WaitOne(0)) Application.Run();
       } finally {
          if(stats!=null) stats.Dispose();
          foreach(var item in ports) if(item.Image!=null) item.Image.Dispose();
          tray.Visible=false; StopAudio();
       }
    }
    return restart;
 }
#if TRAY_TEST
 static string previousState;
 static void LogTray(string line) {
    System.IO.File.AppendAllText(System.IO.Path.ChangeExtension(Application.ExecutablePath,"log"),line+Environment.NewLine);
 }
 static int startTick=Environment.TickCount;
#endif
}
