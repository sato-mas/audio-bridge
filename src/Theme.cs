using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

partial class Program {
 static void Round(Graphics g,Rectangle r,int radius,Color fill,Color line) {
    int d=radius*2;
    using(var path=new GraphicsPath()) {
       path.AddArc(r.Left,r.Top,d,d,180,90);
       path.AddArc(r.Right-d,r.Top,d,d,270,90);
       path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
       path.AddArc(r.Left,r.Bottom-d,d,d,90,90);
       path.CloseFigure();
       g.SmoothingMode=SmoothingMode.AntiAlias;
       using(var b=new SolidBrush(fill)) g.FillPath(b,path);
       using(var p=new Pen(line)) g.DrawPath(p,path);
    }
 }
 static Color Mix(Color a,Color b,int percent) {
    int k=100-percent;
    return Color.FromArgb((a.R*k+b.R*percent)/100,(a.G*k+b.G*percent)/100,(a.B*k+b.B*percent)/100);
 }
 class ActionButton:Button {
    public bool Primary;
    public Color Fill,Edge;
    bool hover,pressed;
    public ActionButton() { FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0; }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e); hover=true; Invalidate();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e); hover=pressed=false; Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e); pressed=true; Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false; Invalidate(); base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e) {
       var color=Enabled?Mix(Fill,ForeColor,pressed?15:hover?7:0):Mix(BackColor,ForeColor,4);
       var ink=Enabled?ForeColor:SystemInformation.HighContrast?SystemColors.GrayText:Mix(BackColor,ForeColor,38);
       e.Graphics.Clear(BackColor);
       Round(e.Graphics,new Rectangle(1,1,Width-3,Height-3),5,color,Enabled?Edge:Mix(BackColor,Edge,55));
       TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
       if(Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(4,4,Width-8,Height-8),ForeColor,color);
    }
 }
 static void Chevron(Graphics g,Color color,int x,int y,bool up) {
    int sign=up?-1:1;
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var pen=new Pen(color,1.35f))
       g.DrawLines(pen,new Point[]{new Point(x-3,y-sign),new Point(x,y+2*sign),new Point(x+3,y-sign)});
 }
 class DeviceBox:ComboBox {
    public DeviceBox() { DrawMode=DrawMode.OwnerDrawFixed; }
    protected override void OnDrawItem(DrawItemEventArgs e) {
       bool selected=(e.State&DrawItemState.Selected)!=0 && (e.State&DrawItemState.ComboBoxEdit)==0;
       Color bg=selected?SystemColors.Highlight:BackColor;
       using(var b=new SolidBrush(bg)) e.Graphics.FillRectangle(b,e.Bounds);
       if(e.Index>=0) TextRenderer.DrawText(e.Graphics,GetItemText(Items[e.Index]),Font,e.Bounds,
          selected?SystemColors.HighlightText:ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    }
    protected override void WndProc(ref Message m) {
       base.WndProc(ref m);
       if((m.Msg==15 || m.Msg==0x317 || m.Msg==0x318) && IsHandleCreated && !DroppedDown) {
          using(var g=m.Msg==15 || m.WParam==IntPtr.Zero ? CreateGraphics():Graphics.FromHdc(m.WParam)) {
             bool editable=DropDownStyle==ComboBoxStyle.DropDown;
             using(var bg=new SolidBrush(BackColor)) {
                if(editable) g.ExcludeClip(new Rectangle(3,3,Math.Max(1,Width-24),Math.Max(1,Height-6)));
                g.FillRectangle(bg,ClientRectangle);
             }
             if(!editable) TextRenderer.DrawText(g,Text,Font,new Rectangle(2,0,Width-24,Height),ForeColor,
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
             Chevron(g,ForeColor,Width-10,Height/2,false);
          }
       }
    }
 }
 partial class Settings {
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetColorizationColor(out uint rgb,out bool opaque);
    Color card,field,edge,accent,subtle;
    Panel ipPanel;

    bool ready;
    void InitTheme(Panel addresses) {
       DoubleBuffered=true;
       ipPanel=addresses;
       foreach(var number in new[]{port,inputs[1],inputs[2],buffer}) {
          foreach(Control child in number.Controls) {
             if(child is TextBoxBase) continue;
             child.Paint+=delegate(object sender,PaintEventArgs e) {
                var arrows=(Control)sender;
                e.Graphics.Clear(number.BackColor);
                Color ink=number.Enabled?number.ForeColor:subtle;
                Chevron(e.Graphics,ink,arrows.Width/2,arrows.Height/4,true);
                Chevron(e.Graphics,ink,arrows.Width/2,arrows.Height*3/4,false);
             };
          }
       }
       securityKey.BorderStyle=BorderStyle.None;
       port.BorderStyle=inputs[1].BorderStyle=inputs[2].BorderStyle=buffer.BorderStyle=BorderStyle.None;
       device.FlatStyle=sendPort.FlatStyle=destination.FlatStyle=FlatStyle.Flat;
       foreach(Control input in new Control[]{securityKey,destination,sendPort,port,inputs[1],inputs[2],buffer,device}) {
          input.Enter+=delegate { Invalidate(); };
          input.Leave+=delegate { Invalidate(); };
          input.EnabledChanged+=delegate { Invalidate(); };
       }
       ready=true;
    }
    protected override void OnHandleCreated(EventArgs e) {
       base.OnHandleCreated(e);
       if(ready) ReadTheme();
    }
    protected override void WndProc(ref Message m) {
       base.WndProc(ref m);
       // Windows broadcasts settings, theme and DWM accent changes.
       if(ready && IsHandleCreated && (m.Msg==0x1a || m.Msg==0x31a || m.Msg==0x320 || m.Msg==0x15))
          BeginInvoke((Action)ReadTheme);
    }
    void ReadTheme() {
       if(IsDisposed || !IsHandleCreated) return;
       bool dark=Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))==0;
       uint rgb; bool opaque;
       Color tint=DwmGetColorizationColor(out rgb,out opaque)==0?Color.FromArgb(unchecked((int)(rgb|0xff000000))):SystemColors.Highlight;
       object raw=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM","AccentColor",null);
       if(raw is int) {
          int v=(int)raw;
          tint=Color.FromArgb(v&255,(v>>8)&255,(v>>16)&255);
       }
       ApplyTheme(dark,tint);
    }
    static Color Gray(int n){ return Color.FromArgb(n,n,n); }
    public void ApplyTheme(bool dark,Color tint) {
       bool hc=SystemInformation.HighContrast;
       int flag=dark && !hc?1:0;
       DwmSetWindowAttribute(Handle,20,ref flag,4);
       BackColor=hc?SystemColors.Window:Gray(dark?32:243);
       ForeColor=hc?SystemColors.WindowText:Gray(dark?248:26);
       card=hc?BackColor:Gray(dark?43:251);
       field=hc?BackColor:Gray(dark?52:255);
       edge=hc?ForeColor:Gray(dark?66:222);
       subtle=hc?ForeColor:Gray(dark?202:85);
       accent=hc?SystemColors.Highlight:tint;
       // Retain the user's hue while keeping the primary label legible.
       if(!hc) for(int i=0;i<16;i++) {
          double l=accent.R*.299+accent.G*.587+accent.B*.114;
          if(dark?l>=168:l<=104) break;
          accent=Mix(accent,dark?Color.White:Color.Black,10);
       }
       versionLink.LinkColor=versionLink.VisitedLinkColor=hc?SystemColors.HotTrack:accent;
       versionLink.ActiveLinkColor=ForeColor;
       foreach(Control c in Controls) {
          c.BackColor=(c==startup || c==appName || c==versionLink || c==ipPanel || c==ipLabel)?BackColor:card; c.ForeColor=ForeColor;
          var b=c as ActionButton;
          if(b!=null) {
             b.BackColor=(b==search || Array.IndexOf(portActions,b)>=0)?card:BackColor;
             b.Fill=b.Primary?accent:field; b.Edge=b.Primary?accent:edge;
             if(b.Primary) b.ForeColor=hc?SystemColors.HighlightText:dark?Color.Black:Color.White;
          }
          if(c is TextBox || c is NumericUpDown || c is ComboBox) c.BackColor=field;
          if(c is Label) c.ForeColor=subtle;
          if(c is RadioButton || c is CheckBox) {
             var choice=(ButtonBase)c;
             choice.UseVisualStyleBackColor=false;
             choice.FlatStyle=FlatStyle.Flat;
             choice.FlatAppearance.CheckedBackColor=c.BackColor;
             choice.FlatAppearance.MouseOverBackColor=Mix(c.BackColor,ForeColor,6);
          }
       }
       foreach(Control c in ipPanel.Controls) {
          c.BackColor=BackColor; c.ForeColor=ForeColor;
          if(c is CopyButton) ((CopyButton)c).FlatAppearance.MouseOverBackColor=Mix(BackColor,ForeColor,9);
       }
       Invalidate(true);
    }
    protected override void OnPaint(PaintEventArgs e) {
       base.OnPaint(e);
       if(!ready) return;
       var g=e.Graphics;
       int left=12, width=ClientSize.Width-25;
       if(Icon!=null) g.DrawIcon(Icon,new Rectangle(startup.Left,appName.Top+4,18,18));
       Round(g,new Rectangle(left,sender.Top-12,width,sender.Height+24),8,card,edge);
       int bottom=sender.Checked?sendPort.Bottom:port.Bottom;
       foreach(var input in inputs) if(input.Visible) bottom=input.Bottom;
       Round(g,new Rectangle(left,destination.Top-15,width,bottom-destination.Top+31),8,card,edge);
       Round(g,new Rectangle(left,device.Top-15,width,(sender.Checked?device.Bottom:buffer.Bottom)-device.Top+33),8,card,edge);
       Round(g,new Rectangle(left,securityKey.Top-19,width,securityKey.Height+38),8,card,edge);
       using(var p=new Pen(edge)) {
          if(sender.Checked) g.DrawLine(p,left+12,sendPort.Top-10,ClientSize.Width-left-12,sendPort.Top-10);
          foreach(var input in new[]{port,inputs[1],inputs[2],buffer})
             if(input.Visible && input.Top>port.Top)
                g.DrawLine(p,left+12,input.Top-14,ClientSize.Width-left-12,input.Top-14);
       }
       foreach(Control c in new Control[]{securityKey,destination,sendPort,port,inputs[1],inputs[2],device,buffer}) {
          if(!c.Visible) continue;
          int pad=c is ComboBox?6:8;
          int top=c.Top-(c is ComboBox?3:7);
          var r=new Rectangle(c.Left-pad,top,c.Width+2*pad,33);
          Round(g,r,5,field,c.ContainsFocus?accent:edge);
          using(var p=new Pen(c.ContainsFocus?accent:Mix(edge,ForeColor,25),c.ContainsFocus?2:1))
             g.DrawLine(p,r.Left+4,r.Bottom,r.Right-4,r.Bottom);
       }
    }
 }
}
