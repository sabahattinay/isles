using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Automated tests. The real Windows taskbar is not touched: the guard is tested with fake bar windows.
static partial class Tests {
 [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr h);
 [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr h);
 [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr h,int f);
 [DllImport("user32.dll")] static extern IntPtr SendMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);
 [StructLayout(LayoutKind.Sequential)] struct FLASH{public int size;public IntPtr h;public int flags,count,ms;}
 [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASH f);
 static int pass,fail;static string isles;static List<string> report=new List<string>();
 static void Ok(string id,string name,bool ok,string info=""){if(ok)pass++;else fail++;string l=(ok?"PASS ":"FAIL ")+id+" "+name+(info==""?"":" ["+info+"]");report.Add(l);Console.WriteLine(l);}
 static bool Wait(Func<bool> f,int ms=6000){var s=Stopwatch.StartNew();while(s.ElapsedMilliseconds<ms){Application.DoEvents();if(f())return true;Thread.Sleep(30);}return f();}
 static void Pump(int ms){var s=Stopwatch.StartNew();while(s.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(15);}}
 static string Self{get{return Application.ExecutablePath;}}
 static Process Run(string exe,string args){return Process.Start(new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true});}

 class Plain:Form{public Plain(bool tool){if(tool){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;}StartPosition=FormStartPosition.Manual;}protected override bool ShowWithoutActivation{get{return true;}}}
 static int FakeBars(int n,int hidden){
  var fs=new List<Form>();for(int i=0;i<n;i++){var f=new Plain(true){Text="IslesFakeBar"+Environment.GetEnvironmentVariable("ISLES_TEST"),Bounds=new Rectangle(-31000,i*60,200,48)};f.Show();if(i<hidden)f.Hide();fs.Add(f);}
  Application.Run();return 0;
 }
 static int Windows(int n,string mode,int x,int y,int w,int h){
  for(int i=0;i<n;i++){
   var f=new Plain(false){Text="Isles test "+(i+1),Bounds=new Rectangle(x+i*40,y+i*40,w,h),BackColor=i%2==0?Color.Teal:Color.DarkOrange};
   if(mode=="full"){f.TopMost=true;f.FormBorderStyle=FormBorderStyle.None;f.Bounds=new Rectangle(x,y,w,h);}
   if(mode=="flash")f.Shown+=(q,e)=>{var tm=new System.Windows.Forms.Timer{Interval=700};tm.Tick+=(u,v)=>{tm.Stop();var fi=new FLASH{size=Marshal.SizeOf(typeof(FLASH)),h=((Form)q).Handle,flags=3,count=2,ms=0};FlashWindowEx(ref fi);};tm.Start();};
   f.Show();if(mode=="max")f.WindowState=FormWindowState.Maximized;
  }
  var t=new System.Windows.Forms.Timer{Interval=300};t.Tick+=(s,e)=>{if(Application.OpenForms.Count==0)Application.Exit();};t.Start();Application.Run();return 0;
 }

 static Process StartBars(int n,int hidden){int before=Bars.All().Count;var p=Run(Self,"bars "+n+" "+hidden);Wait(()=>Bars.All().Count==before+n);Thread.Sleep(250);return p;}
 static void Kill(Process p){if(p==null)return;try{if(!p.HasExited)p.Kill();p.WaitForExit(3000);}catch{}}
 static int Vis(){return Bars.All().Count(Bars.IsWindowVisible);}
 static string LogText(){try{return File.ReadAllText(Env.FileIn("isles.log"));}catch{return "";}}
 static Process Guard_(Process main){
  using(var s=new System.Management.ManagementObjectSearcher("select ProcessId from Win32_Process where ParentProcessId="+main.Id+" and Name='IslesGuard.exe'"))
  foreach(System.Management.ManagementObject o in s.Get())return Process.GetProcessById((int)(uint)o["ProcessId"]);return null;}
 static IntPtr ControlOf(Process p){IntPtr f=IntPtr.Zero;Native.EnumWindows((h,x)=>{if(Native.Pid(h)==p.Id&&Native.Title(h)=="IslesControl")f=h;return true;},IntPtr.Zero);return f;}
 static List<IntPtr> DocksOf(Process p){var a=new List<IntPtr>();Native.EnumWindows((h,x)=>{if(Native.Pid(h)==p.Id&&Native.IsWindowVisible(h)&&Native.Frame(h).Height>900)a.Add(h);return true;},IntPtr.Zero);return a;}

 static void GuardTests(){
  var b=StartBars(3,1);Ok("01","setup: 3 bars, 1 already hidden",Vis()==2,Bars.Count());
  var pre=Bars.All().First(h=>!Native.IsWindowVisible(h));
  var m=Run(isles,"trial 60");
  Ok("01","live: all bars hidden",Wait(()=>Vis()==0&&Bars.HasState));
  Ok("01","one dock per display",Wait(()=>DocksOf(m).Count==Native.Monitors().Count),DocksOf(m).Count+"/"+Native.Monitors().Count);
  var second=Run(isles,"trial 5");Ok("01","second copy refuses to start",second.WaitForExit(5000)&&second.ExitCode==3);
  Pump(800);
  Native.PostMessageW(ControlOf(m),0x312,(IntPtr)1,IntPtr.Zero);
  Ok("01","exit shortcut closes and restores",m.WaitForExit(8000)&&Wait(()=>Vis()==2),Bars.Count());
  Ok("01","bar hidden beforehand stays hidden",!Native.IsWindowVisible(pre));
  Ok("01","no leftover state",!Bars.HasState);

  m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(1200);string log=LogText();bool alt=log.LastIndexOf("shortcut=Ctrl+Alt+Shift+T")>log.LastIndexOf("shortcut=Ctrl+Alt+T");
  Native.PostMessageW(ControlOf(m),0x312,(IntPtr)1,IntPtr.Zero);
  if(alt)Ok("01","shortcut conflict: fallback Ctrl+Alt+Shift+T exits and restores",m.WaitForExit(8000)&&Wait(()=>Vis()==2));
  else{Console.WriteLine("SKIP 01 shortcut fallback: Ctrl+Alt+T was free");Run(isles,"restore").WaitForExit();}
  Kill(m);

  m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(600);var sw=Stopwatch.StartNew();m.Kill();
  Ok("01","main process killed: restored",Wait(()=>Vis()==2),sw.ElapsedMilliseconds+" ms");Ok("01","  hidden one still hidden",!Native.IsWindowVisible(pre));Pump(500);

  m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(600);var g=Guard_(m);sw.Restart();g.Kill();
  Ok("01","guard killed: restored and main closes",m.WaitForExit(9000)&&Wait(()=>Vis()==2),sw.ElapsedMilliseconds+" ms");

  m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(600);g=Guard_(m);NtSuspendProcess(m.Handle);sw.Restart();
  Ok("01","main frozen: restored",Wait(()=>Vis()==2,15000),sw.ElapsedMilliseconds+" ms");NtResumeProcess(m.Handle);Ok("01","  closes after thaw",m.WaitForExit(9000));Kill(m);

  m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(600);g=Guard_(m);NtSuspendProcess(g.Handle);m.Kill();g.Kill();Pump(800);
  bool stuck=Vis()==0;var r=Run(isles,"restore");r.WaitForExit(9000);
  Ok("01","both killed: Restore.cmd path restores",stuck&&Wait(()=>Vis()==2),"stuck="+stuck);Ok("01","  hidden one still hidden",!Native.IsWindowVisible(pre));

  m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(600);g=Guard_(m);NtSuspendProcess(g.Handle);m.Kill();g.Kill();Pump(500);
  m=Run(isles,"trial 60");Pump(2500);bool hid=Vis()==0;Run(isles,"restore").WaitForExit(9000);
  Ok("01","restart after double crash, then restore",hid&&m.WaitForExit(8000)&&Wait(()=>Vis()==2));

  m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(600);Kill(b);Pump(900);bool alive=!m.HasExited;b=StartBars(3,0);
  Ok("01","Explorer restart (simulated): Isles survives, new bars hidden",alive&&Wait(()=>Vis()==0)&&!m.HasExited);
  var extra=StartBars(1,0);Ok("01","display added (simulated): its bar hidden",Wait(()=>Vis()==0&&Bars.All().Count==4));
  Kill(extra);Pump(900);Ok("01","display removed (simulated): Isles survives",!m.HasExited);
  Run(isles,"restore").WaitForExit(9000);Ok("01","restore command closes Isles and shows all",m.WaitForExit(8000)&&Wait(()=>Vis()==3),Bars.Count());

  m=Run(isles,"trial 4");m.WaitForExit(15000);string t=LogText();
  Ok("01","timed trial ends by itself, log has before/during/after",t.Contains("trial before bars=3/3")&&t.Contains("trial during bars=0/3")&&t.TrimEnd().Contains("trial after bars=3/3"));
  m=Run(isles,"preview 3");Pump(1800);bool untouched=Vis()==3;m.WaitForExit(9000);Ok("08","preview never hides bars",untouched&&Vis()==3);
  Kill(b);
 }

 static AppItem Fake(string key,int wins,IntPtr mon){var a=new AppItem{Key=key,Name=key,Path="C:\\none\\"+key+".exe"};for(int i=0;i<wins;i++)a.Wins.Add(new Win{H=new IntPtr(key.GetHashCode()&0xffff|(i+1)<<17),Title="t",Mon=mon});return a;}
 static void ClearModel(){foreach(var i in Model.Items)i.Icon.Dispose();Model.Items.Clear();Model.Set=new Settings();}

 static void LogicTests(){
  string f=Env.FileIn("s1.txt");var s=new Settings{MonitorOnly=true};s.Pins.Add(new Pin{Key="exe:ş",Name="Ad\tı",Path="C:\\a b\\x.exe",Args="--p \"1\"",Packaged=false});s.Order.AddRange(new[]{"b","exe:ş","a"});s.Save(f);s.Save(f);
  var t=Settings.Load(f);Ok("07","settings survive restart",t.MonitorOnly&&t.Pins.Count==1&&t.Pins[0].Name=="Ad ı"&&t.Pins[0].Args=="--p \"1\""&&t.Order.SequenceEqual(s.Order));
  File.WriteAllText(f,"garbage");t=Settings.Load(f);Ok("07","damaged settings: defaults, copy kept",t.Pins.Count==0&&File.Exists(f+".bad"));
  string exe,args;Ok("03","launch command parsing",Model.SplitCommand("\"C:\\a b\\x.exe\" --app=1",out exe,out args)&&exe=="C:\\a b\\x.exe"&&args=="--app=1"&&Model.SplitCommand("C:\\a b\\y.exe /z",out exe,out args)&&exe=="C:\\a b\\y.exe"&&args=="/z");

  IntPtr A=new IntPtr(1),B=new IntPtr(2);ClearModel();
  Model.Merge(new[]{Fake("a",1,A),Fake("a",1,B),Fake("b",1,B),Fake("c",1,A)});
  Ok("02","two windows of one app share one icon",Model.Items.Count==3&&Model.Items[0].Wins.Count==2);
  Model.Set.MonitorOnly=true;Ok("05","this-display filter",Model.For(A).Select(i=>i.Key).SequenceEqual(new[]{"a","c"})&&Model.Windows(Model.Items[0],A).Count==1&&Model.For(B).Count==2);
  Model.Set.MonitorOnly=false;Ok("05","all-displays mode",Model.For(A).Count==3&&Model.Windows(Model.Items[0],A).Count==2);
  Model.Move("c","a");Ok("03","reorder",Model.Items.Select(i=>i.Key).SequenceEqual(new[]{"c","a","b"}));
  Model.Set.Pins.Add(new Pin{Key="b",Name="b",Path="C:\\none\\b.exe"});Model.Save();
  Model.Load();Model.Merge(new AppItem[0]);Ok("03","pin stays when closed; order kept after reload",Model.Items.Count==1&&Model.Items[0].Pinned&&Model.Items[0].Wins.Count==0&&Model.Set.Order.SequenceEqual(new[]{"c","a","b"}));
  Model.Merge(new[]{Fake("a",1,A),Fake("c",1,A)});Ok("03","reopened apps return to saved order",Model.Items.Select(i=>i.Key).SequenceEqual(new[]{"c","a","b"}));
  Notice.LastTitle="";Ok("03","missing target shows a warning",!Model.Launch(Model.Items[2])&&Notice.LastTitle=="b could not be opened");Pump(150);

  foreach(var area in new[]{new Rectangle(-4480,991,1920,1080),new Rectangle(0,0,1440,2560),new Rectangle(-2560,883,2560,1440)})
   foreach(var y in new[]{area.Top-50,area.Top+3,area.Top+area.Height/2,area.Bottom-2,area.Bottom+90}){var r=Popup.Place(new Size(300,400),area,area.Right-48,y);if(!area.Contains(r)||r.Right>area.Right-48)Ok("05","popup inside display",false,r.ToString());}
  Ok("05","popups stay inside all three displays, left of the dock",true);
  var big=Popup.Place(new Size(300,5000),new Rectangle(-100,-200,1000,800),852,0);Ok("05","oversized popup is clipped to display",new Rectangle(-100,-200,1000,800).Contains(big));

  var mon=new Rectangle(0,0,1920,1080);
  Ok("06","full screen rule",FullScreen.Covers(mon,mon,false,false)&&!FullScreen.Covers(new Rectangle(0,0,1872,1080),mon,true,true)&&!FullScreen.Covers(mon,mon,true,true)&&FullScreen.Covers(new Rectangle(-1,-1,1922,1082),mon,false,false));
  Ok("05","width follows reserved gap, then scale",IsleDock.Width_(new Mon{Bounds=mon,Work=new Rectangle(0,0,1872,1080)})==48&&IsleDock.Width_(new Mon{Bounds=mon,Work=mon,Dpi=96})==48&&IsleDock.Width_(new Mon{Bounds=mon,Work=mon,Dpi=144})==72);
 }

 static IntPtr LP(int x,int y){return (IntPtr)((y<<16)|(x&0xffff));}
 static void DockTests(){
  var real=Native.Monitors();var A=real[0];ClearModel();
  Func<Mon,int,Mon> clone=(m,dpi)=>new Mon{H=m.H,Bounds=m.Bounds,Work=m.Bounds,Dpi=dpi};
  App.SyncMonitors(new List<Mon>{clone(A,96)});var d=App.Docks[0];Ok("05","empty list: dock still drawn",d.Total==0&&d.ShownCount==0&&d.Visible);
  App.SyncMonitors(real);Ok("05","display added: docks follow",App.Docks.Count==real.Count);
  App.SyncMonitors(new List<Mon>());Ok("05","no display reported (sleep): docks kept",App.Docks.Count==real.Count);
  App.SyncMonitors(new List<Mon>{clone(A,96)});Ok("05","display removed: docks follow",App.Docks.Count==1);
  App.SyncMonitors(new List<Mon>{clone(A,144)});Ok("05","scale changed to 150%: dock rebuilt",App.Docks.Count==1&&App.Docks[0].Width==72);
  App.SyncMonitors(new List<Mon>{clone(A,96)});d=App.Docks[0];
  Model.Merge(Enumerable.Range(0,80).Select(i=>Fake("app"+i.ToString("00"),1,A.H)));d.UpdateDock();
  Ok("05","80 icons: middle island fits between the others",d.Total==80&&d.ShownCount<80&&d.Middle.Top>86&&d.Middle.Bottom<d.CellCenter("#clock")-d.Top-30&&d.CellCenter("#exit")==IsleDock.None,d.ShownCount+" shown");
  SendMessageW(d.Handle,0x20A,(IntPtr)(-120<<16),IntPtr.Zero);string first=d.ItemAt(new Point(d.Left+5,d.IconCenter("app01")));Ok("05","wheel scrolls the icons",first=="app01"&&d.ItemAt(new Point(d.Left+5,d.Top+d.Middle.Top+6+44+10))=="app01");
  using(var m=App.BuildMenu(d,null))Ok("05","overflow menu lists all apps",m.Items.Cast<ToolStripItem>().Any(i=>i.Text=="All apps"));
  ClearModel();Model.Merge(new[]{Fake("a",1,A.H),Fake("b",2,A.H),Fake("c",1,A.H)});d.UpdateDock();
  int y0=d.IconCenter("a")-d.Top,y2=d.IconCenter("c")-d.Top;
  SendMessageW(d.Handle,0x201,(IntPtr)1,LP(20,y0));SendMessageW(d.Handle,0x200,(IntPtr)1,LP(20,y0+20));SendMessageW(d.Handle,0x200,(IntPtr)1,LP(20,y2));SendMessageW(d.Handle,0x202,IntPtr.Zero,LP(20,y2));
  Ok("03","drag icon from first to last",Model.Items.Select(i=>i.Key).SequenceEqual(new[]{"b","c","a"}),String.Join(",",Model.Items.Select(i=>i.Key)));
  Ok("03","dragged order is saved",Settings.Load(Env.FileIn("settings.txt")).Order.SequenceEqual(new[]{"b","c","a"}));
  using(var img=d.Draw()){int soft=0;for(int y=d.Middle.Top;y<d.Middle.Top+14;y++)for(int x=0;x<16;x++){int al=img.GetPixel(x,y).A;if(al>0&&al<255)soft++;}Ok("06","soft corners kept",soft>0&&img.GetPixel(0,d.Middle.Top).A==0,soft+" px");}
  Model.Set.Pins.Add(new Pin{Key="z",Name="z",Path="C:\\none\\z.exe"});Model.Merge(new[]{Fake("a",1,A.H),Fake("b",2,A.H),Fake("c",1,A.H)});App.Active=Model.Items.Find(i=>i.Key=="a").Wins[0].H;d.UpdateDock();
  using(var img=d.Draw())using(var z=new Bitmap(d.Width*4,d.Middle.Height*4)){using(var g=Graphics.FromImage(z)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;g.DrawImage(img,new Rectangle(0,0,z.Width,z.Height),d.Middle.Left-2,d.Middle.Top,d.Width,d.Middle.Height,GraphicsUnit.Pixel);}z.Save(Path.Combine(Path.GetDirectoryName(Self),"icon-states.png"));
   Func<string,string> look=k=>{int cy=d.IconCenter(k)-d.Top;var sb=new System.Text.StringBuilder();for(int y=cy-16;y<cy+16;y++)for(int x=3;x<d.Width-3;x++)sb.Append(img.GetPixel(x,y).ToArgb());return sb.ToString();};
   Ok("02","active, open, two-window and closed icons all look different",new[]{"a","b","c","z"}.Select(look).Distinct().Count()==4);}
  Model.Set.Pins.Clear();App.Active=IntPtr.Zero;
  string p0=Pomodoro.Remaining;SendMessageW(d.Handle,0x201,(IntPtr)1,LP(20,d.CellCenter("#pomo")-d.Top));bool ran=Pomodoro.Running;Pump(1200);bool moved=Pomodoro.Remaining!=p0;SendMessageW(d.Handle,0x201,(IntPtr)1,LP(20,d.CellCenter("#pomo")-d.Top));bool paused=!Pomodoro.Running;Pomodoro.Reset();
  Ok("06","Pomodoro start, pause, reset",p0=="25:00"&&ran&&moved&&paused&&Pomodoro.Remaining=="25:00");
  App.SyncFullScreen(new HashSet<IntPtr>{A.H});bool hidden=!d.Visible;App.SyncFullScreen(new HashSet<IntPtr>());Ok("06","dock hides and returns on its display",hidden&&d.Visible);
  App.Menu=null;App.ShowMenu(d,Model.Items[0],d.Monitor.Bounds.Bottom-3);var mr=App.Menu.Bounds;Pump(200);Ok("04","context menu inside display",d.Monitor.Bounds.Contains(mr)&&mr.Right<=d.Left,mr.ToString());
  if(App.Menu!=null)App.Menu.Close();Pump(200);
  var main=clone(A,96);var hdmi=clone(A,96);hdmi.H=new IntPtr(5191);hdmi.Bounds=hdmi.Work=new Rectangle(-1920,0,1920,1080);
  App.SyncMonitors(new List<Mon>{main,hdmi});var external=App.Docks[1];
  Sheet.Toggle(external,"notes",()=>new NotesSheet(external));
  var note=(NotesSheet)Sheet.Current;note.New();note.Text_="HDMI\r\nİstanbul, öğle arası";string expected=note.Text_;
  App.DisplayChanged();App.SyncMonitors(new List<Mon>{main});
  Ok("05","disconnect HDMI with an open draft",App.Docks.Count==1&&Sheet.Current==note&&note.Home==App.Docks[0]&&main.Bounds.Contains(note.Bounds)&&note.Text_==expected);
  Sheet.CloseAll();Notes.Forget();
 }

 static void WindowTests(){
  var mons=Native.Monitors();var mon=mons.Find(m=>m.Bounds.Width==1920)??mons[0];ClearModel();App.shift=56;App.SyncMonitors(new List<Mon>{mons[0]});App.SyncMonitors(mons);
  var d=App.Docks.Find(x=>x.Monitor.H==mon.H);
  var before=Native.GetForegroundWindow();
  var p=Run(Self,"windows 2 normal "+(mon.Bounds.Left+100)+" "+(mon.Bounds.Top+100)+" 420 260");
  Func<AppItem> item=()=>{Model.Scan();return Model.Items.Find(i=>i.Wins.Any(w=>Native.Pid(w.H)==p.Id));};
  Wait(()=>{var i=item();return i!=null&&i.Wins.Count==2;});var it=item();
  Ok("02","real windows: two windows, one icon",it!=null&&it.Wins.Count==2);
  var h1=it.Wins.Find(w=>w.Title.EndsWith("1")).H;var h2=it.Wins.Find(w=>w.Title.EndsWith("2")).H;
  Model.Set.MonitorOnly=true;App.UpdateAll();string key=it.Key;
  Previews.Hide_();Model.Set.MonitorOnly=false;
  var q1=Run(Self,"windows 1 normal "+(mon.Bounds.Left+700)+" "+(mon.Bounds.Top+100)+" 420 260");Wait(()=>{Model.Scan();return Model.Items.Any(i=>i.Wins.Any(w=>Native.Pid(w.H)==q1.Id));});
  Ok("02","same app in another process joins the same icon",item().Wins.Count==3);Kill(q1);Wait(()=>item().Wins.Count==2);
  App.UpdateAll();d.Click_(item());Pump(250);var pv=Previews.Current;
  Ok("04","two live previews, one card each",pv!=null&&pv.Cards==2&&Previews.LiveThumbs==2);
  Ok("04","preview opens left of dock, inside display",pv!=null&&mon.Bounds.Contains(pv.Bounds)&&pv.Bounds.Right<=d.Left);
  if(pv!=null){
   Pump(400);using(var b=new Bitmap(pv.Width,pv.Height)){using(var g=Graphics.FromImage(b))g.CopyFromScreen(pv.Location,Point.Empty,pv.Size);b.Save(Path.Combine(Path.GetDirectoryName(Self),"preview-panel.png"));}
   Native.ShowWindowAsync(h1,6);Wait(()=>Native.IsIconic(h1));Model.Scan();Previews.Refresh_(false);Pump(200);
   Ok("04","minimized window: title and icon instead of live view",pv.Cards==2&&Previews.LiveThumbs==1);
   int c=Model.Windows(item(),mon.H).FindIndex(w=>w.H==h1);var r=pv.Card(c);SendMessageW(pv.Handle,0x201,(IntPtr)1,LP(r.Left+60,r.Top+80));
   Ok("04","card click restores that window, preview closes",Wait(()=>!Native.IsIconic(h1))&&Previews.Current==null&&Previews.LiveThumbs==0);
   Previews.Open(d,item());pv=Previews.Current;Pump(100);c=Model.Windows(item(),mon.H).FindIndex(w=>w.H==h2);var x=pv.CloseBox(c);SendMessageW(pv.Handle,0x201,(IntPtr)1,LP(x.Left+10,x.Top+10));
   bool gone=Wait(()=>!Native.IsWindow(h2));Model.Scan();Previews.Refresh_(false);Ok("04","close box closes only that window",gone&&Native.IsWindow(h1)&&Previews.Current!=null&&Previews.Current.Cards==1);
   Previews.Hide_();var self=Process.GetCurrentProcess();var me=self.Handle;for(int i=0;i<10;i++){Previews.Open(d,item());Pump(15);Previews.Hide_();}GC.Collect();GC.WaitForPendingFinalizers();
   int gdi=GetGuiResources(me,0),usr=GetGuiResources(me,1);for(int i=0;i<100;i++){Previews.Open(d,item());Pump(10);Previews.Hide_();}GC.Collect();GC.WaitForPendingFinalizers();
   int gdi2=GetGuiResources(me,0),usr2=GetGuiResources(me,1);GC.KeepAlive(self);Ok("04","100 previews leave nothing behind",Previews.LiveThumbs==0&&gdi>0&&usr>0&&gdi2-gdi<=5&&usr2-usr<=5,"gdi "+gdi+">"+gdi2+" user "+usr+">"+usr2);
  }
  if(mons.Count>1){var other=mons.Find(m=>m.H!=mon.H);Native.SetWindowPos(h1,IntPtr.Zero,other.Bounds.Left+100,other.Bounds.Top+100,0,0,0x15);Model.Set.MonitorOnly=true;Pump(200);
   Ok("05","window moved to another display: icon follows",Wait(()=>{var i=item();return Model.For(other.H).Contains(i)&&!Model.For(mon.H).Contains(i);}));Model.Set.MonitorOnly=false;}
  // The mouse position is simulated; the real mouse is not touched.
  var rp=Pointer.Pos;var ro=Pointer.Over;Native.SetWindowPos(h1,IntPtr.Zero,mon.Bounds.Left+100,mon.Bounds.Top+100,0,0,0x15);Pump(200);item();App.UpdateAll();
  Point at=new Point(d.Left+d.Width/2,d.IconCenter(key));Pointer.Pos=()=>at;Pointer.Over=q=>d.Handle;bool hov=Wait(()=>{d.HoverTick();return Previews.Current!=null;},2000);at=new Point(mon.Bounds.Left+300,mon.Bounds.Bottom-200);bool hid2=Wait(()=>{Previews.Refresh_(true);return Previews.Current==null;},2000);Pointer.Pos=rp;Pointer.Over=ro;
  Ok("04","hover opens preview, leaving closes it",hov&&hid2,"open="+hov+" close="+hid2);
  it=item();
  Pointer.Pos=()=>new Point(d.Left+d.Width/2,d.IconCenter(key));Pointer.Over=q=>d.Handle;
  var fg=Model.Foreground;var request=Model.RequestFocus;
  try{
   // Tests are background processes. Simulate only the foreground entitlement.
   IntPtr active=h1;int requests=0;
   Model.Foreground=()=>active;
   Model.RequestFocus=h=>{requests++;if(Native.IsIconic(h))return false;active=h;return true;};
   d.Click_(it);bool reduced=Wait(()=>Native.IsIconic(h1),800);
   active=IntPtr.Zero;
   var restoreTime=Stopwatch.StartNew();d.Click_(it);
   bool restored=Wait(()=>!Native.IsIconic(h1)&&active==h1,800);
   Ok("W92","real minimize and restore, simulated foreground permission",reduced&&restored,"min="+reduced+" restore="+restored+" "+restoreTime.ElapsedMilliseconds+" ms");
   bool quick=true;
   for(int n=0;n<4;n++){
    int beforeRequests=requests;
    d.Click_(it);d.Click_(it);Pump(200);
    quick&=!Native.IsIconic(h1)&&requests>beforeRequests;
   }
   Ok("W92","four rapid double clicks end restored",quick);
   d.HoverTick();Pump(430);d.HoverTick();Ok("W92","click does not reopen preview",Previews.Current==null);
   active=IntPtr.Zero;d.Click_(it);Ok("W92","background window requests focus without minimizing",active==h1&&!Native.IsIconic(h1));
  }finally{Model.CancelSwitch();Model.Foreground=fg;Model.RequestFocus=request;Pointer.Pos=rp;Pointer.Over=ro;Previews.Hide_();}
  it=item();Ok("03","pin real app",it.Path!=""&&File.Exists(it.Path));Model.TogglePin(it);using(var m=App.BuildMenu(d,Model.Items.Find(i=>i.Key==it.Key))){var tx=m.Items.Cast<ToolStripItem>().Select(i=>i.Text).ToList();
   Ok("04","menu has open, unpin, close, settings, exit",tx.Contains("Open new window")&&tx.Contains("Unpin")&&tx.Contains("Close window")&&tx.Contains("Settings")&&tx.Any(t=>t.StartsWith("Exit")));}
  Model.Close(h1);p.WaitForExit(4000);Model.Scan();var closed=Model.Items.Find(i=>i.Key==it.Key);Ok("02","closed pinned app stays as closed icon",closed!=null&&closed.Pinned&&closed.Wins.Count==0);
  Model.TogglePin(closed);Ok("03","unpin closed app removes it",!Model.Items.Any(i=>i.Key==it.Key));
  var np=new AppItem{Key="x",Name="Test",Path=Self,Args="touch"};string mark=Env.FileIn("touched");Ok("03","closed app launches from icon",Model.Launch(np)&&Wait(()=>File.Exists(mark)));

  var was=FullScreen.Find(mons);Ok("06","test display is not full screen before test",!was.Contains(mon.H),"already full screen elsewhere: "+was.Count);
  p=Run(Self,"windows 1 full "+mon.Bounds.Left+" "+mon.Bounds.Top+" "+mon.Bounds.Width+" "+mon.Bounds.Height);
  bool fu=Wait(()=>FullScreen.Find(mons).Contains(mon.H),4000);var set=FullScreen.Find(mons);App.SyncFullScreen(set);
  Ok("06","full screen window hides only its display's dock",fu&&set.Count==was.Count+1&&was.All(set.Contains)&&!d.Visible&&App.Docks.All(q=>q.Visible==!set.Contains(q.Monitor.H)));
  Kill(p);Wait(()=>!FullScreen.Find(mons).Contains(mon.H));App.SyncFullScreen(FullScreen.Find(mons));Ok("06","dock returns afterwards",d.Visible);
  p=Run(Self,"windows 1 max "+(mon.Bounds.Left+100)+" "+(mon.Bounds.Top+100)+" 500 300");Wait(()=>{var i=item();return i!=null;});Pump(700);
  Ok("06","maximized window keeps dock",Native.IsZoomed(item().Wins[0].H)&&!FullScreen.Find(mons).Contains(mon.H));Kill(p);
  if(before!=IntPtr.Zero)Native.SetForegroundWindow(before);
 }
 static void StartupTests(){
  string reg=null;Startup.Read=()=>reg;Startup.Write=v=>reg=v; // the real startup entry is not touched
  bool off=!Startup.Enabled;Startup.Enabled=true;bool on=Startup.Enabled;Startup.Enabled=false;Ok("07","start with Windows: off by default, on, off again",off&&on&&!Startup.Enabled);
 }

 [STAThread] static int Main(string[] a){
  Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
  if(a.Length>0&&a[0]=="bars")return FakeBars(int.Parse(a[1]),int.Parse(a[2]));
  if(a.Length>0&&a[0]=="windows")return Windows(int.Parse(a[1]),a[2],int.Parse(a[3]),int.Parse(a[4]),int.Parse(a[5]),int.Parse(a[6]));
  if(a.Length>0&&a[0]=="touch"){File.WriteAllText(Env.FileIn("touched"),"1");return 0;}
  if(a.Length>0&&a[0]=="bench")return Bench.Run(a.Contains("clock")?2:a.Contains("vblank")?1:0);
  if(a.Length>2&&a[0]=="soak")return Soak(a[1],double.Parse(a[2],System.Globalization.CultureInfo.InvariantCulture));
  if(a.Length>2&&a[0]=="shots")return Shots(a[1],a[2]);
  isles=Path.GetFullPath(a[0]);string data=Path.Combine(Path.GetDirectoryName(Self),"data");if(Directory.Exists(data))Directory.Delete(data,true);
  Environment.SetEnvironmentVariable("ISLES_TEST","T"+Process.GetCurrentProcess().Id);Environment.SetEnvironmentVariable("ISLES_DATA",data);
  Application.EnableVisualStyles();
  Look.Refresh(Model.Set);
  string only=Environment.GetEnvironmentVariable("ISLES_ONLY");foreach(var t in new Action[]{LogicTests,TextTests,ClipCost,GlassTests,QuickTests,LookTests,DockTests,MotionTests,WindowTests,StartupTests,FindingTests,SystemTests,ToolTests,PrefTests,DesignTests,StabilityTests,GuardTests})
   if(only==null||only.Split(',').Contains(t.Method.Name))try{t();}catch(Exception e){Ok("--",t.Method.Name+" stopped",false,e.ToString());}
  Previews.Hide_();string sum="PASS="+pass+" FAIL="+fail;Console.WriteLine(sum);report.Add(sum);File.WriteAllLines(Path.Combine(Path.GetDirectoryName(Self),"results.txt"),report);
  return fail==0?0:1;
 }
}
