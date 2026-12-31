using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

partial class Program {
 partial class Settings {
    public void SampleData(bool sending) {
       while(ipPanel.Controls.Count>0) ipPanel.Controls[0].Dispose();
       string ip=sending?"192.168.1.10":"192.168.1.20";
       ipPanel.Controls.Add(new AddressLabel {Text=ip+"  (Ethernet)",Bounds=new Rectangle(0,0,296,32)});
       ipPanel.Controls.Add(new CopyButton(ip) {Bounds=new Rectangle(300,0,32,32)});
       startup.Checked=false;
    }
 }
 public static void CaptureScreenshots() {
    Application.EnableVisualStyles();
    using(var icon=new Icon(@"assets\AudioBridge.ico",32,32))
    using(var backdrop=new Form {FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,
       StartPosition=FormStartPosition.CenterScreen,Size=new Size(600,670),TopMost=true,BackColor=Color.FromArgb(32,32,32)}) {
       backdrop.Show();
       string key=BridgeKey.Protect(BridgeKey.Generate());
       for(int n=0;n<=3;n++) {
          var config=new Config {Sender=n==0,Host="192.168.1.20",Port2=n>=2?5001:0,Port3=n>=3?5002:0,ProtectedKey=key};
          using(var f=new Settings(config,icon)) {
             f.SampleData(config.Sender);
             backdrop.BackColor=config.Sender?Color.White:Color.FromArgb(32,32,32);
             f.ShowInTaskbar=false; f.TopMost=true;
             f.Show(backdrop); f.Activate();
             // Keep the masked key free of the initial text selection.
             ((Control)f.AcceptButton).Focus();
             f.ApplyTheme(!config.Sender,Color.FromArgb(0,103,192));
             CaptureSettings.Save(f,config.Sender?"artifacts/sender-light.png":"artifacts/receiver-"+n+".png");
          }
       }
    }
 }
}

class CaptureSettings {
 [StructLayout(LayoutKind.Sequential)] struct Bounds { public int Left,Top,Right,Bottom; }
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out Bounds bounds,int size);
 [DllImport("dwmapi.dll")] static extern int DwmFlush();
 public static void Save(Form form,string path) {
    // DrawToBitmap omits the compositor's themed non-client frame.
    for(int i=0;i<32;i++){ Application.DoEvents(); Thread.Sleep(20); }
    DwmFlush();
    if(GetForegroundWindow()!=form.Handle) throw new Exception("Preview is not in front.");
    IntPtr old=SetThreadDpiAwarenessContext(new IntPtr(-4));
    try {
       Bounds b;
       if(DwmGetWindowAttribute(form.Handle,9,out b,16)!=0) throw new Exception("Missing extended frame bounds.");
       using(var bitmap=new Bitmap(b.Right-b.Left,b.Bottom-b.Top)) {
          using(var g=Graphics.FromImage(bitmap)) g.CopyFromScreen(b.Left,b.Top,0,0,bitmap.Size);
          if(GetForegroundWindow()!=form.Handle) throw new Exception("Preview lost focus.");
          bitmap.Save(path,ImageFormat.Png);
          Console.WriteLine(path+" "+bitmap.Size);
       }
    } finally { SetThreadDpiAwarenessContext(old); }
 }
 [STAThread] static int Main() {
    try { Program.CaptureScreenshots(); return 0; }
    catch(Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
 }
}
