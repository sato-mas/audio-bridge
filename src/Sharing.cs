using System;
using System.Diagnostics;
using System.Drawing;
using System.Net.Sockets;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Program {
 // Track the user's sharing intent separately from transient UDP/audio state.
 sealed class SharingState {
    Config previous;
    bool pending;
    static bool SameKey(string left,string right) {
       // DPAPI produces different ciphertext even on an unchanged Apply.
       if(left==right) return true;
       byte[] a=BridgeKey.Read(left), b=BridgeKey.Read(right);
       try {
          if(a==null || b==null) return false;
          int diff=0;
          for(int i=0;i<a.Length;i++) diff|=a[i]^b[i];
          return diff==0;
       } finally {
          if(a!=null) Array.Clear(a,0,a.Length);
          if(b!=null) Array.Clear(b,0,b.Length);
       }
    }
    public bool Update(Config current,bool connected,bool locked,bool unlocked,bool resumed) {
       if(current==null || !current.Sender) { previous=null; pending=false; return false; }
       if(previous!=current) {
          if(previous==null || previous.Port!=current.Port ||
             !string.Equals(previous.Host,current.Host,StringComparison.OrdinalIgnoreCase) ||
             !SameKey(previous.ProtectedKey,current.ProtectedKey)) pending=true;
          previous=current;
       }
       if(resumed || (unlocked && connected)) pending=true;
       if(!pending || locked || !connected) return false;
       pending=false;
       return true;
    }
 }

 sealed partial class SharingNotifications:IDisposable {
    readonly SharingState state=new SharingState();
    int lastResume=Volatile.Read(ref resumeCount);
    volatile bool locked;
    int unlocked;
    SharingPopup popup,previousWindow;
    readonly Stopwatch visible=new Stopwatch();
    public SharingNotifications() { SystemEvents.SessionSwitch+=SessionChanged; }
    void SessionChanged(object sender,SessionSwitchEventArgs e) {
       if(e.Reason==SessionSwitchReason.SessionLock) locked=true;
       if(e.Reason==SessionSwitchReason.SessionUnlock) {
          Interlocked.Exchange(ref unlocked,1);
          locked=false;
       }
    }
    public void ShowSettings(Settings dialog,bool externalLaunch) {
       // WinForms can restore the previously active window as ShowDialog unwinds.
       // Keep only that window alive, even if a new notification replaces it.
       previousWindow=popup;
       try { Program.ShowSettings(dialog,externalLaunch); }
       finally {
          var previous=previousWindow;
          previousWindow=null;
          if(previous!=null && previous!=popup) previous.Dispose();
       }
    }
    void Dismiss() {
       var current=popup;
       popup=null;
       if(current==null || current.IsDisposed) return;
       if(current==previousWindow) current.Hide();
       else current.Dispose();
    }
    public void Update(Config config) {
       int resume=Volatile.Read(ref resumeCount);
       bool connected=config!=null && config.Sender && !waitingForPeer && !retrying &&
          Volatile.Read(ref connectedGeneration)==Volatile.Read(ref restartGeneration);
       bool notify=state.Update(config,connected,locked,Interlocked.Exchange(ref unlocked,0)!=0,resume!=lastResume);
       lastResume=resume;
       if(!connected || locked || visible.ElapsedMilliseconds>=5000) Dismiss();
       if(!notify) return;
       Dismiss();
       popup=new SharingPopup(config.Host+":"+config.Port);
       popup.FormClosing+=OnPopupClosing;
       popup.Show();
       visible.Restart();
    }
    void OnPopupClosing(object sender,FormClosingEventArgs e) {
       if(sender!=popup) return;
       if(sender==previousWindow && e.CloseReason==CloseReason.UserClosing) {
          e.Cancel=true;
          Dismiss();
       } else popup=null;
    }
    public void Dispose() {
       SystemEvents.SessionSwitch-=SessionChanged;
       Dismiss();
    }
 }

 class BridgePopup:Form {
    protected readonly Color border,detail;
    protected readonly Font heading;
    readonly float scale;
    protected int Px(int value) { return (int)Math.Round(value*scale); }
    protected BridgePopup(int height) {
       FormBorderStyle=FormBorderStyle.None;
       ShowInTaskbar=false;
       StartPosition=FormStartPosition.Manual;
       TopMost=true;
       DoubleBuffered=true;
       AutoScaleMode=AutoScaleMode.None;
       bool hc=SystemInformation.HighContrast;
       bool dark=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;
       BackColor=hc?SystemColors.Window:(dark?Color.FromArgb(36,36,36):Color.FromArgb(250,250,250));
       ForeColor=hc?SystemColors.WindowText:(dark?Color.WhiteSmoke:Color.FromArgb(30,30,30));
       border=hc?ForeColor:Mix(BackColor,ForeColor,20);
       detail=hc?ForeColor:Mix(BackColor,ForeColor,78);
       Font=SystemFonts.MessageBoxFont;
       heading=new Font(Font.FontFamily,Font.Size+1,FontStyle.Bold);
       using(var g=CreateGraphics()) scale=g.DpiX/96f;
       Rectangle area=Screen.PrimaryScreen.WorkingArea;
       ClientSize=new Size(Math.Min(Px(360),area.Width-Px(24)),Px(height));
       Location=new Point(area.Right-Width-Px(12),area.Bottom-Height-Px(12));
    }
    protected override CreateParams CreateParams {
       get {
          var cp=base.CreateParams;
          cp.ExStyle|=0x80; // WS_EX_TOOLWINDOW
          if(ShowWithoutActivation) cp.ExStyle|=0x08000000;
          return cp;
       }
    }
    protected override void OnPaint(PaintEventArgs e) {
       var g=e.Graphics;
       Round(g,new Rectangle(0,0,Width-1,Height-1),Px(9),BackColor,border);
       var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
       using(var p=new Pen(SystemInformation.HighContrast?ForeColor:Color.FromArgb(35,147,220),2*scale)) {
          int[] bars={2,5,7,4,2};
          for(int i=0;i<bars.Length;i++)
             g.DrawLine(p,Px(17+3*i),Px(19-bars[i]),Px(17+3*i),Px(19+bars[i]));
       }
       TextRenderer.DrawText(g,"AudioBridge",Font,new Rectangle(Px(35),Px(7),Width-Px(72),Px(24)),detail,flags);
       using(var p=new Pen(detail,scale)) {
          g.DrawLine(p,Width-Px(24),Px(24),Width-Px(14),Px(14));
          g.DrawLine(p,Width-Px(24),Px(14),Width-Px(14),Px(24));
       }
    }
    protected override void OnMouseUp(MouseEventArgs e) {
       if(e.Button==MouseButtons.Left && e.X>=Width-Px(38) && e.Y<Px(38)) Close();
       base.OnMouseUp(e);
    }
    protected override void Dispose(bool disposing) {
       if(disposing && heading!=null) heading.Dispose();
       base.Dispose(disposing);
    }
 }

 sealed class SharingPopup:BridgePopup {
    readonly string destination;
    public SharingPopup(string endpoint):base(86) {
       destination=endpoint;
       AccessibleName="AudioBridge. Audio sharing active. Sending audio to "+destination;
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override void OnPaint(PaintEventArgs e) {
       base.OnPaint(e);
       var flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
       TextRenderer.DrawText(e.Graphics,"Audio sharing active",heading,new Rectangle(Px(13),Px(29),Width-Px(26),Px(24)),ForeColor,flags);
       TextRenderer.DrawText(e.Graphics,"Sending audio to "+destination,Font,new Rectangle(Px(13),Px(53),Width-Px(26),Px(23)),detail,flags);
    }
 }

 // CLI send also needs a message loop. Keep capture off the UI thread.
 static void RunSenderWithNotifications(Config config,UdpClient socket) {
    Application.EnableVisualStyles();
    using(var sharing=new SharingNotifications())
    using(var timer=new System.Windows.Forms.Timer {Interval=250}) {
       Exception error=null;
       waitingForPeer=true;
       var audio=new Thread(delegate() {
          try { StreamAudio(config,socket); }
          catch(Exception ex) { error=ex; }
       });
       timer.Tick+=delegate {
          if(!audio.IsAlive) Application.ExitThread();
          else sharing.Update(config);
       };
       audio.Start();
       try { timer.Start(); Application.Run(); }
       finally { quit=true; audio.Join(); }
       if(error!=null) throw error;
    }
 }
}
