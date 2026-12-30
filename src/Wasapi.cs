using System;
using System.Runtime.InteropServices;

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
class Enumerator {}
[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
 void EnumAudioEndpoints(int flow,int state,out Collection list);
 void GetDefaultAudioEndpoint(int flow,int role,out Device device);
 void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id,out Device device);
}
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Collection {
 void Count(out int n);
 void Item(int index,out Device d);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {
 void Activate(ref Guid iid,int context,IntPtr args,out Client client);
 void OpenPropertyStore(int access,out Properties props);
 void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[StructLayout(LayoutKind.Sequential)]
struct Key { public Guid fmt; public int pid; }
[StructLayout(LayoutKind.Explicit,Size=24)]
struct Variant { [FieldOffset(0)] public ushort type; [FieldOffset(8)] public IntPtr value; }
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Properties {
 void Count(out int n);
 void At(int i,out Key k);
 void Value(ref Key k,out Variant v);
}
[StructLayout(LayoutKind.Sequential,Pack=2)]
struct Format { public short tag,channels; public int rate,bytes; public short align,bits,extra; }
[ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Client {
 void Initialize(int mode,uint flags,long duration,long period,ref Format format,ref Guid session);
 void Size(out int frames);
 void Latency(out long duration);
 void Padding(out int frames);
 void Supported();
 void Mix();
 void Period();
 void Start();
 void Stop();
 void Reset();
 void Event();
 void Service(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)] out object obj);
}
[ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Capture {
 void GetBuffer(out IntPtr data,out int frames,out int flags,IntPtr pos,IntPtr time);
 void ReleaseBuffer(int frames);
 void Next(out int frames);
}
[ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Render {
 void GetBuffer(int frames,out IntPtr data);
 void ReleaseBuffer(int frames,int flags);
}

[ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface AudioSession {
 void GetState(out int state);
 void GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
 void SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string name,IntPtr context);
 void GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);
 void SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string path,IntPtr context);
 void GetGroupingParam(out Guid group);
 void SetGroupingParam(ref Guid group,IntPtr context);
}
