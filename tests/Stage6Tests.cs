using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// 0.6.0: stability. With the real program, a fake taskbar and a fake clipboard.
static partial class Tests {
 static void Hook(Process p,int n){var h=ControlOf(p);if(h!=IntPtr.Zero)Native.PostMessageW(h,0x80FE,(IntPtr)n,IntPtr.Zero);}
 static long Priv(params Process[] ps){long s=0;foreach(var p in ps){p.Refresh();s+=p.PrivateMemorySize64;}return s;}
 static void StabilityTests(){
  ClearModel();ClearOpt();App.Live=false;Sys.Stop();Model.Save();
  // Fake layouts: negative coordinates, different scales, portrait display
  var H=Native.Monitors();var sets=new List<List<Mon>>();int[] dpis={96,120,144,192};
  for(int i=0;i<40;i++){var r=new Random(i);var l=new List<Mon>();int n=1+i%3;for(int k=0;k<n;k++){int w=new[]{1280,1440,1920,2560}[r.Next(4)],h=new[]{720,1080,1440,2560}[r.Next(4)];var b=new Rectangle(r.Next(-5000,3000),r.Next(-2000,2000),w,h);l.Add(new Mon{H=new IntPtr(100+k),Bounds=b,Work=b,Dpi=dpis[r.Next(4)],Id="S"+k,Device="none"});}sets.Add(l);}
  var kinds=new[]{"right","left","top","bottom"};bool inside=true;string why="";Model.Merge(Enumerable.Range(0,30).Select(i=>Fake("x"+i,1,H[0].H)));App.shift=0;
  var self=Process.GetCurrentProcess();int g0=0,u0=0,h0=0;long m0=0;
  for(int i=0;i<160;i++){
   if(i==40){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();Application.DoEvents();self.Refresh();g0=GetGuiResources(self.Handle,0);u0=GetGuiResources(self.Handle,1);h0=self.HandleCount;m0=self.PrivateMemorySize64;}
   Model.Set.Opt["edge"]=kinds[i%4];App.SyncMonitors(sets[i%40]);foreach(var d in App.Docks){d.UpdateDock();var b=d.Monitor.Bounds;if(!b.Contains(d.Bounds)||d.CellCenter("#clock")==IsleDock.None||d.CellCenter("#exit")!=IsleDock.None){inside=false;why=b+" "+d.Bounds+" "+d.Side+" "+d.Monitor.Dpi;}}if(i%10==0)Application.DoEvents();
  }
  GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();Application.DoEvents();self.Refresh();int g1=GetGuiResources(self.Handle,0),u1=GetGuiResources(self.Handle,1),h1=self.HandleCount;long m1=self.PrivateMemorySize64;
  Ok("R1","160 display changes (negative places, 100-200%, 4 edges): docks inside their display",inside,why);Ok("R1","  no resources left behind",g1-g0<=10&&u1-u0<=10&&h1-h0<=20,"gdi "+g0+">"+g1+" user "+u0+">"+u1+" handles "+h0+">"+h1+" private "+m0/1048576+">"+m1/1048576+" MB");
  ClearModel();ClearOpt();App.shift=56;App.SyncMonitors(H);Sheet.CloseAll();Model.Save();

  // If the user has a full-screen window, the island on that display is hidden.
  Func<int> expect=()=>H.Count-FullScreen.Find(H).Count;
  var bars=StartBars(3,1);var pre=Bars.All().First(x=>!Bars.IsWindowVisible(x));
  var m=Run(isles,"trial 90");Wait(()=>Vis()==0&&DocksOf(m).Count==expect());Pump(1500);var before=DocksOf(m);
  Hook(m,13);bool rebuilt=Wait(()=>{var now=DocksOf(m);return now.Count==expect()&&!now.Any(before.Contains);},6000);Ok("R2","return from sleep (simulated): docks rebuilt, bars stay hidden",rebuilt&&Vis()==0&&!m.HasExited,"docks "+before.Count+">"+DocksOf(m).Count+" reused="+DocksOf(m).Count(before.Contains)+" bars="+Vis()+" exited="+m.HasExited+" fullscreen="+FullScreen.Find(H).Count+" resumes="+(LogText().Split(new[]{" resume"},StringSplitOptions.None).Length-1));
  for(int i=0;i<8;i++){Hook(m,i);Pump(250);}Ok("R2","all panels open in the real program",!m.HasExited);Hook(m,14);
  var sw=Stopwatch.StartNew();Hook(m,12);bool dead=m.WaitForExit(6000);Ok("R3","unexpected error: program ends, bars return",dead&&m.ExitCode==1&&Wait(()=>Vis()==2)&&!Bars.IsWindowVisible(pre)&&Wait(()=>!Bars.HasState,2000),"code="+m.ExitCode+" bars="+Vis()+" "+sw.ElapsedMilliseconds+" ms");
  Ok("R3","crash record has place but no message text",LogText().Contains("crash InvalidOperationException")&&!LogText().Contains("test crash"));

  var s=new Settings{MonitorOnly=true,Theme="light"};s.Opt["edge"]="left";s.Opt["size"]="150";s.Opt["pomo.focus"]="33";s.Pins.Add(new Pin{Key="exe:p",Name="P",Path="C:\\none\\p.exe"});s.Save(Env.FileIn("settings.txt"));var snap=File.ReadAllText(Env.FileIn("settings.txt"));
  bool same=true,left=true;for(int i=0;i<3;i++){m=Run(isles,"trial 60");Wait(()=>DocksOf(m).Count==expect());Pump(1200);left&=DocksOf(m).All(h=>{var r=Native.Frame(h);var o=H.First(x=>x.Bounds.Contains(r));return r.Left-o.Bounds.Left<=r.Width+6;});Run(isles,"restore").WaitForExit(9000);left&=m.WaitForExit(8000);var t=Settings.Load(Env.FileIn("settings.txt"));same&=t.MonitorOnly&&t.Theme=="light"&&t.Opt["edge"]=="left"&&t.Opt["size"]=="150"&&t.Opt["pomo.focus"]=="33"&&t.Pins.Count==1;}
  Ok("R4","settings survive three real restarts",same&&left,"same="+same+" left="+left);new Settings().Save(Env.FileIn("settings.txt"));
  bool cyc=true;for(int i=0;i<10;i++){m=Run(isles,"trial 60");cyc&=Wait(()=>Vis()==0);if(i%2==0)m.Kill();else Run(isles,"restore").WaitForExit(9000);cyc&=m.WaitForExit(8000)&&Wait(()=>Vis()==2)&&!Bars.IsWindowVisible(pre);Pump(300);}Ok("R4","10 starts, half of them killed: bars always return",cyc);
  string lone=Env.FileIn("lone");Directory.CreateDirectory(lone);File.Copy(isles,Path.Combine(lone,"Isles.exe"),true);m=Run(Path.Combine(lone,"Isles.exe"),"trial 30");bool safe=m.WaitForExit(9000);Ok("R4","guard file missing: refuses, bars untouched",safe&&m.ExitCode==5&&Vis()==2);
  Kill(bars);
 }

 // Long run: real program, one sample per minute. IslesTests.exe soak <Isles.exe> <minutes>
 static int Soak(string exe,double minutes){
  isles=Path.GetFullPath(exe);string data=Path.Combine(Path.GetDirectoryName(Self),"soak-data");if(Directory.Exists(data))Directory.Delete(data,true);Environment.SetEnvironmentVariable("ISLES_TEST","SOAK");Environment.SetEnvironmentVariable("ISLES_DATA",data);
  var bar=StartBars(3,0);var s=new Settings{Motion="on"};s.Save(Env.FileIn("settings.txt"));var m=Run(isles,"trial "+(int)(minutes*60+120));Wait(()=>Vis()==0);Pump(8000);var g=Guard_(m);
  Action<string> line=t=>{m.Refresh();g.Refresh();Console.WriteLine("{0,-26} private {1:0.0} + {2:0.0} = {3:0.0} MB | handles {4}+{5} | gdi {6} user {7} | cpu {8:0.0}s+{9:0.0}s",t,m.PrivateMemorySize64/1048576.0,g.PrivateMemorySize64/1048576.0,Priv(m,g)/1048576.0,m.HandleCount,g.HandleCount,GetGuiResources(m.Handle,0),GetGuiResources(m.Handle,1),m.TotalProcessorTime.TotalSeconds,g.TotalProcessorTime.TotalSeconds);};
  line("start");Hook(m,11);for(int i=0;i<60;i++){Hook(m,10);Pump(120);}Pump(3000);line("clipboard 50 items, timer");Hook(m,2);Pump(3000);line("  + notes panel");
  var w=Stopwatch.StartNew();int n=0,next=1,cycles=0;Process win=null;
  while(w.Elapsed.TotalMinutes<minutes&&!m.HasExited){
   Hook(m,n%8);Pump(700);Hook(m,15);Pump(500);Hook(m,16);if(n%3==0)Hook(m,10);if(n%25==24)Hook(m,13);
   if(n%6==0)win=Run(Self,"windows 2 normal -4300 1200 300 200");if(n%6==4){Kill(win);win=null;}n++;cycles++;Pump(600);
   if(w.Elapsed.TotalMinutes>=next){line("minute "+next);next++;}
  }
  Kill(win);Hook(m,14);Hook(m,16);Pump(5000);line("after "+cycles+" cycles");var c=(m.TotalProcessorTime+g.TotalProcessorTime).TotalMilliseconds;var q=Stopwatch.StartNew();Pump(30000);m.Refresh();g.Refresh();Console.WriteLine("idle cpu with everything on: {0:0.000}%",((m.TotalProcessorTime+g.TotalProcessorTime).TotalMilliseconds-c)/q.ElapsedMilliseconds/Environment.ProcessorCount*100);
  for(int i=0;i<14;i++){Hook(m,17);Pump(900);}Pump(5000);line("clipboard at 16 MB limit");
  bool alive=!m.HasExited;Run(isles,"restore").WaitForExit(9000);bool ok=m.WaitForExit(9000)&&Wait(()=>Vis()==3);Console.WriteLine("alive="+alive+" restored="+ok+" errors="+LogText().Split('\n').Count(l=>l.Contains("crash")||l.Contains("failed")||l.Contains("render skipped")));Kill(bar);return alive&&ok?0:1;
 }
}
