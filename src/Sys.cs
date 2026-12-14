using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading;

class AudioDevice{public string Id,Name;public bool Default;}
interface IAudio{
 bool Read(out float volume,out bool muted); // false: no audio output
 void SetVolume(float v);void SetMuted(bool m);
 List<AudioDevice> Devices();bool SetDefault(string id);
}
struct Battery{public bool Present,Charging,Plugged;public int Percent,Minutes;}
// Only states that can actually be read; anything unreadable stays "Unknown" and is not made up.
enum Link{None,Unknown,Off,Disconnected,Connected}

// The single copy of system status. Tests supply a fake device; real audio, network and Bluetooth settings never change in tests.
static class Sys {
 public static IAudio Audio;public static Func<Battery> ReadBattery;public static Func<Link> ReadWifi,ReadBluetooth;public static Func<bool> ReadWired;
 public static bool HasAudio,Muted,Wired;public static float Volume;public static Battery Power;public static Link Wifi,Bluetooth;
 static int tick,busy;static volatile bool netDirty=true;static bool hooked;
 public static void Start(){
  Audio=new CoreAudio();ReadBattery=RealBattery;ReadWifi=RealWifi;ReadBluetooth=RealBluetooth;ReadWired=RealWired;if(TestHooks.Demo)TestHooks.Fake();
  NetworkChange.NetworkAddressChanged+=Changed;hooked=true;Tick();
 }
 static void Changed(object s,EventArgs e){netDirty=true;}
 public static void Wake(){tick=0;netDirty=true;}
 public static void Stop(){if(hooked)NetworkChange.NetworkAddressChanged-=Changed;hooked=false;Audio=null;ReadBattery=null;ReadWifi=ReadBluetooth=null;ReadWired=null;HasAudio=Wired=false;Power=new Battery();Wifi=Bluetooth=Link.None;tick=0;netDirty=true;}
 // Called once a second. Audio every 2 s, battery every 10 s, network and Bluetooth every 15 s or on a network change, in the background.
 public static void Tick(){
  if(tick%2==0)ReadAudio();if(tick%10==0&&ReadBattery!=null)Power=ReadBattery();
  if((tick%15==0||netDirty)&&ReadWifi!=null&&Interlocked.CompareExchange(ref busy,1,0)==0){netDirty=false;var w=ReadWifi;var b=ReadBluetooth;var r=ReadWired;
   ThreadPool.QueueUserWorkItem(x=>{try{Wifi=w();Bluetooth=b();Wired=r();}catch(Exception e){Env.Log("radio read failed "+e.GetType().Name);}finally{Interlocked.Exchange(ref busy,0);}});}
  tick++;
 }
 public static void ReadAudio(){if(Audio==null){HasAudio=false;return;}float v;bool m;HasAudio=Audio.Read(out v,out m);if(HasAudio){Volume=v;Muted=m;}}
 public static void Step(int direction){
  ReadAudio();if(!HasAudio)return;float v=Math.Max(0,Math.Min(1,(float)Math.Round(Volume*50+direction)/50f));Audio.SetVolume(v);if(direction>0&&Muted)Audio.SetMuted(false);ReadAudio();
 }
 public static void SetVolume(int percent){if(!HasAudio)return;Audio.SetVolume(Math.Max(0,Math.Min(100,percent))/100f);ReadAudio();}
 public static void ToggleMute(){ReadAudio();if(!HasAudio)return;Audio.SetMuted(!Muted);ReadAudio();}

 // ---- Battery ----
 [StructLayout(LayoutKind.Sequential)] struct SPS{public byte ac,flag,pct,saver;public int life,full;}
 [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SPS s);
 static Battery RealBattery(){SPS s;if(!GetSystemPowerStatus(out s))return new Battery();return FromRaw(s.ac,s.flag,s.pct,s.life);}
 public static Battery FromRaw(int ac,int flag,int pct,int life){
  if(flag==255||(flag&128)!=0||pct>100)return new Battery();
  return new Battery{Present=true,Charging=(flag&8)!=0,Plugged=ac==1,Percent=pct,Minutes=ac==1||life<0?-1:life/60};
 }
 // ---- Wi-Fi: connection state only. The network name is not read because it requires location permission. ----
 [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int v,IntPtr r,out int nv,out IntPtr h);
 [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h,IntPtr r);
 [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h,IntPtr r,out IntPtr list);
 [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
 [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr h,ref Guid g,int op,IntPtr r,out int size,out IntPtr data,IntPtr t);
 static Link RealWifi(){
  IntPtr h,list=IntPtr.Zero;int v;try{if(WlanOpenHandle(2,IntPtr.Zero,out v,out h)!=0)return Link.None;}catch(DllNotFoundException){return Link.None;}
  try{
   if(WlanEnumInterfaces(h,IntPtr.Zero,out list)!=0)return Link.Unknown;int n=Marshal.ReadInt32(list);if(n==0)return Link.None;var best=Link.Disconnected;bool allOff=true;
   for(int i=0;i<n;i++){
    // WLAN_INTERFACE_INFO: GUID, 256-character description, state
    var p=new IntPtr(list.ToInt64()+8+i*532);var g=(Guid)Marshal.PtrToStructure(p,typeof(Guid));if(Marshal.ReadInt32(p,528)==1)best=Link.Connected;
    int size;IntPtr d;bool on=true;
    if(WlanQueryInterface(h,ref g,4,IntPtr.Zero,out size,out d,IntPtr.Zero)==0){int phys=Marshal.ReadInt32(d);on=phys==0;for(int k=0;k<phys&&k<64;k++)if(Marshal.ReadInt32(d,4+k*12+4)!=2&&Marshal.ReadInt32(d,4+k*12+8)!=2)on=true;WlanFreeMemory(d);}
    if(on)allOff=false;
   }
   return best==Link.Connected?best:allOff?Link.Off:best;
  }finally{if(list!=IntPtr.Zero)WlanFreeMemory(list);WlanCloseHandle(h,IntPtr.Zero);}
 }
 static bool RealWired(){foreach(var n in NetworkInterface.GetAllNetworkInterfaces())if(n.NetworkInterfaceType==NetworkInterfaceType.Ethernet&&n.OperationalStatus==OperationalStatus.Up&&n.GetIPProperties().GatewayAddresses.Count>0)return true;return false;}
 // ---- Bluetooth ----
 [DllImport("bthprops.cpl")] static extern IntPtr BluetoothFindFirstRadio(ref int p,out IntPtr radio);
 [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(IntPtr f);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevsW(ref Guid g,IntPtr e,IntPtr w,int f);
 [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr s,IntPtr d,ref Guid g,int i,ref DID o);
 [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
 [StructLayout(LayoutKind.Sequential)] struct DID{public int size;public Guid g;public int flags;public IntPtr r;}
 static Link RealBluetooth(){
  try{
   int p=4;IntPtr radio,f=BluetoothFindFirstRadio(ref p,out radio);if(f!=IntPtr.Zero){BluetoothFindRadioClose(f);CloseHandle(radio);return Link.Connected;}
   // No radio: off if an adapter is present, not shown if there is none.
   var g=new Guid("0850302A-B344-4FDA-9BE9-90576B8D46F0");var s=SetupDiGetClassDevsW(ref g,IntPtr.Zero,IntPtr.Zero,0x10);if(s==new IntPtr(-1))return Link.None;
   var d=new DID();d.size=Marshal.SizeOf(d);bool any=SetupDiEnumDeviceInterfaces(s,IntPtr.Zero,ref g,0,ref d);SetupDiDestroyDeviceInfoList(s);return any?Link.Off:Link.None;
  }catch(DllNotFoundException){return Link.None;}
 }
}

// Windows Core Audio.
class CoreAudio:IAudio {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator{}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum{
  [PreserveSig] int EnumAudioEndpoints(int flow,int mask,out ICol c);[PreserveSig] int GetDefaultAudioEndpoint(int flow,int role,out IDev d);}
 [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICol{[PreserveSig] int GetCount(out int n);[PreserveSig] int Item(int i,out IDev d);}
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev{
  [PreserveSig] int Activate(ref Guid iid,int ctx,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object o);[PreserveSig] int OpenPropertyStore(int access,[MarshalAs(UnmanagedType.IUnknown)]out object s);[PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)]out string id);}
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IVol{
  [PreserveSig] int a();[PreserveSig] int b();[PreserveSig] int c(out int n);[PreserveSig] int SetLevel(float v,ref Guid g);[PreserveSig] int SetScalar(float v,ref Guid g);[PreserveSig] int GetLevel(out float v);[PreserveSig] int GetScalar(out float v);
  [PreserveSig] int d(int n,float v,ref Guid g);[PreserveSig] int e(int n,float v,ref Guid g);[PreserveSig] int f(int n,out float v);[PreserveSig] int g(int n,out float v);[PreserveSig] int SetMute(int m,ref Guid g);[PreserveSig] int GetMute(out int m);}
 // Undocumented Windows interface for changing the default output; if it fails, Windows sound settings open.
 [ComImport,Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyClient{}
 [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPolicy{
  [PreserveSig] int a();[PreserveSig] int b();[PreserveSig] int c();[PreserveSig] int d();[PreserveSig] int e();[PreserveSig] int f();[PreserveSig] int g();[PreserveSig] int h();[PreserveSig] int i();[PreserveSig] int j();
  [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);}
 IEnum list;static Guid none=Guid.Empty;
 static void Free(object o){if(o!=null)Marshal.ReleaseComObject(o);}
 IVol Open(){
  if(list==null)list=(IEnum)new Enumerator();IDev d;if(list.GetDefaultAudioEndpoint(0,1,out d)!=0||d==null)return null;
  try{object o;var iid=typeof(IVol).GUID;return d.Activate(ref iid,23,IntPtr.Zero,out o)==0?o as IVol:null;}finally{Free(d);}
 }
 public bool Read(out float v,out bool m){
  v=0;m=false;IVol e=null;
  try{e=Open();if(e==null)return false;int x;if(e.GetScalar(out v)!=0||e.GetMute(out x)!=0)return false;m=x!=0;return true;}
  catch(COMException){list=null;return false;}catch(InvalidCastException){return false;}finally{Free(e);}
 }
 public void SetVolume(float v){var e=Open();if(e==null)return;try{e.SetScalar(v,ref none);}finally{Free(e);}}
 public void SetMuted(bool m){var e=Open();if(e==null)return;try{e.SetMute(m?1:0,ref none);}finally{Free(e);}}
 public List<AudioDevice> Devices(){
  var r=new List<AudioDevice>();if(list==null)list=(IEnum)new Enumerator();string def="";IDev x;if(list.GetDefaultAudioEndpoint(0,1,out x)==0&&x!=null){x.GetId(out def);Free(x);}
  ICol c;if(list.EnumAudioEndpoints(0,1,out c)!=0||c==null)return r;int n;c.GetCount(out n);
  for(int i=0;i<n;i++){
   IDev d;if(c.Item(i,out d)!=0)continue;string id;object s;d.GetId(out id);string name="";
   if(d.OpenPropertyStore(0,out s)==0&&s!=null){name=Native.StoreString(s,new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),14);Free(s);}
   r.Add(new AudioDevice{Id=id,Name=name==""?"Output "+(i+1):name,Default=id==def});Free(d);
  }
  Free(c);return r;
 }
 public bool SetDefault(string id){
  object o=null;
  try{o=new PolicyClient();var p=o as IPolicy;if(p==null)return false;bool ok=true;foreach(int role in new[]{0,1,2})ok&=p.SetDefaultEndpoint(id,role)==0;return ok&&Devices().Any(d=>d.Default&&d.Id==id);}
  catch(Exception e){Env.Log("output change failed "+e.GetType().Name);return false;}finally{Free(o);}
 }
}
