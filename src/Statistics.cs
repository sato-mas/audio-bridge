using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// One audio worker writes counters. The tray reads them without blocking WASAPI.
sealed class AudioQuality {
 public long Total,Missing;
 public volatile int Underruns,SocketErrors,Sessions;
 long lastUnderrun=-1,pendingSince;
 public long ControlAuthFailures,AudioAuthFailures;
 // Retain the handshake across NewSession, like the reconnection total.
 public long ControlSent,ControlReceived;
 // Publish all target statistics together, allocating only on changes.
 public sealed class BufferHistory {
    public readonly int Target,Min,Max,Increases,Decreases;
    public readonly long ChangedAt=-1;
    public readonly int UnderrunsAtChange;
    public BufferHistory() { Target=Min=Max=AdaptiveBuffer.Initial; }
    public BufferHistory(BufferHistory previous,int target,long now,int underruns) {
       ChangedAt=now;
       UnderrunsAtChange=underruns;
       Target=target;
       Min=Math.Min(previous.Min,target);
       Max=Math.Max(previous.Max,target);
       Increases=previous.Increases+(target>previous.Target?1:0);
       Decreases=previous.Decreases+(target<previous.Target?1:0);
    }
 }
 public volatile BufferHistory AutoHistory=new BufferHistory();
 public int AutoTarget {
    get { return AutoHistory.Target; }
    set {
       var previous=AutoHistory;
       if(value!=previous.Target) AutoHistory=new BufferHistory(previous,value,Uptime.Elapsed.Ticks,Underruns);
    }
 }
 public volatile string Mmcss="Inactive";
 public volatile IPEndPoint Peer;
 public volatile IPAddress LocalAddress,Destination;
 public volatile int AudioPeak=-1;
 public double Jitter=-1;
 public long SilentFrames;
 // Publish a complete interval together. Only the audio worker touches the accumulator.
 public sealed class Interval {
    public double Mean,Min,Max,Correction;
 }
 public volatile Interval Playback;
 int samples;
 double sum,min,max,corrections;
 bool started,starved;
 long pendingFrames;
 struct Gap { public long Time; public double Ms; }
 // Only the worker touches the list. Publish the peak and its expiry for idle streams.
 sealed class PeakWindow {
    readonly List<Gap> gaps=new List<Gap>(32);
    const long Window=10*TimeSpan.TicksPerSecond;
    long expiry;
    double peak=-1;
    public void Clear() { gaps.Clear(); Volatile.Write(ref peak,-1); }
    public void Add(long now,double ms) {
       while(gaps.Count>0 && now-gaps[0].Time>=Window) gaps.RemoveAt(0);
       while(gaps.Count>0 && gaps[gaps.Count-1].Ms<=ms) gaps.RemoveAt(gaps.Count-1);
       gaps.Add(new Gap {Time=now,Ms=ms});
       Volatile.Write(ref expiry,gaps[0].Time+Window);
       Volatile.Write(ref peak,gaps[0].Ms);
    }
    public double Read(long now) { return now>=Volatile.Read(ref expiry)?-1:Volatile.Read(ref peak); }
 }
 readonly PeakWindow packetGap=new PeakWindow(),captureGap=new PeakWindow(),loopInterval=new PeakWindow(),udpTime=new PeakWindow();
 readonly int[] initialGc={GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2)};
 long lastCapture=-1,lastLoop=-1;
 public double MaxGap { get { return packetGap.Read(Uptime.Elapsed.Ticks); } }
 long lastPacketTime=-1;
 public readonly Stopwatch Uptime=Stopwatch.StartNew();
 public double Rate;
 long previousPackets,rateStart;
 double previousTime;
 long sessionStart;
 public TimeSpan SessionAge {
    get { return TimeSpan.FromTicks(Math.Max(0,Uptime.Elapsed.Ticks-Interlocked.Read(ref sessionStart))); }
 }
 public void ClearStream() {
    AutoHistory=new BufferHistory();
    Interlocked.Exchange(ref lastUnderrun,-1);
    Peer=null; Jitter=-1;
    AudioPeak=-1;
    lastCapture=lastLoop=-1;
    captureGap.Clear(); loopInterval.Clear(); udpTime.Clear();
    ClearGaps();
    ResetPlayback();
 }
 void ClearGaps() {
    packetGap.Clear(); Interlocked.Exchange(ref lastPacketTime,-1);
 }
 void ResetPlayback() {
    started=starved=false;
    pendingFrames=0;
    Playback=null;
    samples=0; sum=corrections=0;
 }
 // Hold silence until the next packet distinguishes starvation from a stopped source.
 void ConfirmSilence() {
    if(pendingFrames==0) return;
    if(!starved) {
       Interlocked.Exchange(ref lastUnderrun,pendingSince);
       Underruns++;
    }
    starved=true;
    Interlocked.Add(ref SilentFrames,pendingFrames);
    pendingFrames=0;
 }
 public void Render(int remaining,double ppm,int silentFrames,bool waiting) {
    if(waiting && !started) return;
    if(waiting && lastPacketTime>=0 && Uptime.Elapsed.Ticks-lastPacketTime>=250*TimeSpan.TicksPerMillisecond) {
       ResetPlayback();
       return;
    }
    started=true;
    if(silentFrames>0) {
       if(pendingFrames==0 && !starved) pendingSince=Uptime.Elapsed.Ticks;
       pendingFrames+=silentFrames;
    }
    else { ConfirmSilence(); starved=false; }
    double ms=remaining/192.0;
    if(samples++==0) min=max=ms;
    else { min=Math.Min(ms,min); max=Math.Max(ms,max); }
    sum+=ms; corrections+=ppm;
 }
 public void PublishPlayback() {
    Playback=samples==0?null:new Interval {Mean=sum/samples,Min=min,Max=max,Correction=corrections/samples};
    samples=0; sum=corrections=0;
 }
 internal void RecordGap(long now,double ms) {
    packetGap.Add(now,ms);
 }
 public void AudioLoop() {
    long now=Uptime.Elapsed.Ticks;
    if(lastLoop>=0) loopInterval.Add(now,(now-lastLoop)/(double)TimeSpan.TicksPerMillisecond);
    lastLoop=now;
 }
 public void Captured() {
    long now=Uptime.Elapsed.Ticks;
    if(lastCapture>=0) {
       double ms=(now-lastCapture)/(double)TimeSpan.TicksPerMillisecond;
       if(ms>250) captureGap.Clear();
       else captureGap.Add(now,ms);
    }
    lastCapture=now;
 }
 public void UdpCompleted(long start) {
    long now=Uptime.Elapsed.Ticks;
    udpTime.Add(now,(now-start)/(double)TimeSpan.TicksPerMillisecond);
 }
 static string Duration(double ms) { return ms<0?"\u2014":ms.ToString("F2")+" ms"; }
 internal static string Ago(long now,long when) {
    if(when<0) return "\u2014";
    var elapsed=TimeSpan.FromTicks(Math.Max(0,now-when));
    return (elapsed.Days>0?elapsed.Days+"d ":"")+elapsed.ToString(@"hh\:mm\:ss")+" ago";
 }
 public string AudioDetails(bool send,BufferHistory history=null) {
    long now=Uptime.Elapsed.Ticks;
    var details=new StringBuilder();
    if(!send) details.AppendLine("Last underrun: "+Ago(now,Interlocked.Read(ref lastUnderrun)));
    if(!send && history!=null) {
       details.AppendFormat("Auto buffer min / max: {0} / {1} ms",history.Min,history.Max).AppendLine();
       details.AppendLine("Auto increases: "+history.Increases);
       details.AppendLine("Auto decreases: "+history.Decreases);
       details.AppendLine("Last buffer change: "+Ago(now,history.ChangedAt));
       details.AppendLine("Underruns since buffer change: "+(history.ChangedAt<0?"\u2014":
          Math.Max(0,Underruns-history.UnderrunsAtChange).ToString()));
    }
    details.AppendLine();
    details.AppendLine("Control packets sent: "+Interlocked.Read(ref ControlSent));
    details.AppendLine("Control packets received: "+Interlocked.Read(ref ControlReceived));
    details.AppendLine("Control auth failures: "+Interlocked.Read(ref ControlAuthFailures));
    if(!send) details.AppendLine("Audio auth failures: "+Interlocked.Read(ref AudioAuthFailures));
    details.AppendLine();
    if(send) details.AppendLine("Max capture gap: "+Duration(captureGap.Read(now)));
    return details
       .AppendLine("Max loop interval: "+Duration(loopInterval.Read(now)))
       .AppendLine((send?"Max UDP send time: ":"Max UDP receive time: ")+Duration(udpTime.Read(now)))
       .AppendFormat("GC collections (Gen 0 / 1 / 2): {0} / {1} / {2}",
          GC.CollectionCount(0)-initialGc[0],GC.CollectionCount(1)-initialGc[1],GC.CollectionCount(2)-initialGc[2]).ToString();
 }
 public void NewSession(IPEndPoint peer) {
    ClearStream();
    Interlocked.Exchange(ref Total,0);
    Interlocked.Exchange(ref Missing,0);
    Interlocked.Exchange(ref ControlAuthFailures,0);
    Interlocked.Exchange(ref AudioAuthFailures,0);
    Interlocked.Exchange(ref SilentFrames,0);
    Underruns=SocketErrors=0;
    for(int i=0;i<initialGc.Length;i++) initialGc[i]=GC.CollectionCount(i);
    Interlocked.Exchange(ref sessionStart,Uptime.Elapsed.Ticks);
    Sessions++;
    Peer=peer;
 }
 // Only audio datagrams successfully sent or accepted by the receiver count.
 public void PacketCompleted() {
    long now=Uptime.Elapsed.Ticks;
    Interlocked.Increment(ref Total);
    if(lastPacketTime>=0) {
       double ms=(now-lastPacketTime)/(double)TimeSpan.TicksPerMillisecond;
       if(ms>250) ClearGaps();
       else RecordGap(now,ms);
    }
    Interlocked.Exchange(ref lastPacketTime,now);
 }
 public string PacketAge {
    get {
       long last=Interlocked.Read(ref lastPacketTime);
       return last<0?"\u2014":((Uptime.Elapsed.Ticks-last)/TimeSpan.TicksPerMillisecond)+" ms";
    }
 }
 public void Incoming(int gap,double elapsedMs,bool reset) {
    if(elapsedMs>=250) { ClearGaps(); ResetPlayback(); }
    else ConfirmSilence();
    PacketCompleted();
    if(gap>0) Interlocked.Add(ref Missing,gap);
    // Arrival variation includes packet batching by WASAPI and the local scheduler.
    // A sequence jump may reset playback even when the receive gap is measurable.
    if(reset) { Jitter=-1; ResetPlayback(); }
    else {
       double variation=Math.Abs(elapsedMs-5.0*(gap+1));
       Jitter=Jitter<0?variation:Jitter+(variation-Jitter)/16;
    }
 }
 public void UpdateRate() {
    // Only the tray updates the sampling baseline, including after a reconnect.
    long start=Interlocked.Read(ref sessionStart);
    if(start!=rateStart) {
       rateStart=start; previousTime=start/(double)TimeSpan.TicksPerSecond;
       previousPackets=0; Rate=0;
    }
    double now=Uptime.Elapsed.TotalSeconds;
    if(now-previousTime<1) return;
    long total=Interlocked.Read(ref Total);
    Rate=Math.Max(0,total-previousPackets)/(now-previousTime);
    previousPackets=total; previousTime=now;
 }
}

partial class Program {
 sealed class StatisticsPopup:BridgePopup {
    readonly System.Windows.Forms.Timer refresh=new System.Windows.Forms.Timer {Interval=1000};
    readonly ToolTip tips=new ToolTip();
    readonly string version="AudioBridge "+BuildInfo.Version;
    string configuredBuffer;
    readonly List<KeyValuePair<string,string>> lines=new List<KeyValuePair<string,string>>();
    readonly Config config=active;
    readonly ReceiverSlot slot;
    AudioQuality CurrentQuality { get { return slot==null?quality:slot.Quality; } }
    int Port { get { return slot==null?config.Port:slot.Port; } }
    bool Current { get { return active==config && (slot==null || (receivers!=null && Array.IndexOf(receivers,slot)>=0)); } }
    readonly CopyButton copy;
    string status,endpoint,mmcss,audioDetails;
    bool copied;
    const int BufferRowHeight=22;
    bool Receiver { get { return config!=null && !config.Sender; } }
    public StatisticsPopup(ReceiverSlot selected=null):base(active==null?152:active.Sender?383:533+BufferRowHeight) {
       slot=selected;
       AccessibleName="AudioBridge statistics"+(Receiver?" UDP "+Port:"");
       copy=new CopyButton(Diagnostics,"Copy diagnostics",delegate {
          copied=true;
          refresh.Stop(); refresh.Interval=800; refresh.Start();
          Invalidate();
       });
       copy.SetBounds(Width-Px(50),Height-Px(43),Px(34),Px(34));
       copy.BackColor=BackColor; copy.ForeColor=ForeColor;
       copy.FlatAppearance.MouseOverBackColor=border;
       tips.SetToolTip(copy,"Copy diagnostics (may include private IPv4 addresses of all active adapters and UDP port)");
       Controls.Add(copy);
       Snapshot();
       refresh.Tick+=delegate {
          if(copied || !Current) { Close(); return; }
          Snapshot(); Invalidate();
       };
       refresh.Start();
    }
    protected override void OnDeactivate(EventArgs e) {
       base.OnDeactivate(e);
       if(!IsDisposed) Close();
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys) {
       if(keys==Keys.Escape) { Close(); return true; }
       return base.ProcessCmdKey(ref msg,keys);
    }
    protected override void Dispose(bool disposing) {
       if(disposing) { refresh.Dispose(); tips.Dispose(); }
       base.Dispose(disposing);
    }
    void Add(string label,string value) {
       lines.Add(new KeyValuePair<string,string>(label,value));
    }
    void Snapshot() {
       lines.Clear();
       audioDetails=null;
       mmcss=null;
       status=TrayStatus(slot);
       endpoint="No active stream";
       var q=CurrentQuality;
       if(config==null || q==null) return;
       q.UpdateRate();
       mmcss=q.Mmcss;
       var peer=q.Peer;
       bool send=config.Sender;
       var history=!send && config.AutoBuffer?q.AutoHistory:null;
       configuredBuffer=history!=null?"Auto ("+history.Target+" ms)":config.BufferMs+" ms";
       endpoint=send?"To "+(peer==null?config.Host+":"+config.Port:peer.ToString()):
          (peer==null?"Listening on UDP "+Port:"Last sender  "+peer);
       long total=Interlocked.Read(ref q.Total), missing=Interlocked.Read(ref q.Missing);
       Add("Mode",send?"Sender":"Receiver");
       Add("Encryption","AES-256-GCM");
       var age=q.SessionAge;
       Add("Session age",peer==null || (send && waitingForPeer)?"\u2014":
          (age.Days>0?age.Days+"d ":"")+age.ToString(@"hh\:mm\:ss"));
       Add("Packets/sec",q.Rate.ToString("F0"));
       Add("Audio data",(q.Rate*(Packet+Header+16)*8/1000000).ToString("F3")+" Mbps");
       Add(send?"Packets sent":"Packets received",total.ToString());
       double gap=q.MaxGap;
       audioDetails=q.AudioDetails(send,history);
       if(send) {
          Add("Max send gap",gap<0 || status!="Sending"?"\u2014":gap.ToString("F2")+" ms");
          Add("Socket errors",q.SocketErrors.ToString());
       }
       else {
          Add("Missing packets",missing.ToString()+"  ("+(total==0?"\u2014":(100.0*missing/(total+missing)).ToString("F3")+"%")+")");
          double jitter=Volatile.Read(ref q.Jitter);
          Add("Arrival jitter",jitter<0 || status!="Receiving"?"\u2014":jitter.ToString("F2")+" ms");
          Add("Max receive gap",gap<0 || status!="Receiving"?"\u2014":gap.ToString("F2")+" ms");
          var p=q.Playback;
          Add("Queued audio",p==null?"\u2014":p.Mean.ToString("F1")+" ms");
          Add("Queue min / max",p==null?"\u2014":string.Format("{0:F1} / {1:F1} ms",p.Min,p.Max));
          Add("Clock correction",p==null?"\u2014":p.Correction.ToString("+0;-0;0")+" ppm");
          Add("Underruns",q.Underruns.ToString());
          Add("Inserted silence",(Interlocked.Read(ref q.SilentFrames)/48.0).ToString("F2")+" ms");
       }
       Add("Reconnections",Math.Max(0,q.Sessions-1).ToString());
    }
    // Never copy the display endpoint: it can include a host name or public IP.
    public string Diagnostics() {
       var text=new StringBuilder(version);
       text.AppendLine().AppendLine("Status: "+status);
       foreach(var line in lines)
          if(line.Key=="Mode" || line.Key=="Encryption") text.AppendLine(line.Key+": "+line.Value);
       if(Receiver) text.AppendLine("Configured buffer: "+configuredBuffer);
       text.AppendLine("Windows build: "+Microsoft.Win32.Registry.GetValue(
          @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber","unknown"));
       text.AppendLine("Architecture: "+Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE"));
       if(config!=null && Current && CurrentQuality!=null) {
          text.AppendLine();
          NetworkDiagnostics.Append(text,config,CurrentQuality,status=="No recent packets",Port);
       }
       text.AppendLine();
       foreach(var line in lines)
          if(line.Key!="Mode" && line.Key!="Encryption") text.AppendLine(line.Key+": "+line.Value);
       if(mmcss!=null) text.AppendLine("MMCSS: "+mmcss);
       if(audioDetails!=null) text.AppendLine(audioDetails);
       return text.ToString().TrimEnd();
    }
    protected override void OnPaint(PaintEventArgs e) {
       base.OnPaint(e);
       var g=e.Graphics;
       var flags=TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
       int left=Px(14),w=Width-2*left;
       TextRenderer.DrawText(g,Receiver?status+"  (UDP "+Port+")":status,heading,new Rectangle(left,Px(32),w,Px(25)),ForeColor,flags);
       TextRenderer.DrawText(g,endpoint,Font,new Rectangle(left,Px(57),w,Px(22)),detail,flags);
       int extra=Receiver?BufferRowHeight:0;
       if(Receiver) TextRenderer.DrawText(g,"Configured buffer  "+configuredBuffer,Font,
          new Rectangle(left,Px(79),w,Px(BufferRowHeight)),detail,flags);
       using(var pen=new Pen(border)) {
          g.DrawLine(pen,left,Px(88+extra),Width-left,Px(88+extra));
          if(lines.Count!=0) g.DrawLine(pen,left,Height-Px(51),Width-left,Height-Px(51));
       }
       int row=0;
       foreach(var item in lines) {
          int y=Px(97+extra+row++*25);
          TextRenderer.DrawText(g,item.Key,Font,new Rectangle(left,y,w/2,Px(25)),detail,flags);
          TextRenderer.DrawText(g,item.Value,Font,new Rectangle(left+w/2,y,w-w/2,Px(25)),ForeColor,flags|TextFormatFlags.Right);
       }
       TextRenderer.DrawText(g,version,Font,new Rectangle(left,Height-Px(43),w/2,Px(34)),detail,flags);
       if(copied) TextRenderer.DrawText(g,"Copied",Font,new Rectangle(Width-Px(156),Height-Px(43),Px(101),Px(34)),ForeColor,flags|TextFormatFlags.Right);
    }
 }
}
