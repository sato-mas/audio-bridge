using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class Config {
 public bool Sender;
 public bool AutoBuffer=true;
 public int Port=5000, BufferMs=20;
 public string Host,DeviceId,ProtectedKey;
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
#if TEST_PROFILE
 static readonly string FileName=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AudioBridge","settings.json");
#else
 static readonly string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AudioBridge","settings.json");
#endif
 public static bool Startup {
    get { return Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,"AudioBridge",null)!=null; }
 }
 public void Validate() {
    if(Port<1 || Port>65535 || BufferMs<5 || BufferMs>500)
       throw new ArgumentException("Port must be 1-65535 and buffer must be 5-500 ms.");
    if(Sender && (string.IsNullOrWhiteSpace(Host) || Uri.CheckHostName(Host)==UriHostNameType.Unknown || Uri.CheckHostName(Host)==UriHostNameType.IPv6))
       throw new ArgumentException("Enter an IPv4 address or host name for Destination.");
 }
 static string ReadSettings() {
    for(int attempt=0;;attempt++) {
       try { return File.ReadAllText(FileName); }
       catch(FileNotFoundException) { return null; }
       catch(DirectoryNotFoundException) { return null; }
       catch(IOException ex) {
          int code=ex.HResult & 0xffff;
          if(attempt>=5 || (code!=32 && code!=33)) throw;
          System.Threading.Thread.Sleep(50*(attempt+1));
       }
    }
 }
 static Config ParseSettings(string text) {
    var json=new JavaScriptSerializer();
    var fields=json.DeserializeObject(text) as System.Collections.Generic.Dictionary<string,object>;
    if(fields==null || !fields.ContainsKey("Sender") || !(fields["Sender"] is bool)
       || !fields.ContainsKey("Port") || !(fields["Port"] is int)
       || !fields.ContainsKey("BufferMs") || !(fields["BufferMs"] is int)
       || (fields.ContainsKey("AutoBuffer") && !(fields["AutoBuffer"] is bool)))
       throw new ArgumentException();
    foreach(string name in new[]{"Host","DeviceId","ProtectedKey"})
       if(fields.ContainsKey(name) && fields[name]!=null && !(fields[name] is string))
          throw new ArgumentException();
    var c=json.ConvertToType<Config>(fields);
    // Pre-1.6 settings always used the saved fixed buffer.
    if(!fields.ContainsKey("AutoBuffer")) c.AutoBuffer=false;
    c.Validate();
    return c;
 }
 public static Config Load(Func<bool> confirmReset=null) {
    string text=ReadSettings();
    if(text==null) return null;
    try { return ParseSettings(text); }
    catch(Exception ex) {
       if(!(ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is OverflowException)) throw;
       if(confirmReset==null) throw new InvalidDataException("Invalid settings. Open AudioBridge without arguments to reset settings.");
       if(!confirmReset()) throw new OperationCanceledException();
       if(ReadSettings()!=text) throw new IOException("Settings changed. Restart AudioBridge to load them.");
       File.Delete(FileName);
       return null;
    }
 }
 public void SaveKeyOnly() { Persist(null); }
 public void Save(bool startup) { Persist(startup); }
 static void CommitFile(string temp) {
    if(!File.Exists(FileName)) { File.Move(temp,FileName); return; }
    for(int attempt=0;;attempt++) {
       try { File.Replace(temp,FileName,null); return; }
       catch(IOException ex) {
          // A newly written settings file may still be held by a file scanner.
          int code=ex.HResult & 0xffff;
          if(attempt>=5 || (code!=32 && code!=33 && code!=1175) || !File.Exists(temp)) throw;
          System.Threading.Thread.Sleep(50*(attempt+1));
       }
    }
 }
 void Persist(bool? startup) {
    Directory.CreateDirectory(Path.GetDirectoryName(FileName));
    string temp=FileName+"."+Guid.NewGuid()+".tmp";
    try {
       File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this));
       if(!startup.HasValue){
          CommitFile(temp);
          return;
       }
       using(var key=Registry.CurrentUser.CreateSubKey(RunKey)) {
          string old=key.GetValue("AudioBridge") as string;
          string value=startup.Value?"\""+Application.ExecutablePath+"\"":null;
          if(old!=value) SetRun(key,value);
          try {
             CommitFile(temp);
          } catch { if(old!=value) SetRun(key,old); throw; }
       }
    } finally { if(File.Exists(temp)) File.Delete(temp); }
 }
 static void SetRun(RegistryKey key,string value) {
    if(value==null) key.DeleteValue("AudioBridge",false);
    else key.SetValue("AudioBridge",value);
 }
 internal static void RemoveUserSettings() {
    using(var key=Registry.CurrentUser.OpenSubKey(RunKey,true)) {
       if(key!=null) SetRun(key,null);
    }
    string folder=Path.GetDirectoryName(FileName);
    if(!Directory.Exists(folder)) return;
    File.Delete(FileName);
    if(Directory.GetFileSystemEntries(folder).Length==0) Directory.Delete(folder);
 }
}

partial class Program {
 class CopyButton:Button {
    readonly Timer reset=new Timer {Interval=1500};
    bool copied;
    public CopyButton(string ip):this(()=>ip,"Copy IP address "+ip) {}
    public CopyButton(Func<string> read,string name,Action onCopied=null) {
       AccessibleName=name;
       FlatStyle=FlatStyle.Flat;
       FlatAppearance.BorderSize=0;
       FlatAppearance.MouseOverBackColor=Color.FromArgb(230,235,240);
       reset.Tick+=delegate { reset.Stop(); copied=false; Invalidate(); };
       Click+=delegate {
          try {
             Clipboard.SetText(read());
             copied=true; Invalidate(); reset.Stop(); reset.Start();
             if(onCopied!=null) onCopied();
          } catch(Exception e) { MessageBox.Show(e.Message,name); }
       };
    }
    protected override void Dispose(bool disposing) {
       if(disposing) reset.Dispose();
       base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e) {
       base.OnPaint(e);
       var g=e.Graphics;
       g.SmoothingMode=SmoothingMode.AntiAlias;
       g.ScaleTransform(Width/32f,Height/32f);
       using(var pen=new Pen(copied?(BackColor.GetBrightness()<0.5?Color.LightGreen:Color.SeaGreen):ForeColor,1.7f)) {
          pen.LineJoin=LineJoin.Round;
          if(copied) g.DrawLines(pen,new Point[]{new Point(8,16),new Point(14,22),new Point(24,10)});
          else {
             g.DrawLines(pen,new Point[]{new Point(10,19),new Point(8,19),new Point(8,7),new Point(19,7),new Point(19,10)});
             g.DrawRectangle(pen,12,11,11,13);
          }
       }
    }
 }
 class KeyButton:Button {
    readonly bool generate;
    public KeyButton(bool create){
       generate=create; FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
       AccessibleName=create?"Generate security key":"Show security key";
    }
    protected override void OnPaint(PaintEventArgs e){
       base.OnPaint(e);
       var g=e.Graphics;
       g.SmoothingMode=SmoothingMode.AntiAlias;
       g.ScaleTransform(Width/32f,Height/32f);
       using(var p=new Pen(ForeColor,1.8f)){
          if(generate){
             g.DrawArc(p,7,7,18,18,0,325);
             g.DrawLines(p,new[]{new Point(17,11),new Point(24,11),new Point(24,4)});
          }else{
             g.DrawBezier(p,5,16,11,6,21,6,27,16);
             g.DrawBezier(p,5,16,11,26,21,26,27,16);
             g.DrawEllipse(p,13,13,6,6);
          }
       }
    }
 }
 partial class Settings:Form {
    readonly ToolTip tips=new ToolTip {AutoPopDelay=10000};
    readonly ComboBox device=new DeviceBox {DropDownStyle=ComboBoxStyle.DropDownList};
    readonly RadioButton sender=new RadioButton {Text="Sender"};
    readonly RadioButton receiver=new RadioButton {Text="Receiver"};
    readonly TextBox securityKey=new TextBox {UseSystemPasswordChar=true,AccessibleName="Security Key"};
    readonly TextBox destination=new TextBox();
    readonly NumericUpDown port=new NumericUpDown {Minimum=1,Maximum=65535};
    readonly NumericUpDown buffer=new NumericUpDown {Minimum=5,Maximum=500};
    readonly CheckBox autoBuffer=new CheckBox {Text="Auto",AccessibleName="Automatic receive buffer"};
    readonly CheckBox startup=new CheckBox {Text="Start with Windows"};
    const string ReleasesUrl="https://github.com/sato-mas/audio-bridge/releases/latest";
    const string AppPrefix="AudioBridge ";
    readonly LinkLabel appName=new LinkLabel {
       Text=AppPrefix+BuildInfo.Version+" \u2197",TextAlign=ContentAlignment.MiddleLeft,
       LinkBehavior=LinkBehavior.HoverUnderline,UseCompatibleTextRendering=true,TabStop=true,
       AccessibleDescription="View the latest release on GitHub in your default browser"
    };
    readonly System.Collections.Generic.List<string> ids=new System.Collections.Generic.List<string>();
    T Put<T>(T control,int x,int y,int w,int h) where T:Control {
       control.SetBounds(x,y,w,h); Controls.Add(control); return control;
    }
    Label Caption(string text,int y) {
       return Put(new Label {Text=text,TextAlign=ContentAlignment.MiddleLeft},22,y,118,28);
    }
    void AddDevice(string name,string key) {
       ids.Add(key); device.Items.Add(name);
       device.DropDownWidth=Math.Max(device.DropDownWidth,Math.Min(800,TextRenderer.MeasureText(name,Font).Width+40));
    }
    public Settings(Config c,Icon icon,Action<System.Diagnostics.ProcessStartInfo> launch=null) {
       SuspendLayout();
       Text="AudioBridge Settings"; Icon=icon;
       StartPosition=FormStartPosition.CenterScreen;
       Font=new Font("Segoe UI",10);
       BackColor=Color.White;
       FormBorderStyle=FormBorderStyle.FixedDialog;
       MaximizeBox=MinimizeBox=false;
       AutoScaleDimensions=new SizeF(96,96); AutoScaleMode=AutoScaleMode.Dpi;
       Caption("Mode",26);
       Put(sender,148,26,114,28); Put(receiver,270,26,125,28);
       Caption("Local IP",69);
       var addresses=Put(new Panel {AutoScroll=true},148,66,350,34);
       int row=0;
       foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
          if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
          foreach(var u in nic.GetIPProperties().UnicastAddresses) {
             if(u.Address.AddressFamily!=AddressFamily.InterNetwork || IPAddress.IsLoopback(u.Address)) continue;
             string ip=u.Address.ToString();
             if(ip.StartsWith("169.254.")) continue;
             var label=new Label {Text=ip+"  ("+nic.Name+")",AutoEllipsis=true,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft};
             label.SetBounds(0,row,296,32); addresses.Controls.Add(label);
             tips.SetToolTip(label,label.Text);
             var copy=new CopyButton(ip);
             copy.SetBounds(300,row,32,32); addresses.Controls.Add(copy);
             tips.SetToolTip(copy,"Copy IP address");
             row+=34;
          }
       }
       if(row==0) addresses.Controls.Add(new Label {Text="Not connected",AutoSize=true,Top=5});
       addresses.Height=Math.Max(34,Math.Min(102,row));
       int y=addresses.Bottom+40;
       Caption("Destination",y); Put(destination,156,y+4,330,28); destination.Text=c.Host;
       y+=46; Caption("Port",y); Put(port,156,y+4,114,28); port.Value=c.Port;
       y+=66; Caption("Device",y); Put(device,154,y,334,28);
       AddDevice("Default Device",null);
       try { Enumerate((Devices)new Enumerator(),AddDevice); }
       catch(System.Runtime.InteropServices.COMException ex) { tips.SetToolTip(device,ex.Message); }
       if(!ids.Contains(c.DeviceId)) AddDevice("Unavailable: "+c.DeviceId,c.DeviceId);
       device.SelectedIndex=ids.IndexOf(c.DeviceId);
       y+=46;
       var caption=Caption("Buffer (ms)",y);
       Put(buffer,156,y+4,114,28); buffer.Value=c.BufferMs;
       Put(autoBuffer,290,y,100,28); autoBuffer.Checked=c.AutoBuffer;
       tips.SetToolTip(autoBuffer,"Automatically adjust the receive buffer from 10 to 80 ms.\nTurn off Auto to use your manual value.");
       const string advice="Suggested starting buffer size:\nWired LAN: 10 ms\nWi-Fi on either PC: 40-60 ms\n\nIncrease the buffer if audio drops out.";
       tips.SetToolTip(buffer,advice); tips.SetToolTip(caption,advice);
       EventHandler updateMode=delegate {
          destination.Enabled=sender.Checked;
          autoBuffer.Enabled=!sender.Checked;
          buffer.Enabled=!sender.Checked && !autoBuffer.Checked;
       };
       sender.CheckedChanged+=updateMode;
       autoBuffer.CheckedChanged+=updateMode;
       sender.Checked=c.Sender; receiver.Checked=!c.Sender;
       updateMode(null,EventArgs.Empty);
       y+=66;
       Caption("Security Key",y);
       Put(securityKey,156,y+4,222,28);
       byte[] saved=BridgeKey.Read(c.ProtectedKey);
       if(saved!=null) securityKey.Text=Convert.ToBase64String(saved);
       else if(!string.IsNullOrEmpty(c.ProtectedKey)) Shown+=delegate {
          MessageBox.Show(this,"The saved security key could not be read. Enter the key again or generate a new one. Other settings have been kept.",
                          "AudioBridge",MessageBoxButtons.OK,MessageBoxIcon.Warning);
          securityKey.Focus();
       };
       tips.SetToolTip(securityKey,"Use the same key on both PCs. Generate on one PC, then copy and paste on the other.");
       var reveal=Put(new KeyButton(false),393,y-2,32,32);
       var copyKey=Put(new CopyButton(delegate {
          return Convert.ToBase64String(BridgeKey.Parse(securityKey.Text));
       },"Copy security key"),428,y-2,32,32);
       var generate=Put(new KeyButton(true),463,y-2,32,32);
       tips.SetToolTip(reveal,"Show or hide security key");
       tips.SetToolTip(copyKey,"Copy security key");
       tips.SetToolTip(generate,"Generate a new security key");
       reveal.Click+=delegate {
          securityKey.UseSystemPasswordChar=!securityKey.UseSystemPasswordChar;
          reveal.AccessibleName=securityKey.UseSystemPasswordChar?"Show security key":"Hide security key";
       };
       generate.Click+=delegate {
          if(securityKey.TextLength>0 && MessageBox.Show(this,"Generate a new security key? Update the other PC with the same key.","AudioBridge",MessageBoxButtons.OKCancel,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return;
          securityKey.Text=BridgeKey.Generate();
          securityKey.Select(0,0);
       };
       y+=51;
       Put(appName,48,y,446,26);
       appName.LinkArea=new LinkArea(AppPrefix.Length,appName.Text.Length-AppPrefix.Length);
       tips.SetToolTip(appName,"View the latest release on GitHub");
       appName.LinkClicked+=delegate {
          var request=new System.Diagnostics.ProcessStartInfo(ReleasesUrl) {UseShellExecute=true};
          try {
             if(launch!=null) launch(request);
             else using(System.Diagnostics.Process.Start(request)) {}
          } catch(Exception ex) {
             MessageBox.Show(this,"Could not open the default browser.\n"+ReleasesUrl+"\n\n"+ex.Message,
                             "AudioBridge",MessageBoxButtons.OK,MessageBoxIcon.Warning);
          }
       };
       y+=38;
       Put(startup,24,y+3,174,28); startup.Checked=Config.Startup;
       var apply=Put(new ActionButton {Text="Apply"},204,y,90,34);
       var ok=Put(new ActionButton {Text="OK"},304,y,90,34);
       var cancel=Put(new ActionButton {Text="Cancel",DialogResult=DialogResult.Cancel},404,y,90,34);
       ok.Primary=true;
       AcceptButton=ok; CancelButton=cancel;
       apply.Click+=delegate { Commit(); };
       ok.Click+=delegate { if(Commit()) DialogResult=DialogResult.OK; };
       ClientSize=new Size(518,y+54);
       InitTheme(addresses);
       ResumeLayout(true);
    }
    bool Commit() {
       try {
          var next=new Config {Sender=sender.Checked,Host=destination.Text.Trim(),Port=(int)port.Value,
                               DeviceId=ids[device.SelectedIndex],BufferMs=(int)buffer.Value,AutoBuffer=autoBuffer.Checked,ProtectedKey=BridgeKey.Protect(securityKey.Text)};
          next.Validate();
          ApplyConfig(next,startup.Checked);
          return true;
       } catch(Exception e) {
          MessageBox.Show(this,e.Message,"AudioBridge",MessageBoxButtons.OK,MessageBoxIcon.Warning);
          return false;
       }
    }
    protected override void Dispose(bool disposing) {
       if(disposing) tips.Dispose();
       base.Dispose(disposing);
    }
 }
}
