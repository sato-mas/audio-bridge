using System;
using System.Net;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;

partial class Program {
 [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
 [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("avrt.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern IntPtr AvSetMmThreadCharacteristics(string task,ref uint index);
 [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
 [DllImport("avrt.dll",SetLastError=true)]
 static extern bool AvRevertMmThreadCharacteristics(IntPtr handle);
 static volatile bool quit;
 static string id;
 static int delay=20;
 static bool diagnostic, showStats;
 static int Peak(byte[] data,int bytes,int peak) {
    for(int i=0;i<bytes;i+=2) peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(data,i)));
    return peak;
 }
 static void CheckAudio() {
    byte[] ephemeral=BridgeKey.RandomBytes(32);
    diagnostic=true; showStats=true;
    using(UdpClient rx=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
    using(UdpClient tx=new UdpClient()) {
       tx.Connect((IPEndPoint)rx.Client.LocalEndPoint);
       Exception error=null;
       Thread worker=new Thread(delegate() {
          try { Run(true,tx,false,0,ephemeral); } catch(Exception ex){ error=ex; }
       });
       worker.Start();
       try { Run(false,rx,false,0,ephemeral); } finally { quit=true; worker.Join(); }
       if(error!=null) throw error;
    }
 }
 [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);
 static Device Select(Devices devices) {
    Device d;
    if(id==null) devices.GetDefaultAudioEndpoint(0,1,out d);
    else devices.GetDevice(id,out d);
    return d;
 }
 static string Id(Device d) { string s; d.GetId(out s); return s; }
 static void List() { Enumerate((Devices)new Enumerator(),delegate(string name,string key){Console.WriteLine("{0}\n  {1}",name,key);}); }
 static void Enumerate(Devices source,Action<string,string> add) {
    Collection list; int count;
    source.EnumAudioEndpoints(0,1,out list);
    list.Count(out count);
    for(int i=0;i<count;i++) {
       Device d; Properties p; Variant v;
       list.Item(i,out d); d.OpenPropertyStore(0,out p);
       Key k=new Key {fmt=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),pid=14};
       p.Value(ref k,out v);
       try { add(v.type==31?Marshal.PtrToStringUni(v.value):"Device",Id(d)); }
       finally { PropVariantClear(ref v); }
    }
    if(count==0) Console.WriteLine("No active playback devices.");
 }
 public const int Packet=960, Header=12;
 static void SendAudio(StreamBuffer stream,UdpClient udp,byte[] data,int length) {
    int before=stream.Packets;
    stream.Send(udp,data,length);
    if(stream.Packets!=before) Interlocked.Exchange(ref lastPacket,Stopwatch.GetTimestamp());
 }
 static void Run(bool send, UdpClient udp, bool probe, int generation=0,byte[] secret=null,bool autoBuffer=false,ReceiverSlot slot=null,Discovery discovery=null) {
    string prefix=slot==null?"":slot.Prefix;
    AudioQuality quality=slot==null?Program.quality:slot.Quality;
    bool fineTimer=timeBeginPeriod(1)==0;
    IntPtr mmcss=IntPtr.Zero;
    try {
       // Each capture or render worker owns its registration for this stream.
       if(!probe) {
          uint index=0;
          mmcss=AvSetMmThreadCharacteristics("Audio",ref index);
          string state=mmcss==IntPtr.Zero?"Unavailable (Win32 "+Marshal.GetLastWin32Error()+")":"Audio";
          if(quality!=null) quality.Mmcss=state;
          if(showStats) Console.WriteLine(prefix+(send?"Sender":"Receiver")+" MMCSS: "+state);
       }
       Devices devices=(Devices)new Enumerator();
       try {
          using(var channel=probe?null:new SecureAudio(secret,send,quality))
             RunAudio(send,udp,probe,generation,channel,autoBuffer,devices,slot,discovery);
       } finally { Marshal.ReleaseComObject(devices); }
    }
    finally {
       if(mmcss!=IntPtr.Zero) AvRevertMmThreadCharacteristics(mmcss);
       if(quality!=null) quality.Mmcss="Inactive";
       if(fineTimer) timeEndPeriod(1);
    }
 }
 static void RunAudio(bool send,UdpClient udp,bool probe,int generation,SecureAudio channel,bool autoBuffer,Devices devices,ReceiverSlot slot,Discovery discovery) {
    string prefix=slot==null?"":slot.Prefix;
    AudioQuality quality=slot==null?Program.quality:slot.Quality;
    Device dev=Select(devices);
    string current=Id(dev);
    Client c=null; object service=null, sessionControl=null;
    try {
       Guid iid=typeof(Client).GUID;
       dev.Activate(ref iid,23,IntPtr.Zero,out c);
       Format f=new Format {tag=1,channels=2,rate=48000,bytes=192000,align=4,bits=16};
       Guid sessionId=slot==null?Guid.Empty:slot.SessionId;
       c.Initialize(0,0x88000000u | (send?0x20000u:0),300000,0,ref f,ref sessionId);
       int capacity; c.Size(out capacity);
       iid=(send?typeof(Capture):typeof(Render)).GUID;
       c.Service(ref iid,out service);
       byte[] data=new byte[capacity*4];
       StreamBuffer stream=new StreamBuffer(delay,channel,autoBuffer) { Quality=quality };
       int senderSession=0;
       IPEndPoint peer=new IPEndPoint(IPAddress.Any,0);
       if(!send) {
          try {
             iid=typeof(AudioSession).GUID;
             c.Service(ref iid,out sessionControl);
             AudioSession session=(AudioSession)sessionControl;
             session.SetDisplayName(slot==null?"AudioBridge":slot.Name,IntPtr.Zero);
             session.SetIconPath(typeof(Program).Assembly.Location+","+(slot==null?0:slot.Number),IntPtr.Zero);
             if(slot!=null) {
                Guid groupId=slot.GroupId;
                session.SetGroupingParam(ref groupId,IntPtr.Zero);
             }
             if(slot!=null && showStats) {
                Guid group; string name,path;
                session.GetGroupingParam(out group);
                session.GetDisplayName(out name);
                session.GetIconPath(out path);
                Console.WriteLine(prefix+"Mixer: "+name+", group="+group+", icon="+path.Substring(path.LastIndexOf(',')+1));
             }
             if(probe) {
                string path; session.GetIconPath(out path);
                Console.WriteLine("Mixer icon: "+path);
             }
          } catch(COMException e) { Console.Error.WriteLine(prefix+"Mixer: "+e.Message); }
       }
       c.Start();
       if(slot==null) retrying=false; else slot.Retrying=false;
       Console.WriteLine(prefix+"{0} {1}, WASAPI buffer {2} frames",send?"Capture":"Render",current,capacity);
       Stopwatch timer=Stopwatch.StartNew();
       Stopwatch total=Stopwatch.StartNew();
       int peak=0, sample=0;
       int previousTick=Environment.TickCount;
       while(!quit) {
          // Also catch long suspensions when a power notification was missed.
          int now=Environment.TickCount;
          if(!probe && !diagnostic && (generation!=restartGeneration ||
             unchecked((uint)(now-previousTick))>=2000)) break;
          previousTick=now;
          int n; IntPtr ptr;
          if(quality!=null) quality.AudioLoop();
          if(send) {
             if(!probe){
                channel.Poll(udp);
                waitingForPeer=!channel.Ready;
                if(quality!=null && channel.SessionCount!=senderSession) {
                   senderSession=channel.SessionCount;
                   peak=0;
                   quality.NewSession((IPEndPoint)udp.Client.RemoteEndPoint);
                }
                if(!waitingForPeer) Volatile.Write(ref connectedGeneration,generation);
                if(stream.Rotate) break;
                if(channel.Failed) ReportAuthFailure(channel);
             }
             Capture input=(Capture)service;
             input.Next(out n);
             if(n>0) {
                int flags;
                input.GetBuffer(out ptr,out n,out flags,IntPtr.Zero,IntPtr.Zero);
                try {
                   if(quality!=null && n>0) quality.Captured();
                   if((flags&2)!=0) Array.Clear(data,0,n*4);
                   else Marshal.Copy(ptr,data,0,n*4);
                } finally { input.ReleaseBuffer(n); }
                if(showStats || quality!=null) peak=Peak(data,n*4,peak);
                if(!probe && channel.Ready) SendAudio(stream,udp,data,n*4);
                if(timer.ElapsedMilliseconds<1000) continue;
             }
          } else {
             Render output=(Render)service;
             int before=stream.Packets;
             int sessions=quality==null?0:quality.Sessions;
             for(int i=0;!probe && i<64 && udp.Available>0;i++){
                long start=quality==null?0:quality.Uptime.Elapsed.Ticks;
                byte[] datagram=udp.Receive(ref peer);
                if(discovery!=null && discovery.Handle(udp,datagram,peer)) continue;
                if(quality!=null) quality.UdpCompleted(start);
                channel.Receive(udp,datagram,peer,stream);
             }
             if(!probe && channel.Failed) ReportAuthFailure(channel,slot);
             if(quality!=null && sessions!=quality.Sessions) peak=0;
             if(stream.Packets!=before) {
                if(slot==null) Interlocked.Exchange(ref lastPacket,Stopwatch.GetTimestamp());
                else Interlocked.Exchange(ref slot.LastPacket,Stopwatch.GetTimestamp());
             }
             c.Padding(out n);
             n=Math.Min(capacity,720)-n;
             if(n>0) {
                stream.Read(data,n*4);
                if(showStats || quality!=null) peak=Peak(data,n*4,peak);
                if(diagnostic) {
                   // Measure received PCM but never feed it back to the speaker.
                   Array.Clear(data,0,n*4);
                   for(int j=0;j<n;j++,sample++) {
                      int t=sample-14400;
                      if(t<0 || t>=12000) continue;
                      short v=(short)(1500*Math.Sin(2*Math.PI*600*t/48000)*Math.Min(1,Math.Min(t,12000-t)/480.0));
                      data[4*j]=data[4*j+2]=(byte)v;
                      data[4*j+1]=data[4*j+3]=(byte)(v>>8);
                   }
                }
                output.GetBuffer(n,out ptr);
                try { Marshal.Copy(data,0,ptr,n*4); }
                finally { output.ReleaseBuffer(n,0); }
             }
          }
          if(probe && timer.ElapsedMilliseconds>=200) break;
          if(timer.ElapsedMilliseconds>=1000) {
             if(quality!=null) quality.AudioPeak=peak;
             if(quality!=null && !send) quality.PublishPlayback();
             if(showStats) Console.WriteLine(prefix+"{0} packets={1} peak={2}/32768 {3}",send?"TX":"RX",stream.Packets,peak,send?udp.Client.RemoteEndPoint.ToString():peer.ToString()+stream.Stats);
             stream.Packets=0; peak=0;
             if(diagnostic && total.ElapsedMilliseconds>=2000) break;
             timer.Restart();
             if(id==null) {
                Device active=Select(devices);
                try { if(Id(active)!=current) break; }
                finally { Marshal.ReleaseComObject(active); }
             }
          }
          Thread.Sleep(1);
       }
       c.Stop();
    } finally {
       if(sessionControl!=null) Marshal.ReleaseComObject(sessionControl);
       if(service!=null) Marshal.ReleaseComObject(service);
       if(c!=null) Marshal.ReleaseComObject(c);
       Marshal.ReleaseComObject(dev);
    }
 }
 static void ReportAuthFailure(SecureAudio channel,ReceiverSlot slot=null) {
    channel.Failed=false;
    long now=Stopwatch.GetTimestamp();
    if(now-(slot==null?Interlocked.Read(ref lastFailure):slot.LastFailure)>Stopwatch.Frequency)
       Console.Error.WriteLine((slot==null?"":slot.Prefix)+"Authentication failed.");
    if(slot==null) Interlocked.Exchange(ref lastFailure,now);
    else Interlocked.Exchange(ref slot.LastFailure,now);
 }
 static volatile bool retrying;
 static int restartGeneration;
 static int connectedGeneration, resumeCount;
 static void NetworkChanged(object sender,EventArgs e) {
    Interlocked.Increment(ref restartGeneration);
 }
 static void PowerChanged(object sender,PowerModeChangedEventArgs e) {
    if(e.Mode==PowerModes.Resume) {
       Interlocked.Increment(ref restartGeneration);
       Interlocked.Increment(ref resumeCount);
    }
 }
 // The audio worker owns the socket. Notifications only request a new stream.
 static void StreamAudio(Config config,UdpClient first,ReceiverSlot slot=null) {
    string prefix=slot==null?"":slot.Prefix;
    AudioQuality quality=slot==null?Program.quality:slot.Quality;
    byte[] secret=BridgeKey.Read(config.ProtectedKey);
    if(secret==null) throw new InvalidOperationException(BridgeKey.Missing);
    var discovery=config.Sender?null:new Discovery(secret,config);
    if(slot==null) {
       NetworkChange.NetworkAddressChanged+=NetworkChanged;
       SystemEvents.PowerModeChanged+=PowerChanged;
    }
    try {
       while(!quit) {
          int generation=Volatile.Read(ref restartGeneration);
          if(slot==null) {
             Interlocked.Exchange(ref lastPacket,0);
             Interlocked.Exchange(ref lastFailure,0);
             waitingForPeer=config.Sender;
          } else {
             Interlocked.Exchange(ref slot.LastPacket,0);
             Interlocked.Exchange(ref slot.LastFailure,0);
          }
          if(quality!=null) {
             quality.ClearStream();
             quality.LocalAddress=quality.Destination=null;
          }
          try {
             using(var udp=first??new UdpClient(slot!=null?slot.Port:config.Sender?0:config.Port)) {
                first=null;
                if(config.Sender) {
                   udp.Connect(config.Host,config.Port);
                   if(quality!=null) {
                      quality.LocalAddress=((IPEndPoint)udp.Client.LocalEndPoint).Address;
                      quality.Destination=((IPEndPoint)udp.Client.RemoteEndPoint).Address;
                   }
                }
                Run(config.Sender,udp,false,generation,secret,!config.Sender && config.AutoBuffer,slot,discovery);
             }
             if(slot==null) retrying=true; else slot.Retrying=true;
             continue;
          } catch(COMException e) {
             Console.Error.WriteLine(prefix+"WASAPI 0x{0:X}: {1}. Retrying...",e.ErrorCode,e.Message);
          } catch(SocketException e) {
             if(config.Sender && quality!=null) quality.SocketErrors++;
             Console.Error.WriteLine(prefix+"UDP {0}: {1}. Retrying...",e.SocketErrorCode,e.Message);
          }
          if(slot==null) retrying=true; else slot.Retrying=true;
          for(int i=0;i<15 && !quit && generation==Volatile.Read(ref restartGeneration);i++) Thread.Sleep(100);
       }
    } finally {
       Array.Clear(secret,0,secret.Length);
       if(slot==null) {
          SystemEvents.PowerModeChanged-=PowerChanged;
          NetworkChange.NetworkAddressChanged-=NetworkChanged;
       }
       if(first!=null) first.Dispose();
    }
 }
 [DllImport("kernel32.dll")] static extern bool AttachConsole(uint processId);
 [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int handle);
 [DllImport("kernel32.dll")] static extern bool SetStdHandle(int handle,IntPtr value);
 [DllImport("kernel32.dll")] static extern uint GetFileType(IntPtr handle);
 static bool AttachCli() {
    // Preserve redirected stdout/stderr when attaching to an interactive shell.
    IntPtr input=GetStdHandle(-10), output=GetStdHandle(-11), error=GetStdHandle(-12);
    bool saveIn=GetFileType(input)==1 || GetFileType(input)==3;
    bool saveOut=GetFileType(output)==1 || GetFileType(output)==3;
    bool saveError=GetFileType(error)==1 || GetFileType(error)==3;
    bool attached=AttachConsole(uint.MaxValue);
    if(saveIn) SetStdHandle(-10,input);
    if(saveOut) SetStdHandle(-11,output);
    if(saveError) SetStdHandle(-12,error);
    return attached;
 }
 static string QuitName {
    get {
#if TEST_PROFILE
       // Shared by child processes of this test build, including tray replacements.
       return @"Local\AudioBridge.Test.Quit."+typeof(Program).Module.ModuleVersionId;
#else
       using(var user=System.Security.Principal.WindowsIdentity.GetCurrent())
          return @"Local\AudioBridge.Quit."+user.User.Value;
#endif
    }
 }
 static int RequestQuit() {
    EventWaitHandle signal;
    if(!EventWaitHandle.TryOpenExisting(QuitName,out signal)) {
       Console.WriteLine("No running AudioBridge instance.");
       return 0;
    }
    using(signal) signal.Set();
    Console.WriteLine("Quit requested for all AudioBridge instances in this session.");
    return 0;
 }
 static void StopForUninstall(string name,int timeout) {
    var timer=Stopwatch.StartNew();
    EventWaitHandle signal;
    while(EventWaitHandle.TryOpenExisting(name,out signal)) {
       using(signal) signal.Set();
       if(timer.ElapsedMilliseconds>=timeout)
          throw new TimeoutException("AudioBridge is still running. Close it and retry. Settings were preserved.");
       Thread.Sleep(100);
    }
 }
 static int Uninstall() {
    const string prompt="Stop all AudioBridge instances in this Windows session, disable startup and delete your saved settings?\n\nUnsaved changes will be lost. The EXE and firewall rules will remain.";
    if(System.Windows.Forms.MessageBox.Show(prompt,"Uninstall AudioBridge",
       System.Windows.Forms.MessageBoxButtons.YesNo,System.Windows.Forms.MessageBoxIcon.Warning,
       System.Windows.Forms.MessageBoxDefaultButton.Button2)!=System.Windows.Forms.DialogResult.Yes) return 2;
    StopForUninstall(QuitName,10000);
    Config.RemoveUserSettings();
    System.Windows.Forms.MessageBox.Show("Startup and settings removed. You can now delete AudioBridge.exe.","AudioBridge");
    return 0;
 }
 static EventWaitHandle ListenForQuit() {
    return new EventWaitHandle(false,EventResetMode.ManualReset,QuitName);
 }
 static void ReadQuitKey() {
    try {
       while(!quit) {
          int key=Console.IsInputRedirected?Console.In.Read():Console.ReadKey(true).KeyChar;
          if(key<0) return;
          if(key=='q' || key=='Q') { quit=true; return; }
       }
    } catch(System.IO.IOException) { }
      catch(InvalidOperationException) { }
 }
 static void PrintHelp() {
    Console.WriteLine("AudioBridge "+BuildInfo.Version);
    Console.WriteLine(@"
Usage
  AudioBridge.exe                         Start in the tray with saved settings
  AudioBridge.exe send --host ADDRESS [options]
  AudioBridge.exe receive [options]
  AudioBridge.exe key generate|copy|set|status

Streaming options
  --host ADDRESS    Receiver IPv4 address or host name (required for send)
  --port PORT       One UDP port for send or receive (1-65535, default 5000).
  --port P1,P2,P3   Receive on two or three distinct ports, one per sender.
  --buffer-ms auto  Adjust each receive buffer independently (default).
  --buffer-ms N     Use a fixed 5-500 ms buffer for all receive ports.
  --device ID       Use this playback device instead of the Windows default.
  --stats           Print statistics every second. Cannot be used with --tray.
  --tray            Run in the tray. If already running, open Settings instead.

Security Key
  Both modes require the same saved key on all PCs. Run key generate and
  key copy on one PC, then key set on each other PC. Paste at the prompt.
  Use key status to check the saved key. Restart streams after key changes.

Other commands
  devices           List playback devices and IDs.
  check             Play a test tone and check local audio transfer.
  probe             Test capture and playback devices briefly.
  test              Run audio and UDP self-tests.
  quit              Stop all your AudioBridge instances in this session.
  uninstall         Confirm stopping AudioBridge and removing settings,
                    the key and startup registration. Alias: --uninstall.
                    The EXE and firewall rules remain.
  --version         Show the version.
  --license         Show the license.
  --help, help      Show this help.

PowerShell examples (choose one per instance)
  .\AudioBridge.exe send --host 192.168.1.20 --port 5000 --tray
  .\AudioBridge.exe receive --port 5000,5001,5002 --stats | Out-Host
  .\AudioBridge.exe receive --buffer-ms 20 --tray

When prompted, press Q to stop just that console stream.");
 }
 [STAThread]
 static int Main(string[] args) {
    bool uninstall=args.Length==1 && (args[0]=="uninstall" || args[0]=="--uninstall");
    bool gui=uninstall || args.Length==0 || Array.IndexOf(args,"--tray")>=0;
    try {
       if(uninstall) return Uninstall();
       if(args.Length==0) { RunTray(null); return 0; }
       bool attached=!gui && AttachCli();
       if(args.Length==1 && args[0]=="quit") return RequestQuit();
       if(args.Length==1 && args[0]=="--version") { Console.WriteLine("AudioBridge "+BuildInfo.Version); return 0; }
       if(args[0]=="--license") {
          using(var reader=new System.IO.StreamReader(typeof(Program).Assembly.GetManifestResourceStream("AudioBridge.LICENSE")))
             Console.Write(reader.ReadToEnd());
          return 0;
       }
       if(args[0]=="test"){ StreamBuffer.Test(); return 0; }
       string cmd=args[0];
#if TRAY_TEST
       if(cmd=="test-event"){ Console.WriteLine(QuitName); return 0; }
       if(cmd=="test-packet"){
          var c=Config.Load();
          using(var tx=new UdpClient())
          using(var channel=new SecureAudio(BridgeKey.Read(c.ProtectedKey),true)){
             tx.Connect(IPAddress.Loopback,args.Length==2?int.Parse(args[1]):c.Port);
             if(!SpinWait.SpinUntil(delegate{channel.Poll(tx);return channel.Ready;},2000)) return 1;
             new StreamBuffer(20,channel).Send(tx,new byte[Packet],Packet);
          }
          return 0;
       }
#endif
       if(cmd=="key") return BridgeKey.Command(args);
       if(cmd=="devices"){ List(); return 0; }
       if(cmd=="check"){ CheckAudio(); return 0; }
       if(cmd=="probe"){ Run(true,null,true); Run(false,null,true); return 0; }

       bool send=cmd=="send";
       if(!send && cmd!="receive") {
          PrintHelp();
          return cmd=="help"||cmd=="--help"?0:1;
       }
       bool tray=false,autoBuffer=!send;
       int[] ports={5000}; string host=null;
       for(int i=1;i<args.Length;i++) {
          if(args[i]=="--tray") { tray=true; continue; }
          if(args[i]=="--stats") { showStats=true; continue; }
          if(i+1>=args.Length) throw new ArgumentException("Missing value: "+args[i]);
          string v=args[i+1];
          if(args[i]=="--port") ports=ParsePorts(v,send);
          else if(args[i]=="--device") id=v;
          else if(send && args[i]=="--host") host=v;
          else if(!send && args[i]=="--buffer-ms") {
             autoBuffer=string.Equals(v,"auto",StringComparison.OrdinalIgnoreCase);
             if(!autoBuffer && !int.TryParse(v,out delay)) throw new ArgumentException("Use --buffer-ms auto or 5-500.");
          }
          else throw new ArgumentException("Unknown option: "+args[i]);
          i++;
       }
       int port=ports[0];
       if(delay<5||delay>500||(send && string.IsNullOrWhiteSpace(host))) throw new ArgumentException("Check host, port (1-65535), buffer (5-500 ms)");
       if(tray && showStats) throw new ArgumentException("--stats requires console mode. Remove --tray or --stats.");

       var config=new Config {Sender=send,Host=host,Port=port,DeviceId=id,BufferMs=delay,AutoBuffer=autoBuffer};
       if(ports.Length>1) config.Port2=ports[1];
       if(ports.Length>2) config.Port3=ports[2];
       config.Validate();
       var saved=Config.Load();
       if(autoBuffer && saved!=null) config.BufferMs=saved.BufferMs;
       config.ProtectedKey=saved==null?null:saved.ProtectedKey;
       if(BridgeKey.Read(config.ProtectedKey)==null) throw new InvalidOperationException(BridgeKey.Missing);
       if(tray) {
          config.RestoreOtherMode(saved);
          RunTray(config);
          return 0;
       }
       using(var stop=ListenForQuit())
       using(UdpClient udp=ports.Length>1?null:new UdpClient(send?0:port)) {
          if(attached) Console.CancelKeyPress+=(s,e)=>{ e.Cancel=true; quit=true; };
          // A GUI executable may already have returned the interactive prompt.
          // Read terminal keys only with a waiting output pipeline.
          bool keys=GetFileType(GetStdHandle(-10))==3 ||
                    (attached && !Console.IsInputRedirected && GetFileType(GetStdHandle(-11))==3);
          Console.WriteLine("UDP {0}. {1}",string.Join(",",ports),keys?"Press Q to quit.":"Run AudioBridge.exe quit to stop.");
          if(keys) new Thread(ReadQuitKey) { IsBackground=true }.Start();
          var watch=ThreadPool.RegisterWaitForSingleObject(stop,delegate { quit=true; },null,Timeout.Infinite,true);
          try {
             if(send) RunSenderWithNotifications(config,udp);
             else if(ports.Length>1) RunReceivers(config);
             else StreamAudio(config,udp);
          }
          finally { watch.Unregister(null); }
       }
       return 0;
    } catch(Exception e){
       if(gui) System.Windows.Forms.MessageBox.Show(e.Message,"AudioBridge");
       else Console.Error.WriteLine(e.Message);
       return 1;
    }
 }
}

// Receiver only. Count distinct playback shortages after packets resume, never idle time.
sealed class AdaptiveBuffer {
 public const int Initial=20,Minimum=10,Maximum=80;
 const int Growth=10,Reduction=5;
 const int Window=30000,Cooldown=10000,Stable=120000,StableAfterGrowth=300000;
 bool hasGrown;
 public int Target { get; private set; }
 public AdaptiveBuffer() { Target=Initial; }
 long stableSince=-1,firstShortage=-1,nextIncrease;
 public void Observe(long now,bool newSession,bool paused,bool shortage,bool stable) {
    if(newSession || paused) {
       if(newSession) { Target=Initial; nextIncrease=0; hasGrown=false; }
       firstShortage=stableSince=-1;
       return;
    }
    if(shortage) {
       stableSince=-1;
       if(now<nextIncrease) return;
       if(firstShortage<0 || now-firstShortage>Window) { firstShortage=now; return; }
       Target=Math.Min(Maximum,Target+Growth);
       hasGrown=true;
       firstShortage=-1;
       nextIncrease=now+Cooldown;
    } else if(!stable) stableSince=-1;
    else if(stableSince<0) stableSince=now;
    else if(now-stableSince>=(hasGrown?StableAfterGrowth:Stable)) {
       Target=Math.Max(Minimum,Target-Reduction);
       stableSince=now;
    }
 }
}

class StreamBuffer {
 const int P=Program.Packet,H=Program.Header;
 readonly byte[] packet=new byte[P+H];
 readonly byte[] ring;
 int target;
 readonly AdaptiveBuffer adaptive;
 readonly Stopwatch adjustmentTime;
 bool shortage;
 public int Packets;
 public AudioQuality Quality;
 int used,head,count,seq,session,expected;
 bool initialized,playing;
 readonly Stopwatch age=new Stopwatch();
 readonly SecureAudio channel;
 public bool Rotate {get{return seq>=int.MaxValue-65536;}}
 public StreamBuffer(int ms,SecureAudio transport=null,bool autoBuffer=false) {
    channel=transport;
    if(autoBuffer) {
       adaptive=new AdaptiveBuffer();
       adjustmentTime=Stopwatch.StartNew();
       ms=adaptive.Target;
    }
    target=ms*192;
    ring=new byte[(autoBuffer?AdaptiveBuffer.Maximum:ms)*192+19200];
    packet[0]=65; packet[1]=66; packet[2]=50; packet[3]=0;
    BitConverter.GetBytes(Guid.NewGuid().GetHashCode()).CopyTo(packet,4);
 }
 public void Send(UdpClient udp,byte[] src,int length) {
    for(int i=0;i<length;) {
       int n=Math.Min(length-i,P-used);
       Buffer.BlockCopy(src,i,packet,H+used,n);
       used+=n; i+=n;
       if(used==P) {
          BitConverter.GetBytes(seq++).CopyTo(packet,8);
          if(seq<=0) throw new InvalidOperationException("Audio sequence exhausted.");
          channel.Send(udp,packet,Quality); Packets++;
          if(Quality!=null) Quality.PacketCompleted();
          used=0;
       }
    }
 }
 void Append(byte[] data) {
    if(count+P>ring.Length) Skip(P);
    int tail=(head+count)%ring.Length;
    int first=Math.Min(P,ring.Length-tail);
    if(data==null) {
       Array.Clear(ring,tail,first); Array.Clear(ring,0,P-first);
    } else {
       Buffer.BlockCopy(data,H,ring,tail,first);
       Buffer.BlockCopy(data,H+first,ring,0,P-first);
    }
    count+=P;
 }
 void Skip(int n){ head=(head+n)%ring.Length; count-=n; }
 public void Push(byte[] data,IPEndPoint peer=null) {
    PushAt(data,peer,adaptive==null?0:adjustmentTime.ElapsedMilliseconds);
 }
 void PushAt(byte[] data,IPEndPoint peer,long now) {
    if(data.Length!=P+H || BitConverter.ToInt32(data,0)!=0x324241) return;
    int s=BitConverter.ToInt32(data,4), number=BitConverter.ToInt32(data,8);
    int gap=unchecked(number-expected);
    bool newSession=!initialized || session!=s;
    bool reset=newSession || age.ElapsedMilliseconds>250 || gap>10;
    if(adaptive!=null && (newSession || gap>=0)) {
       adaptive.Observe(now,newSession,age.ElapsedMilliseconds>=250,
                        shortage,playing && gap==0 && !reset);
       shortage=false;
       target=adaptive.Target*192;
    }
    if(Quality!=null && (newSession || gap>=0)) {
       if(newSession) Quality.NewSession(peer);
       else if(peer!=null) Quality.Peer=peer;
       Quality.Incoming(newSession?0:gap,age.Elapsed.TotalMilliseconds,reset);
       // Attribute the shortage that triggered growth to the previous target.
       if(adaptive!=null) Quality.AutoTarget=adaptive.Target;
    }
    if(reset) {
       initialized=true; session=s; count=head=0; playing=false; ResetClock();
    } else {
       if(gap<0) return;
       while(gap-->0) Append(null);
    }
    Packets++; age.Restart();
    expected=unchecked(number+1);
    Append(data);
    // Lowering the target must never discard queued audio. Retain a separate overflow limit.
    int limit=(adaptive==null?target:AdaptiveBuffer.Maximum*192)+5760;
    if(count>limit) {
       while(count>limit) Skip(P);
       ResetClock();
    }
 }
 // Stereo frames at 48 kHz. A 16-tap windowed sinc uses eight frames of
 // fixed delay so interpolation never needs data from the next datagram.
 const int Phases=512, Taps=16;
 static readonly float[] kernels=BuildKernels();
 static float[] BuildKernels() {
    var table=new float[Phases*Taps];
    for(int p=0;p<Phases;p++) {
       double sum=0;
       for(int i=0;i<Taps;i++) {
          double x=Math.PI*(i-7-p/(double)Phases);
          double w=0.42+0.5*Math.Cos(x/8)+0.08*Math.Cos(x/4);
          double k=x==0?1:w*Math.Sin(x)/x;
          table[p*Taps+i]=(float)k;
          sum+=k;
       }
       for(int i=0;i<Taps;i++) table[p*Taps+i]/=(float)sum;
    }
    return table;
 }
 double phase,filteredMs,integral,ppm;
 int history;
 public string Stats {
    get { return (adaptive==null?"":" auto="+adaptive.Target+"ms")+string.Format(" buffer={0:F1}ms correction={1:+0;-0;0}ppm",count/192.0,ppm); }
 }
 void ResetClock() {
    phase=filteredMs=integral=ppm=0;
    history=0;
 }
 static double Limit(double x) { return Math.Max(-500,Math.Min(500,x)); }
 // Filter bursty packet arrivals over 1.5 seconds. The proportional term
 // steers the queue back to its target, the integral learns steady drift.
 double Rate(double errorMs,double seconds) {
    filteredMs+=(errorMs-filteredMs)*seconds/(1.5+seconds);
    double candidate=integral+filteredMs*seconds*2;
    double control=filteredMs*150+candidate;
    if(Math.Abs(control)<=500 || control*filteredMs<0) integral=Limit(candidate);
    ppm=Limit(filteredMs*150+integral);
    return 1+ppm*0.000001;
 }
 static void WriteSample(byte[] dst,int pos,double value) {
    int v=(int)Math.Round(value);
    v=Math.Max(-32768,Math.Min(32767,v));
    dst[pos]=(byte)v; dst[pos+1]=(byte)(v>>8);
 }
 void Interpolate(byte[] dst,int pos,int frame,double fraction) {
    int kernel=(int)(fraction*Phases)*Taps;
    int first=Math.Max(0,Taps-1-frame-history);
    int offset=head+(frame+first-Taps+1)*4;
    if(offset<0) offset+=ring.Length;
    if(offset>=ring.Length) offset-=ring.Length;
    double left=0,right=0;
    for(int i=first;i<Taps;i++) {
       double k=kernels[kernel+i];
       left+=k*(short)(ring[offset]|ring[offset+1]<<8);
       right+=k*(short)(ring[offset+2]|ring[offset+3]<<8);
       offset+=4;
       if(offset==ring.Length) offset=0;
    }
    WriteSample(dst,pos,left); WriteSample(dst,pos+2,right);
 }
 public void Read(byte[] dst,int length) {
    // Keep at least one packet in reserve for short buffer settings.
    int reserve=Math.Min(length,1920)+P;
    int goal=Math.Max(target,reserve);
    if(!playing && count<goal) {
       if(Quality!=null) Quality.Render(count,ppm,length/4,true);
       Array.Clear(dst,0,length); return;
    }
    playing=true;
    // An extra millisecond of headroom absorbs fractional drift at the packet boundary.
    int desired=Math.Max(target,reserve+192);
    double rate=Rate((count-desired)/192.0,length/192000.0);
    int frames=count/4, written=0;
    double cursor=phase;
    while(written<length && (int)cursor<frames) {
       int index=(int)cursor;
       Interpolate(dst,written,index,cursor-index);
       cursor+=rate;
       written+=4;
    }
    int consumed=Math.Min(frames,(int)cursor);
    Skip(consumed*4);
    history=Math.Min(Taps-1,history+consumed);
    phase=cursor-consumed;
    if(Quality!=null) Quality.Render(count,ppm,(length-written)/4,false);
    if(written<length || phase>=1) {
       if(adaptive!=null && written<length) shortage=true;
       Array.Clear(dst,written,length-written);
       playing=false;
       ResetClock();
    }
 }
 static void TestDrift(int drift) {
    // Accelerated one-hour run: 10 ms render periods and 5 ms UDP packets.
    // Exercise the actual controller, with a one-packet delay every 37 ticks.
    var b=new StreamBuffer(20);
    double queued=960,low=double.MaxValue,high=0,total=0;
    long received=0;
    for(int tick=0;tick<360000;tick++) {
       long due=(long)Math.Floor(tick*2*(1+drift*1e-6)+0.5);
       if(tick>0 && tick%37==0) due--;
       queued+=(due-received)*240;
       received=due;
       double rate=b.Rate((queued-960)/48,0.01);
       low=Math.Min(low,queued/48);
       high=Math.Max(high,queued/48);
       queued-=480*rate;
       if(tick>=300000) total+=b.ppm;
    }
    double mean=total/60000;
    Console.WriteLine("Drift {0} ppm: queue {1:F2}-{2:F2} ms, mean correction {3:F2} ppm",drift,low,high,mean);
    if(low<10.01 || high>45 || Math.Abs(mean-drift)>10) throw new Exception("Clock instability");
 }
 static void TestPcmDrift(int ms,int drift) {
    var b=new StreamBuffer(ms);
    byte[] packet=(byte[])b.packet.Clone(), output=new byte[1920];
    // 1 kHz aligns with each 5 ms packet. Compare the actual PCM against
    // the continuous waveform at the fractional source position.
    double omega=Math.PI/24;
    for(int j=0;j<240;j++) WriteSample(packet,H+j*4,16000*Math.Sin(omega*j));
    int seq=0;
    for(int tick=0;tick<3000;tick++) {
       int due=Math.Max(ms/5,3)+(int)Math.Floor(tick*2*(1+drift*1e-6)+0.5);
       while(seq<due) {
          BitConverter.GetBytes(seq++).CopyTo(packet,8);
          b.Push(packet);
       }
       double start=seq*240-b.count/4+b.phase-8;
       b.Read(output,output.Length);
       if(!b.playing) throw new Exception("PCM drift underrun "+tick+" "+ms+" "+drift+" "+(seq*240-start-8));
       for(int i=16;i<480;i+=17) {
          double expected=16000*Math.Sin(omega*(start+i*(1+b.ppm*1e-6)));
          if(Math.Abs(BitConverter.ToInt16(output,4*i)-expected)>12 || BitConverter.ToInt16(output,4*i+2)!=0)
             throw new Exception("PCM phase or channel error");
       }
    }
    Console.WriteLine("PASS: {0} ms, {1} ppm, 30 s PCM",ms,drift);
 }
 static void TestInterpolation() {
    foreach(int direction in new[]{-1,1}) {
       var b=new StreamBuffer(20);
       byte[] p=(byte[])b.packet.Clone(), dst=new byte[1920];
       int seq=0;
       for(int tick=0;tick<1200;tick++) {
          int due=4+tick*2+(tick>=5?direction:0);
          while(seq<due) {
             BitConverter.GetBytes(seq++).CopyTo(p,8);
             for(int j=H;j<p.Length;j+=4) {
                WriteSample(p,j,12000);
                WriteSample(p,j+2,-7000);
             }
             b.Push(p);
          }
          b.Read(dst,dst.Length);
          if(!b.playing) throw new Exception("Unexpected underflow");
          for(int i=tick==0?64:0;i<dst.Length;i+=4)
             if(BitConverter.ToInt16(dst,i)!=12000 || BitConverter.ToInt16(dst,i+2)!=-7000)
                throw new Exception("Stereo interpolation mismatch");
       }
       if(direction*b.ppm<=0) throw new Exception("Wrong correction direction");
       for(int i=0;i<6;i++) b.Read(dst,dst.Length);
       if(b.playing || b.phase!=0 || b.ppm!=0) throw new Exception("Reset failure");
    }
    Console.WriteLine("PASS: stereo interpolation, wraparound, underrun reset");
 }
 static void TestAutoBuffer() {
    var auto=new AdaptiveBuffer();
    auto.Observe(0,true,false,false,false);
    auto.Observe(1,false,false,true,false);
    auto.Observe(30002,false,false,true,false);
    if(auto.Target!=20) throw new Exception("Single shortages triggered growth");
    auto.Observe(30003,false,true,true,false);
    auto.Observe(30004,false,false,true,false);
    if(auto.Target!=20) throw new Exception("Pause triggered growth");
    auto.Observe(60004,false,false,true,false);
    auto.Observe(61000,false,false,true,false);
    auto.Observe(70003,false,false,true,false);
    if(auto.Target!=30) throw new Exception("Auto growth or cooldown");
    for(int i=0;i<15;i++) {
       auto.Observe(70004+i*12000,false,false,true,false);
       auto.Observe(71004+i*12000,false,false,true,false);
       if(i==0 && auto.Target!=40) throw new Exception("Cooldown must end after 10 seconds");
    }
    if(auto.Target!=80) throw new Exception("Auto maximum");
    auto.Observe(250000,false,true,true,false);
    auto.Observe(260000,false,false,false,true);
    auto.Observe(559999,false,false,false,true);
    if(auto.Target!=80) throw new Exception("Premature shrink");
    auto.Observe(560000,false,false,false,true);
    if(auto.Target!=75) throw new Exception("Stable shrink");
    auto.Observe(859999,false,false,false,true);
    if(auto.Target!=75) throw new Exception("Repeated shrink must also wait 300 seconds");
    for(int i=1;i<=15;i++) auto.Observe(560000+i*300000,false,false,false,true);
    if(auto.Target!=10) throw new Exception("Auto minimum");
    auto.Observe(5100000,true,false,false,false);
    if(auto.Target!=20) throw new Exception("Auto session reset");
    auto.Observe(5100001,false,false,false,true);
    auto.Observe(5220000,false,false,false,true);
    if(auto.Target!=20) throw new Exception("Premature initial shrink");
    auto.Observe(5220001,false,false,false,true);
    if(auto.Target!=15) throw new Exception("New session must restore 120 second shrink");

    // Drive the real PCM path without tray statistics, as in console mode.
    var b=new StreamBuffer(500,null,true);
    byte[] data=(byte[])b.packet.Clone(),outPcm=new byte[1920];
    int seq=0;
    for(int i=0;i<2;i++) {
       while(b.count<4*P) { BitConverter.GetBytes(seq++).CopyTo(data,8); b.Push(data); }
       for(int j=0;j<4;j++) b.Read(outPcm,outPcm.Length);
       BitConverter.GetBytes(seq++).CopyTo(data,8); b.Push(data);
       if(b.target!=(i==0?20:30)*192) throw new Exception("Auto refill threshold");
    }
    // Simulate 245 seconds of continuous playback across two target reductions.
    b=new StreamBuffer(37,null,true) { Quality=new AudioQuality() };
    seq=0;
    for(int tick=0;tick<24500;tick++) {
       while(seq<4+2*tick) {
          int before=b.count;
          BitConverter.GetBytes(seq++).CopyTo(data,8); b.PushAt(data,null,tick*10L);
          if(b.count!=before+P) throw new Exception("Auto shrink lost audio");
       }
       b.Read(outPcm,outPcm.Length);
       if(!b.playing || Math.Abs(b.ppm)>500) throw new Exception("Auto interrupted stable playback");
    }
    if(b.Quality.AutoTarget!=10 || b.Quality.Underruns!=0 || b.Quality.AutoHistory.Decreases!=2)
       throw new Exception("Auto playback target");
    Console.WriteLine("PASS: Auto buffer growth, cooldown, pause, shrink, bounds, session reset and PCM refill");
 }
 public static void Test() {
    TestAutoBuffer();
    TestInterpolation();
    foreach(int ms in new[]{5,10,20}) foreach(int d in new[]{-300,300}) TestPcmDrift(ms,d);
    foreach(int drift in new[]{-300,-100,0,100,300}) TestDrift(drift);
    using(UdpClient rx=new UdpClient(new IPEndPoint(IPAddress.Loopback,0)))
    using(UdpClient tx=new UdpClient()) {
       rx.Client.ReceiveTimeout=2000;
       tx.Connect((IPEndPoint)rx.Client.LocalEndPoint);
       IPEndPoint ep=null;
       byte[] secret=BridgeKey.RandomBytes(32);
       var authStats=new AudioQuality();
       var txStats=new AudioQuality();
       using(var sender=new SecureAudio(secret,true,txStats))
       using(var receiver=new SecureAudio(secret,false,authStats))
       using(var wrong=new SecureAudio(BridgeKey.RandomBytes(32),false,authStats)){
       StreamBuffer b=new StreamBuffer(20,sender);
       tx.Client.ReceiveTimeout=2000;
       sender.Poll(tx);
       var hello=rx.Receive(ref ep);
       receiver.ControlMessage(rx,new byte[hello.Length],ep);
       if(authStats.ControlReceived!=0) throw new Exception("Malformed control counted");
       wrong.Receive(rx,hello,ep,b);
       if(authStats.ControlReceived!=1 || authStats.ControlSent!=0) throw new Exception("Rejected control counts");
       if(!wrong.Failed) throw new Exception("Wrong key accepted");
       if(authStats.ControlAuthFailures!=1 || authStats.AudioAuthFailures!=0) throw new Exception("Control failure count");
       receiver.Receive(rx,hello,ep,b);
       var answer=tx.Receive(ref ep);
       sender.ControlMessage(tx,answer,ep);
       if(!sender.Ready) throw new Exception("Handshake failed");
       txStats.NewSession(ep);
       if(txStats.ControlSent!=1 || txStats.ControlReceived!=1 || authStats.ControlSent!=1 || authStats.ControlReceived!=2)
          throw new Exception("Handshake traffic counts");
       byte[] src=new byte[P*4],dst=new byte[src.Length];
       Random r=new Random(7);
       byte[] tail=new byte[32];
       for(int j=0;j<100;j++) {
          r.NextBytes(src); b.Send(tx,src,src.Length);
          for(int i=0;i<4;i++) {
             byte[] p=rx.Receive(ref ep);
             if(j==0 && i==0){
                if(p.Length!=P+H+16) throw new Exception("Unexpected encrypted packet size");
                using(var restarted=new SecureAudio(secret,false)){
                   restarted.Receive(rx,hello,ep,b);
                   IPEndPoint discard=null;
                   tx.Receive(ref discard);
                   restarted.Receive(rx,p,ep,b);
                   if(!restarted.Failed || b.Packets!=4) throw new Exception("Previous session accepted");
                }
                p[H]^=1; receiver.Receive(rx,p,ep,b); p[H]^=1;
                if(!receiver.Failed || b.Packets!=4) throw new Exception("Authentication check failed");
             }
             if(j!=1 || i!=1) {
                int before=b.Packets;
                receiver.Receive(rx,p,ep,b); receiver.Receive(rx,p,ep,b);
                if(b.Packets!=before+1) throw new Exception("Replay check failed");
                if(authStats.ControlAuthFailures!=1 || authStats.AudioAuthFailures!=1) throw new Exception("Audio failure count");
             }
             else Array.Clear(src,P,P);
          }
          b.Read(dst,dst.Length);
          for(int i=0;i<src.Length;i++) if((i<32?tail[i]:src[i-32])!=dst[i]) throw new Exception("PCM mismatch");
          Buffer.BlockCopy(src,src.Length-32,tail,0,32);
       }
       }
       Console.WriteLine("PASS: encrypted handshake, wrong key, tampering, replay, 400 UDP packets, PCM, loss, duplicates, ring wrap");
    }
 }
}
