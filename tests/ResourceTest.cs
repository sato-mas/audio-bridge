using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

class ResourceTest {
 [STAThread] static int Main() {
    try { Program.Stress(); return 0; }
    catch(Exception e) { Console.Error.WriteLine(e); return 1; }
 }
}
partial class Program {
 static class Clipboard {
    public static int Copies;
    public static void SetText(string text) {
       if(text.Contains("Network type:") || text.Contains("Local networks:")) Copies++;
    }
 }
 partial class Settings {
    protected override bool ShowWithoutActivation { get { return true; } }
 }
 [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process,int flag);
 static readonly Stopwatch elapsed=Stopwatch.StartNew();
 static StreamWriter measurements;
 static void Pump(int ms) {
    long end=elapsed.ElapsedMilliseconds+ms;
    do { Application.DoEvents(); Thread.Sleep(5); } while(elapsed.ElapsedMilliseconds<end);
 }
 static void Sample(string phase,int n,bool collect) {
    if(collect) {
       GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Pump(60);
    }
    using(var p=Process.GetCurrentProcess()) {
       IntPtr h=p.Handle;
       measurements.WriteLine("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11}",phase,n,collect,
          elapsed.ElapsedMilliseconds,p.PrivateMemorySize64,p.WorkingSet64,GC.GetTotalMemory(false),
          p.HandleCount,p.Threads.Count,GetGuiResources(h,0),GetGuiResources(h,1),Application.OpenForms.Count);
       measurements.Flush();
    }
 }
 static void Series(string phase,int count,Action action) {
    Sample(phase,0,true);
    for(int i=1;i<=count;i++) {
       action();
       if(failure!=null || Application.OpenForms.Count!=0) throw new Exception(phase+" failed: "+failure);
       if(i%10==0) { Sample(phase,i,false); Sample(phase,i,true); }
    }
    Console.WriteLine("PASS: "+phase+" x "+count);
 }
 static void ShowHidden(Form f) {
    f.Opacity=0; f.ShowInTaskbar=false; f.Show(); Pump(10);
 }
 static void WaitForAudio() {
    long start=elapsed.ElapsedMilliseconds;
    while(quality.Mmcss=="Inactive" || retrying || elapsed.ElapsedMilliseconds-start<125) {
       if(failure!=null || elapsed.ElapsedMilliseconds-start>4000) throw new Exception("Worker did not start: "+failure);
       Pump(10);
    }
    if(!worker.IsAlive || failure!=null) throw new Exception("Worker exited");
 }
 static void ApplySettings(Icon icon,bool change,int port) {
    var prior=active;
    using(var f=new Settings(prior,icon)) {
       ShowHidden(f);
       Button apply=null;
       foreach(Control ctrl in f.Controls) {
          if(ctrl.AccessibleName=="Sender port") ctrl.Text=port.ToString();
          var number=ctrl as NumericUpDown;
          if(number!=null && number.Maximum==65535) number.Value=port;
          if(change && ctrl is RadioButton && ctrl.Text==(prior.Sender?"Receiver":"Sender"))
             ((RadioButton)ctrl).Checked=true;
          if(ctrl.Text=="Apply") apply=(Button)ctrl;
       }
       apply.PerformClick();
       if(prior==active || active.Port!=port || active.Sender!=(prior.Sender^change) || Config.Load().Sender!=active.Sender)
          throw new Exception("Mode or Apply did not take effect");
       WaitForAudio();
       if(quality.SocketErrors!=0 || (active.Sender && quality.ControlSent==0))
          throw new Exception("Unexpected UDP state");
       f.Close();
    }
    Pump(10);
 }
 public static void Stress() {
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    string root=AppDomain.CurrentDomain.BaseDirectory;
    using(measurements=new StreamWriter(Path.Combine(root,"resources.csv")))
    using(var icon=new Icon(@"assets\AudioBridge.ico",32,32))
    using(var sink=new UdpClient(new IPEndPoint(IPAddress.Loopback,0))) {
       // Absorb sender hello packets without authenticating or forwarding audio.
       int destination=((IPEndPoint)sink.Client.LocalEndPoint).Port;
       measurements.WriteLine("Phase,Iterations,Collected,ElapsedMs,PrivateBytes,WorkingSetBytes,ManagedBytes,Handles,Threads,GDI,USER,Forms");
       int port;
       using(var tmp=new UdpClient(new IPEndPoint(IPAddress.Loopback,0))) port=((IPEndPoint)tmp.Client.LocalEndPoint).Port;
       var cfg=new Config {Port=port,Host="127.0.0.1",ProtectedKey=BridgeKey.Protect(BridgeKey.Generate())};
       try {
          ApplyConfig(cfg,false); WaitForAudio();
          Series("Settings",100,delegate {
             using(var f=new Settings(active,icon)) { ShowHidden(f); f.Close(); }
             Pump(10);
          });
          Series("Statistics",100,delegate {
             using(var f=new StatisticsPopup()) { ShowHidden(f); f.Close(); }
             Pump(10);
          });
          Series("Copy",100,delegate {
             using(var f=new StatisticsPopup()) {
                ShowHidden(f);
                int before=Clipboard.Copies;
                ((Button)f.Controls[0]).PerformClick();
                long deadline=elapsed.ElapsedMilliseconds+3000;
                while(!f.IsDisposed && elapsed.ElapsedMilliseconds<deadline) Pump(10);
                if(!f.IsDisposed || Clipboard.Copies!=before+1) throw new Exception("Copy or auto-close failed");
             }
          });
          Series("Switch",50,delegate { ApplySettings(icon,true,active.Sender?port:destination); });
          Series("Apply",50,delegate { ApplySettings(icon,false,port); });
          Pump(5000); Sample("Idle",0,true);
       } finally { StopAudio(); }
       Pump(3000); Sample("Stopped",0,true);
    }
 }
}
