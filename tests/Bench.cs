using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Real frame measurement: Windows' desktop duplication interface (DXGI) gives the time of each frame presented on each monitor.
// Image content is not read; only timing and changed-area information is used. Only changes entirely within the island's column count; even so, this is a "desktop update", not the app's FPS.
static class Bench {
 [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid,out IntPtr f);
 [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr a,int type,IntPtr sw,int flags,IntPtr lv,int n,int sdk,out IntPtr dev,out int level,out IntPtr ctx);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Enum_(IntPtr t,int i,out IntPtr o);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Desc_(IntPtr t,out ODESC d);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Dup_(IntPtr t,IntPtr dev,out IntPtr o);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Next_(IntPtr t,int ms,out INFO i,out IntPtr res);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Rects_(IntPtr t,int size,[Out] Native.RECT[] r,out int need);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Rel_(IntPtr t);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct ODESC{[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)]public string name;public Native.RECT r;public int attached,rot;public IntPtr mon;}
 [StructLayout(LayoutKind.Sequential)] struct INFO{public long present,mouse;public int frames,coalesced,masked,px,py,pv,meta,shape;}
 static T V<T>(IntPtr o,int slot){return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o),slot*IntPtr.Size),typeof(T));}
 static IntPtr dev;
 static IntPtr Duplicate(Mon m){
  var iid=new Guid("770aae78-f26f-4dba-a829-253c83d1b387");IntPtr f;if(CreateDXGIFactory1(ref iid,out f)!=0)return IntPtr.Zero;
  for(int a=0;;a++){IntPtr ad;if(V<Enum_>(f,12)(f,a,out ad)!=0)return IntPtr.Zero;
   for(int o=0;;o++){IntPtr ou;if(V<Enum_>(ad,7)(ad,o,out ou)!=0)break;ODESC d;V<Desc_>(ou,7)(ou,out d);if(d.mon!=m.H)continue;rot=d.rot;
    int lv;IntPtr ctx;if(D3D11CreateDevice(ad,0,IntPtr.Zero,0,IntPtr.Zero,0,7,out dev,out lv,out ctx)!=0)return IntPtr.Zero;
    var i1=new Guid("00cddea8-939b-4b83-a340-a685226666cc");IntPtr o1,du;if(Marshal.QueryInterface(ou,ref i1,out o1)!=0)return IntPtr.Zero;
    int hr=V<Dup_>(o1,22)(o1,dev,out du);if(hr!=0){Console.WriteLine("duplicate hr="+hr.ToString("x"));return IntPtr.Zero;}return du;}}
 }
 static int rot;
 // On a portrait display, changed areas arrive in the panel's own orientation and are converted to desktop orientation.
 static Rectangle Rotate(Native.RECT r,Mon m){int W=m.Bounds.Width,H=m.Bounds.Height;return rot==2?Rectangle.FromLTRB(W-r.B,r.L,W-r.T,r.R):rot==4?Rectangle.FromLTRB(r.T,H-r.R,r.B,H-r.L):rot==3?Rectangle.FromLTRB(W-r.R,H-r.B,W-r.L,H-r.T):r.Rect;}
 class Run_{public List<long> at=new List<long>();public List<double> draw=new List<double>();public int other,coalesced;public bool ok;}
 static void Watch(Mon m,Rectangle band,Run_ r,Func<bool> stop,ManualResetEvent ready){
  var du=Duplicate(m);r.ok=du!=IntPtr.Zero;ready.Set();if(!r.ok)return;var next=V<Next_>(du,8);var rects=V<Rects_>(du,9);var rel=V<Rel_>(du,14);var buf=new Native.RECT[512];
  while(!stop()){INFO i;IntPtr res;if(next(du,50,out i,out res)!=0)continue;
   if(i.present!=0){int need;bool mine=false;if(i.meta>0&&rects(du,buf.Length*16,buf,out need)==0)for(int k=0;k<need/16;k++){var q=Rotate(buf[k],m);if(Rectangle.Inflate(band,2,2).Contains(q)&&q.Height>80)mine=true;}
    if(i.frames>1)r.coalesced+=i.frames-1;if(mine)r.at.Add(i.present);else r.other++;}
   if(res!=IntPtr.Zero)Marshal.Release(res);rel(du);}
  Marshal.Release(du);
 }
 static double Pct(List<double> v,double p){var s=v.OrderBy(x=>x).ToList();return s.Count==0?0:s[Math.Min(s.Count-1,(int)(s.Count*p))];}
 static AppItem App_(string k,List<Mon> ms){var a=new AppItem{Key=k,Name=k,Path="C:\\none\\"+k+".exe"};a.Wins.Add(new Win{H=new IntPtr(k.GetHashCode()&0xfffff|1<<21),Title="t",Mon=ms[0].H});return a;}
 public static int Run(int force){Pacer.Force=force;Console.WriteLine("pacing: "+new[]{"automatic","display vblank","compositor clock"}[force]);
  Env.ReadOnly=true;Env.Data=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"isles-bench");Application.EnableVisualStyles();
  var mons=Native.Monitors();App.shift=56;Model.Set=new Settings{Motion="on",Glass="medium"};Look.Refresh(Model.Set);
  var names=Enumerable.Range(0,8).Select(i=>"app"+i).ToList();Model.Merge(names.Select(n=>App_(n,mons)));App.SyncMonitors(mons);var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<800){Application.DoEvents();Thread.Sleep(5);}
  foreach(var mode in new[]{"hover","resize-all"})foreach(var m in mons){
   var d=App.Docks.Find(x=>x.Monitor.H==m.H);var r=new Run_();bool end=false;var ready=new ManualResetEvent(false);
   var band=new Rectangle(d.Left-m.Bounds.Left,0,d.Width,d.Height);var t=new Thread(()=>Watch(m,band,r,()=>end,ready));t.Start();ready.WaitOne();
   IsleDock.OnFrame=(q,ms)=>{if(q==d)r.draw.Add(ms);};sw.Restart();long nextAt=0;int n=0;long from=Stopwatch.GetTimestamp();var me=Process.GetCurrentProcess();var cpu=me.TotalProcessorTime;
   while(sw.ElapsedMilliseconds<5000){Application.DoEvents();
    if(sw.ElapsedMilliseconds>=nextAt){n++;nextAt+=100; // the next one starts before the motion ends: continuous animation
     if(mode=="hover")d.SetHover(names[n%8]);else{Model.Merge(names.Take(n%2==0?8:6).Select(x=>App_(x,mons)));App.UpdateAll();}}
    Native.MsgWaitForMultipleObjects(0,IntPtr.Zero,false,1,0x4ff);}
   long to=Stopwatch.GetTimestamp();me.Refresh();double load=(me.TotalProcessorTime-cpu).TotalMilliseconds/(sw.ElapsedMilliseconds*(double)Environment.ProcessorCount)*100;end=true;t.Join();IsleDock.OnFrame=null;d.SetHover(null);Model.Merge(names.Select(x=>App_(x,mons)));App.UpdateAll();
   int hz=Native.RefreshRate(m.Device);double period=1000.0/hz,k=1000.0/Stopwatch.Frequency;var at=r.at.Where(x=>x>=from&&x<=to).ToList();var gap=at.Zip(at.Skip(1),(x,y)=>(y-x)*k).ToList();
   Console.WriteLine(String.Format(System.Globalization.CultureInfo.InvariantCulture,"{0,-10} {1}x{2} {3} Hz | duplication={4} vblank={5} | desktop updates {6:0.0}/s, interval median {7:0.00} p95 {8:0.00} p99 {9:0.00} max {10:0.0} ms, late(>1.5x) {11}/{12} | drawn {13:0.0}/s, draw median {14:0.00} p95 {15:0.00} max {16:0.0} ms | coalesced {17} | cpu {18:0.0}%",
    mode,m.Bounds.Width,m.Bounds.Height,hz,r.ok,d.Vblank,at.Count/5.0,Pct(gap,.5),Pct(gap,.95),Pct(gap,.99),gap.Count==0?0:gap.Max(),gap.Count(x=>x>1.5*period),gap.Count,r.draw.Count/5.0,Pct(r.draw,.5),Pct(r.draw,.95),r.draw.Count==0?0:r.draw.Max(),r.coalesced,load));
   sw.Restart();while(sw.ElapsedMilliseconds<500){Application.DoEvents();Thread.Sleep(5);}
  }
  foreach(var d in App.Docks)d.Dispose();return 0;
 }
}
