using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
partial class Program {
 [STAThread]
 static int TestSettings() {
    Application.EnableVisualStyles();
    Config c=new Config {Port=49189};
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
       using(var occupied=new UdpClient(49190)) {
          try { ApplyConfig(new Config {Port=49190},false); throw new Exception("busy"); }
          catch(SocketException) { if(active!=c) throw new Exception("rollback"); }
       }
       ApplyConfig(new Config {Sender=true,Host="127.0.0.1",Port=49191},false);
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
