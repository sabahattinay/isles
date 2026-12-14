using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

// Windows çağrıları. Yönetici yetkisi gerektirmez.
static class Native {
 const string U="user32.dll";
 [StructLayout(LayoutKind.Sequential)] struct InputStamp{public int size,time;}
 [DllImport(U)] static extern bool GetLastInputInfo(ref InputStamp stamp);
 public static int LastInput(){var stamp=new InputStamp{size=8};return GetLastInputInfo(ref stamp)?stamp.time:0;}
 public delegate bool Visit(IntPtr h,IntPtr p);
 [StructLayout(LayoutKind.Sequential)] public struct RECT{public int L,T,R,B;public Rectangle Rect{get{return Rectangle.FromLTRB(L,T,R,B);}}}
 [DllImport(U)] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
 [DllImport(U)] public static extern bool EnumWindows(Visit cb,IntPtr p);
 [DllImport(U)] public static extern bool IsWindow(IntPtr h);
 [DllImport(U)] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport(U)] public static extern bool IsIconic(IntPtr h);
 [DllImport(U)] public static extern bool IsZoomed(IntPtr h);
 [DllImport(U)] public static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport(U)] public static extern bool SetForegroundWindow(IntPtr h);
 [DllImport(U)] public static extern IntPtr GetForegroundWindow();
 [DllImport(U)] public static extern IntPtr GetWindow(IntPtr h,int cmd);
 [DllImport(U)] public static extern int GetWindowLong(IntPtr h,int n);
 [DllImport(U)] public static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport(U)] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int t,uint f);
 [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder b,int n);
 [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder b,int n);
 [DllImport(U)] public static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport(U)] static extern IntPtr GetClassLongPtrW(IntPtr h,int n);
 [DllImport(U)] public static extern IntPtr SendMessageTimeoutW(IntPtr h,uint msg,IntPtr w,IntPtr l,uint f,uint t,out IntPtr r);
 [DllImport(U)] public static extern bool PostMessageW(IntPtr h,uint msg,IntPtr w,IntPtr l);
 [DllImport(U)] public static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
 [DllImport(U)] public static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport(U)] public static extern void keybd_event(byte key,byte scan,int flags,UIntPtr extra);
 [DllImport(U)] public static extern short GetAsyncKeyState(int k);
 [DllImport(U)] public static extern IntPtr WindowFromPoint(Point p);
 [DllImport(U)] public static extern IntPtr MonitorFromWindow(IntPtr h,int f);
 delegate bool MonVisit(IntPtr m,IntPtr dc,IntPtr r,IntPtr p);
 [DllImport(U)] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,MonVisit cb,IntPtr p);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct MONITORINFO{public int size;public RECT mon,work;public int flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;}
 [DllImport(U,CharSet=CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m,ref MONITORINFO i);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m,int type,out uint x,out uint y);

 [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h,int a,out int v,int n);
 [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int DwmGetFrame(IntPtr h,int a,out RECT v,int n);
 [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h,int a,ref int v,int n);
 [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(IntPtr dest,IntPtr src,out IntPtr id);
 [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(IntPtr id);
 [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(IntPtr id,out Size s);
 [StructLayout(LayoutKind.Sequential)] public struct THUMB{public int flags;public RECT dest,src;public byte opacity;[MarshalAs(UnmanagedType.Bool)]public bool visible;[MarshalAs(UnmanagedType.Bool)]public bool clientOnly;}
 [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(IntPtr id,ref THUMB p);

 [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
 [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
 [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
 [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
 [StructLayout(LayoutKind.Sequential)] struct BIH{public int size,w,h;public short planes,bits;public int comp,img,xp,yp,used,imp;}
 [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc,IntPtr bmp,uint start,uint lines,IntPtr bits,ref BIH bi,uint usage);

 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p,int f,StringBuilder b,ref int n);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p,ref int n,StringBuilder b);

 [DllImport(U)] public static extern bool SystemParametersInfoW(int a,int b,out int v,int f);
 [DllImport(U)] public static extern bool RegisterShellHookWindow(IntPtr h);
 [DllImport(U)] public static extern bool DeregisterShellHookWindow(IntPtr h);
 [DllImport(U,CharSet=CharSet.Unicode)] public static extern int RegisterWindowMessageW(string s);
 [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref RECT m);
 [DllImport("dwmapi.dll")] public static extern int DwmFlush();

 // ---- Çizim yüzeyi ----
 [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref BIH bi,uint usage,out IntPtr bits,IntPtr sec,uint off);
 public static IntPtr CreateSurface(IntPtr dc,Size s,out IntPtr bits){var bi=new BIH{w=s.Width,h=-s.Height,planes=1,bits=32};bi.size=Marshal.SizeOf(bi);return CreateDIBSection(dc,ref bi,0,out bits,IntPtr.Zero,0);}
 [StructLayout(LayoutKind.Sequential)] struct ULW{public int size;public IntPtr dst,pos,sz,src,org;public int key;public IntPtr blend;public int flags;public IntPtr dirty;}
 [DllImport(U,SetLastError=true)] static extern bool UpdateLayeredWindowIndirect(IntPtr h,ref ULW u);
 public static unsafe bool PushLayer(IntPtr h,Point at,Size size,IntPtr dc,Rectangle dirty,byte alpha){
  Point org=Point.Empty;uint blend=0x01000000u|((uint)alpha<<16);var d=new RECT{L=dirty.Left,T=dirty.Top,R=dirty.Right,B=dirty.Bottom};
  var u=new ULW{pos=(IntPtr)(&at),sz=(IntPtr)(&size),src=dc,org=(IntPtr)(&org),blend=(IntPtr)(&blend),flags=2,dirty=(IntPtr)(&d)};u.size=Marshal.SizeOf(u);
  return UpdateLayeredWindowIndirect(h,ref u);
 }

 [DllImport(U)] public static extern int MsgWaitForMultipleObjects(int n,IntPtr h,bool all,int ms,int mask);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DEVMODE{[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string dn;public short sv,dv,size,extra;public int fields,x,y,o,fo;public short c,d,yr,tt,col;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string fn;public short lp;public int bpp,w,h,fl,hz,i1,i2,i3,i4,i5,i6,i7,i8;}
 [DllImport(U,CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string d,int m,ref DEVMODE x);
 public static int RefreshRate(string device){var m=new DEVMODE();m.size=(short)Marshal.SizeOf(m);return EnumDisplaySettingsW(device,-1,ref m)?m.hz:0;}

 // ---- Monitörün gerçek dikey yenilemesi ----
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct KOPEN{[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;public uint adapter,luidLow;public int luidHigh;public uint source;}
 [StructLayout(LayoutKind.Sequential)] struct KWAIT{public uint adapter,device,source;}
 [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern int D3DKMTOpenAdapterFromGdiDisplayName(ref KOPEN o);
 [DllImport("gdi32.dll")] static extern int D3DKMTWaitForVerticalBlankEvent(ref KWAIT w);
 [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint a);
 public static bool OpenDisplay(string name,out uint adapter,out uint source){
  adapter=source=0;try{var o=new KOPEN{name=name??""};if(D3DKMTOpenAdapterFromGdiDisplayName(ref o)!=0)return false;adapter=o.adapter;source=o.source;return true;}catch{return false;}
 }
 public static bool WaitVblank(uint adapter,uint source){var w=new KWAIT{adapter=adapter,source=source};return D3DKMTWaitForVerticalBlankEvent(ref w)==0;}
 [DllImport("dcomp.dll")] static extern int DCompositionWaitForCompositorClock(int n,IntPtr h,int ms);
 public static bool WaitClock(){try{return DCompositionWaitForCompositorClock(0,IntPtr.Zero,100)==0;}catch{return false;}}
 public static void CloseDisplay(uint adapter){D3DKMTCloseAdapter(ref adapter);}

 public static string Class(IntPtr h){var b=new StringBuilder(128);GetClassName(h,b,128);return b.ToString();}
 public static string Title(IntPtr h){var b=new StringBuilder(256);GetWindowText(h,b,256);return b.ToString();}
 public static int Pid(IntPtr h){int p;GetWindowThreadProcessId(h,out p);return p;}
 public static bool Cloaked(IntPtr h){int c;return DwmGetWindowAttribute(h,14,out c,4)==0&&c!=0;}
 public static Rectangle Frame(IntPtr h){RECT r;if(DwmGetFrame(h,9,out r,16)!=0)GetWindowRect(h,out r);return r.Rect;}
 public static bool Responds(IntPtr h,uint ms){IntPtr r;return SendMessageTimeoutW(h,0,IntPtr.Zero,IntPtr.Zero,2,ms,out r)!=IntPtr.Zero;}

 public static string ProcessPath(int pid,out string aumid){
  aumid="";var p=OpenProcess(0x1000,false,pid);if(p==IntPtr.Zero)return "";
  try{
   var b=new StringBuilder(1024);int n=b.Capacity;if(!QueryFullProcessImageNameW(p,0,b,ref n))return "";
   var a=new StringBuilder(256);n=a.Capacity;if(GetApplicationUserModelId(p,ref n,a)==0)aumid=a.ToString();
   return b.ToString();
  }finally{CloseHandle(p);}
 }

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DISPDEV{public int size;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string text;public int flags;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string id;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string key;}
 [DllImport(U,CharSet=CharSet.Unicode)] static extern bool EnumDisplayDevicesW(string d,int i,ref DISPDEV x,int f);
 static readonly Dictionary<string,string> ids=new Dictionary<string,string>();
 // Takılıp çıkarılınca değişmeyen donanım kimliği; DISPLAY1 numarası değişebilir.
 public static void ResetDisplays(){ids.Clear();}
 static string MonitorId(string device,Rectangle r){
  string k=device+r,v;if(ids.TryGetValue(k,out v))return v;if(ids.Count>32)ids.Clear();
  var d=new DISPDEV();d.size=Marshal.SizeOf(d);v=EnumDisplayDevicesW(device,0,ref d,1)&&!String.IsNullOrEmpty(d.id)?d.id.Split('{')[0].Trim('#','\\','?'):device;return ids[k]=v;
 }
 public static string StoreString(object store,Guid fmt,int pid){
  var s=store as IPropertyStore;if(s==null)return "";var k=new PROPKEY{fmt=fmt,pid=pid};PROPVARIANT v;if(s.GetValue(ref k,out v)!=0)return "";string r=v.vt==31&&v.p!=IntPtr.Zero?Marshal.PtrToStringUni(v.p):"";PropVariantClear(ref v);return r??"";
 }
 // ---- Monitörler ----
 public static List<Mon> Monitors(){
  var list=new List<Mon>();
  EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,(m,dc,r,p)=>{
   var i=new MONITORINFO();i.size=Marshal.SizeOf(i);
   if(GetMonitorInfoW(m,ref i)){uint x=96,y;if(GetDpiForMonitor(m,0,out x,out y)!=0)x=96;
    if(!list.Exists(q=>q.Bounds==i.mon.Rect))list.Add(new Mon{H=m,Bounds=i.mon.Rect,Work=i.work.Rect,Dpi=(int)x,Device=i.name,Id=MonitorId(i.name,i.mon.Rect)});}
   return true;},IntPtr.Zero);
  return list;
 }

 // ---- Pencere özellikleri (uygulama kimliği) ----
 [StructLayout(LayoutKind.Sequential,Pack=4)] struct PROPKEY{public Guid fmt;public int pid;}
 [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT{public ushort vt,a,b,c;public IntPtr p,q;}
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IPropertyStore{
  [PreserveSig] int GetCount(out int n);
  [PreserveSig] int GetAt(int i,out PROPKEY k);
  [PreserveSig] int GetValue(ref PROPKEY k,out PROPVARIANT v);
  [PreserveSig] int SetValue(ref PROPKEY k,ref PROPVARIANT v);
  [PreserveSig] int Commit();
 }
 [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h,ref Guid iid,out IPropertyStore s);
 [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT v);
 // 2 = yeniden açma komutu, 4 = görünen ad, 5 = uygulama kimliği
 public static string[] AppProps(IntPtr h){
  var res=new[]{"","",""};IPropertyStore s;var iid=typeof(IPropertyStore).GUID;
  if(SHGetPropertyStoreForWindow(h,ref iid,out s)!=0||s==null)return res;
  try{
   var ids=new[]{5,2,4};
   for(int i=0;i<3;i++){
    var k=new PROPKEY{fmt=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),pid=ids[i]};PROPVARIANT v;
    if(s.GetValue(ref k,out v)!=0)continue;
    if(v.vt==31&&v.p!=IntPtr.Zero)res[i]=Marshal.PtrToStringUni(v.p)??"";
    PropVariantClear(ref v);
   }
  }finally{Marshal.ReleaseComObject(s);}
  return res;
 }

 // ---- Simgeler ----
 [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItem{
  [PreserveSig] int BindToHandler(IntPtr c,ref Guid b,ref Guid i,out IntPtr o);
  [PreserveSig] int GetParent(out IShellItem p);
  [PreserveSig] int GetDisplayName(uint kind,out IntPtr name);
 }
 [ComImport,Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IShellItemImageFactory{[PreserveSig] int GetImage(Size s,int flags,out IntPtr bmp);}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string n,IntPtr c,ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object o);

 static object ShellItem(string name){object o;var iid=typeof(IShellItem).GUID;return SHCreateItemFromParsingName(name,IntPtr.Zero,ref iid,out o)==0?o:null;}
 public static bool ShellExists(string name){var o=ShellItem(name);if(o==null)return false;Marshal.ReleaseComObject(o);return true;}
 public static string ShellName(string name){
  var o=ShellItem(name);if(o==null)return "";
  try{IntPtr p;if(((IShellItem)o).GetDisplayName(0,out p)!=0)return "";string s=Marshal.PtrToStringUni(p);Marshal.FreeCoTaskMem(p);return s;}
  finally{Marshal.ReleaseComObject(o);}
 }
 public static Bitmap ShellIcon(string name){
  var o=ShellItem(name);if(o==null)return null;IntPtr hb=IntPtr.Zero,dc=IntPtr.Zero;
  try{
   var f=o as IShellItemImageFactory;
   if(f==null||f.GetImage(new Size(48,48),4,out hb)!=0||hb==IntPtr.Zero)return null;
   var bi=new BIH{w=48,h=-48,planes=1,bits=32};bi.size=Marshal.SizeOf(bi);
   var bmp=new Bitmap(48,48,PixelFormat.Format32bppPArgb);
   var d=bmp.LockBits(new Rectangle(0,0,48,48),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
   dc=CreateCompatibleDC(IntPtr.Zero);int got=GetDIBits(dc,hb,0,48,d.Scan0,ref bi,0);bmp.UnlockBits(d);
   if(got==0){bmp.Dispose();return null;}
   return bmp;
  }catch{return null;}
  finally{if(hb!=IntPtr.Zero)DeleteObject(hb);if(dc!=IntPtr.Zero)DeleteDC(dc);Marshal.ReleaseComObject(o);}
 }
 public static Bitmap WindowIcon(IntPtr h){
  try{
   IntPtr ico;SendMessageTimeoutW(h,127,(IntPtr)1,IntPtr.Zero,2,25,out ico);
   if(ico==IntPtr.Zero)ico=GetClassLongPtrW(h,-14);
   if(ico!=IntPtr.Zero)using(var i=Icon.FromHandle(ico))return i.ToBitmap();
  }catch{}
  return null;
 }
}

class Mon{
 public IntPtr H;public Rectangle Bounds,Work;public int Dpi=96;public string Device="",Id="";
 public string Sig{get{return H+"|"+Bounds+"|"+Work.Right+"|"+Dpi;}}
}
