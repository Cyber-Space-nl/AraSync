using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace AraSync {
[ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class EnumAudio {}
[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IEnumAudio { void Enumerate(int flow, uint mask, out ICollection list); }
[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ICollection { void Count(out uint count); void Item(uint index,out IDevice dev); }
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice {
 void Activate(ref Guid iid, uint cls, IntPtr param, [MarshalAs(UnmanagedType.IUnknown)] out object api);
 void Props(int t,out IntPtr p);
 void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
 void State(out uint state);
}
[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IVolume {
 void a();void b();void c();void d();void e();void f();void g();
 void h();void i();void j();void k();
 void SetMute([MarshalAs(UnmanagedType.Bool)]bool mute,IntPtr context);
 void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
}
sealed class Device : IDisposable, IMicrophone {
 [StructLayout(LayoutKind.Sequential)] struct Key { public Guid id;public uint pid; }
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node,string id,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_DevNode_PropertyW(uint node,ref Key key,out uint type,out Guid value,ref uint length,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_List_SizeW(out uint len,ref Guid cls,string id,uint flags);
 [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid cls,string id,[Out] char[] list,uint len,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,uint share, IntPtr sec, uint disp, uint flags,IntPtr tmpl);
 [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle fd,out IntPtr d);
 [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr d);
 [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr d, [Out]ushort[] caps);
 static Guid Container(string id) {
    var key=new Key{id=new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"),pid=2};
    uint node,type,size=16;Guid guid;
    if(CM_Locate_DevNodeW(out node,id,0)!=0 ||
       CM_Get_DevNode_PropertyW(node,ref key,out type,out guid,ref size,0)!=0 || type!=13 || size!=16)return Guid.Empty;
    return guid;
 }
 public static string PathForAra(){
    var cls=new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");
    uint n;
    if(CM_Get_Device_Interface_List_SizeW(out n,ref cls,null,0)!=0||n>1048576)throw new IOException();
    var buf=new char[n];
    if(CM_Get_Device_Interface_ListW(ref cls,null,buf,n,0)!=0)throw new IOException();
    var paths=new string(buf).Split('\0').Where(s=>s.StartsWith(@"\\?\HID#VID_0ECB&PID_2057&MI_03#",StringComparison.OrdinalIgnoreCase)).ToArray();
    if(paths.Length!=1)throw new IOException("Sluit precies één AKG Ara aan.");
    return paths[0];
 }
 IDevice dev;
 IVolume vol;
 FileStream input;
 CancellationTokenSource stop=new CancellationTokenSource();
 public readonly string Path;
 public readonly Guid Group;
 public readonly string Endpoint;
 public Device(){
    Path=PathForAra();
    Group=Container(Path.Substring(4,Path.LastIndexOf('#')-4).Replace('#','\u005c'));
    if(Group==Guid.Empty)throw new IOException("USB-apparaat onbekend.");
    var en=(IEnumAudio)new EnumAudio();ICollection list=null;
    try{
       en.Enumerate(1,1,out list); // eCapture, DEVICE_STATE_ACTIVE
       uint n;list.Count(out n);
       for(uint i=0;i<n;i++){
         IDevice item;list.Item(i,out item);
         try{
            string id;item.Id(out id);
            if(!id.StartsWith("{0.0.1.",StringComparison.OrdinalIgnoreCase) || Container(@"SWD\MMDEVAPI\"+id)!=Group)continue;
            if(dev!=null)throw new IOException("Meer dan één AKG-ingang.");
            dev=item;item=null;Endpoint=id;
         }finally{if(item!=null)Marshal.ReleaseComObject(item);}
       }
       if(dev==null)throw new IOException("AKG-ingang niet beschikbaar.");
       object obj;Guid iid=typeof(IVolume).GUID;
       dev.Activate(ref iid,23,IntPtr.Zero,out obj);vol=(IVolume)obj;
       var fd=CreateFile(Path,0x80000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
       if(fd.IsInvalid)throw new IOException("Knop niet beschikbaar.");
       try{
         IntPtr d;
         if(!HidD_GetPreparsedData(fd,out d))throw new IOException();
         try{
            ushort[] caps=new ushort[32];
            if(HidP_GetCaps(d,caps)!=0x110000||caps[0]!=1||caps[1]!=12||caps[2]!=16)
               throw new IOException("Onbekend AKG-knopformaat.");
         }finally{HidD_FreePreparsedData(d);}
         input=new FileStream(fd,FileAccess.Read,16,true);
       }catch{fd.Dispose();throw;}
    }catch{Dispose();throw;}
    finally{if(list!=null)Marshal.ReleaseComObject(list);Marshal.ReleaseComObject(en);}
 }
 public bool Muted {
    get {
      uint s;dev.State(out s);if(s!=1)throw new IOException("AKG niet actief.");
      bool mute;vol.GetMute(out mute);return mute;
    }
 }
 public void Apply(bool desired, bool expected) {
    if(PathForAra()!=Path||Container(@"SWD\MMDEVAPI\"+Endpoint)!=Group||Muted!=expected)throw new IOException("Status veranderd.");
    if(desired!=expected)vol.SetMute(desired,IntPtr.Zero);
    if(Muted!=desired)throw new IOException("Windows bevestigt wijziging niet.");
 }
 public void Listen(Action<byte[],long> report,Action lost){
    var file=input;var token=stop.Token;
    new Thread(()=>{
      try{
        while(!token.IsCancellationRequested){
          var b=new byte[16];
          int n=file.ReadAsync(b,0,b.Length,token).GetAwaiter().GetResult();
          if(n!=16)break;
          if(!token.IsCancellationRequested)report(b,Program.Now);
        }
      }catch(Exception){}
      if(!token.IsCancellationRequested)lost();
    }){IsBackground=true,Name="Ara HID"}.Start();
 }
 public void Dispose(){
    stop.Cancel();if(input!=null)input.Dispose();
    if(vol!=null)Marshal.ReleaseComObject(vol);
    if(dev!=null)Marshal.ReleaseComObject(dev);
    stop.Dispose();
 }
}
}
