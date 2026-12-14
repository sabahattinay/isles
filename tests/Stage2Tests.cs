using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// 0.2.0: Codex findings (F1-F3) and appearance/smoothness (V1-V4).
static partial class Tests {
 static Dictionary<string,string> Snapshot(){return Directory.GetFiles(Env.Data).Where(f=>!f.EndsWith("preview.log")).ToDictionary(f=>f,f=>Convert.ToBase64String(File.ReadAllBytes(f)));}
 static bool Same(Dictionary<string,string> a,Dictionary<string,string> b){return a.Count==b.Count&&a.All(x=>b.ContainsKey(x.Key)&&b[x.Key]==x.Value);}
 static void FindingTests(){
  string f=Env.FileIn("settings.txt");ClearModel();
  // 1. Preview isolation
  var s=new Settings{MonitorOnly=true};s.Pins.Add(new Pin{Key="exe:keep",Name="Keep",Path="C:\\none\\keep.exe"});s.Order.Add("exe:keep");s.Save(f);
  var snap=Snapshot();var p=Run(isles,"preview 6");Pump(1500);var w=Run(Self,"windows 1 normal -4300 1200 300 200");Pump(3000);
  bool same=Same(snap,Snapshot());p.WaitForExit(9000);Ok("F1","preview: new app opens, no settings file changes",same&&Same(snap,Snapshot()));Kill(w);
  var bars=StartBars(3,0);
  p=Run(isles,"preview 12");Pump(1200);var m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(800);w=Run(Self,"windows 1 normal -4300 1200 300 200");Pump(2500);
  var t=Settings.Load(f);Ok("F1","preview and main together: pin and display choice kept",!m.HasExited&&!p.HasExited&&t.Pins.Count==1&&t.MonitorOnly,"pins="+t.Pins.Count+" thisDisplay="+t.MonitorOnly);
  Run(isles,"restore").WaitForExit(9000);m.WaitForExit(8000);p.WaitForExit(14000);t=Settings.Load(f);Ok("F1","  still kept after both close",t.Pins.Count==1&&t.MonitorOnly);Kill(w);
  snap=Snapshot();Env.ReadOnly=true;Model.Load();Model.Scan();App.SetMode(false);Model.Set.Order.Reverse();Model.TogglePin(Model.Items[0]);App.SetLook(x=>x.Theme="light");bool blocked=false;try{Startup.Enabled=true;}catch(InvalidOperationException){blocked=true;}
  Ok("F1","preview: pin, order, display, theme, startup are never written",Same(snap,Snapshot())&&blocked&&!Startup.Enabled);Env.ReadOnly=false;

  // 2. Order history limit
  ClearModel();IntPtr A=new IntPtr(1);Model.Merge(new[]{Fake("open-old",1,A)});
  for(int i=0;i<260;i++)Model.Merge(new[]{Fake("open-old",1,A),Fake("once"+i,1,A)});
  Ok("F2","260 other apps later the open app keeps its place",Model.Set.Order[0]=="open-old"&&Model.Set.Order.Count==200,"order="+Model.Set.Order.Count);
  Model.Move("open-old","once259");Ok("F2","  and can still be moved",Model.Items.Last().Key=="open-old");
  ClearModel();Model.Set.Pins.Add(new Pin{Key="pin",Name="pin",Path="C:\\none\\p.exe"});Model.Merge(Enumerable.Range(0,230).Select(i=>Fake("o"+i,1,A)));
  bool all=Model.Set.Order.Count==231;Model.Move("o229","o0");Ok("F2","230 open apps exceed the limit, none lost, reorder works",all&&Model.Items.FindIndex(i=>i.Key=="o229")<Model.Items.FindIndex(i=>i.Key=="o0"));
  Model.Merge(new[]{Fake("o5",1,A),Fake("new",1,A)});Ok("F2","closed history is trimmed, pin and open stay",Model.Set.Order.Count==200&&new[]{"pin","o5","new"}.All(Model.Set.Order.Contains));

  // 3. Recovery shows only recorded taskbars
  Kill(bars);bars=StartBars(3,3);foreach(var x in Directory.GetFiles(Env.Data,"taskbars.*"))File.Delete(x);
  var r=Run(isles,"restore");r.WaitForExit(12000);Ok("F3","3 bars hidden by others, no record: restore opens none",Vis()==0&&r.ExitCode==Guard.NothingRecorded,"visible="+Bars.Count()+" exit="+r.ExitCode);
  r=Run(isles,"show-all-taskbars");r.WaitForExit(9000);Ok("F3","explicit show-all opens every bar",Wait(()=>Vis()==3)&&r.ExitCode==0);
  var three=Bars.All();Native.ShowWindowAsync(three[2],0);Wait(()=>Vis()==2);
  Action crash=()=>{m=Run(isles,"trial 60");Wait(()=>Vis()==0);Pump(600);var g=Guard_(m);NtSuspendProcess(g.Handle);m.Kill();g.Kill();Pump(500);};
  string st=Env.FileIn("taskbars.state");
  crash();bool stuck=Vis()==0;Run(isles,"restore").WaitForExit(9000);Ok("F3","double crash: only the 2 hidden by Isles return",stuck&&Wait(()=>Vis()==2)&&!Native.IsWindowVisible(three[2]));
  crash();File.WriteAllText(st,"12 garb");Run(isles,"restore").WaitForExit(9000);Ok("F3","double crash, record damaged: second copy is used",Wait(()=>Vis()==2)&&!Native.IsWindowVisible(three[2]));
  crash();File.WriteAllText(st,"");File.WriteAllText(st+".bak","x");r=Run(isles,"restore");r.WaitForExit(12000);Ok("F3","both copies damaged: opens none, tells the user",Vis()==0&&r.ExitCode==Guard.NothingRecorded&&LogText().Contains("record damaged"));
  Run(isles,"show-all-taskbars").WaitForExit(9000);Ok("F3","  show-all still rescues",Wait(()=>Vis()==3));Kill(bars);
 }

 static double Lum(Color c){Func<int,double> f=v=>{double x=v/255.0;return x<=.03928?x/12.92:Math.Pow((x+.055)/1.055,2.4);};return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
 static double Contrast(Color a,Color b){double x=Lum(a),y=Lum(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
 static Color Over(Color c,int a,Color b){return Color.FromArgb((c.R*a+b.R*(255-a))/255,(c.G*a+b.G*(255-a))/255,(c.B*a+b.B*(255-a))/255);}
 static string Pixels(Bitmap b){var sb=new System.Text.StringBuilder();for(int y=0;y<b.Height;y+=3)for(int x=0;x<b.Width;x+=3)sb.Append(b.GetPixel(x,y).ToArgb());return sb.ToString();}
 static void LookTests(){
  var s=new Settings();Ok("V1","defaults: dark, Windows setting for glass and motion",s.Theme=="dark"&&s.Glass=="auto"&&s.Motion=="auto");
  bool realT=Look.SysTransparency;double worst=99;string where="";
  foreach(var th in new[]{"dark","light"})foreach(var gl in new[]{"solid","subtle","medium","clear"}){s.Theme=th;s.Glass=gl;s.Blur=false;Look.SysTransparency=true;Look.Apply(s,false,false);
   foreach(var bg in new[]{Color.Black,Color.White})foreach(var c in new[]{Look.Text,Look.Sub,Look.Mint,Look.Lilac}){double k=Contrast(c,Over(Look.Back,Look.Alpha,bg));if(k<worst){worst=k;where=th+" "+gl;}}}
  Ok("V1","text readable on every theme and glass level, black or white behind (4.5:1)",worst>=4.5,"worst "+worst.ToString("0.00")+" "+where);
  Look.SysTransparency=realT;bool st=Look.SysTransparency,sa=Look.SysAnimations;s=new Settings{Glass="clear"};
  Look.SysTransparency=false;Look.Apply(s,false,false);bool noBlur=!Look.Blur&&Look.Glass==0&&Look.Alpha==255;s.Glass="auto";Look.Apply(s,false,false);bool solid=Look.Glass==0&&Look.Alpha==255;
  Look.SysTransparency=true;Look.Apply(s,true,false);bool on=Look.Glass==2&&Look.Blur==Look.BlurAvailable;Look.Apply(s,false,true);bool hc=Look.Glass==0;
  Ok("V1","blur only with Windows transparency; otherwise solid; high contrast solid",noBlur&&solid&&on&&hc);
  s.Theme="auto";Look.Apply(s,true,false);bool li=Look.Light;Look.Apply(s,false,false);Ok("V1","theme follows Windows when chosen",li&&!Look.Light);
  Look.SysAnimations=false;s.Motion="auto";Look.Apply(s,false,false);bool m1=!Look.Motion;s.Motion="on";Look.Apply(s,false,false);bool m2=Look.Motion;s.Motion="off";Look.SysAnimations=true;Look.Apply(s,false,false);Ok("V2","reduce motion: Windows setting followed, user can override",m1&&m2&&!Look.Motion);
  Look.SysTransparency=st;Look.SysAnimations=sa;
  string f=Env.FileIn("s2.txt");new Settings{Theme="light",Glass="clear",Motion="off",Blur=false}.Save(f);var t=Settings.Load(f);Ok("V1","appearance choices survive restart",t.Theme=="light"&&t.Glass=="clear"&&t.Motion=="off"&&!t.Blur);
  File.WriteAllText(f,"isles-settings 1\nmonitorOnly\t1\npin\ta\tA\tC:\\a.exe\t\t0\norder\ta\n");t=Settings.Load(f);Ok("V1","0.1.0 settings file still loads",t.MonitorOnly&&t.Pins.Count==1&&t.Order.Count==1&&t.Theme=="dark");
  Func<string,string,string,int> bf=Badges.FromTitle;
  Ok("V3","badge: supported apps' own formats",bf("app:5319275a.whatsappdesktop_cv1g1gvanyjgm!app","WhatsApp","(3) WhatsApp")==3&&bf("id:msedge._crx_abc","WhatsApp Web","WhatsApp Web - (12) WhatsApp Web")==12&&bf("exe:c:\\x\\telegram.exe","Telegram Desktop","Telegram (7)")==7&&bf("id:com.squirrel.discord.discord","Discord","(2) Discord | #x")==2);
  Ok("V3","badge: tabs, documents and folders never become a count",bf("id:chrome","Google Chrome","(7) Google Chrome tips - Google Chrome")==0&&bf("id:microsoft.windows.explorer","Windows Explorer","(12) Windows Explorer notes")==0&&bf("exe:c:\\w\\explorer.exe","Windows Explorer","(12) Windows Explorer")==0&&bf("id:chrome","Google Chrome","(3) WhatsApp - Google Chrome")==0&&bf("exe:c:\\n\\notepad.exe","Notepad","(2) Notepad")==0
   &&bf("exe:c:\\x\\telegram.exe","Telegram Desktop","Telegram (x)")==0&&bf("exe:c:\\x\\telegram.exe","Telegram Desktop","(5) Telegram tips")==0&&bf("id:com.squirrel.discord.discord","Discord","(2) Discordant")==0&&bf("id:msedge._crx_abc","Mail","Mail - (4) Mail rules explained")==0&&bf("app:5319275a.whatsappdesktop_x!app","WhatsApp","(0) WhatsApp")==0);
  Ok("F1","timed preview keeps its length with extra options",App.Seconds(new[]{"preview","60","effects","light"})==60&&App.Seconds(new[]{"preview"})==0);
  using(var b=new Bitmap(20,20)){Func<Color,int> tone=c=>{using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);using(var q=new SolidBrush(c))g.FillRectangle(q,4,4,12,12);}return IsleDock.Tone(b);};
   Ok("V1","white and black icons get a contrast plate, coloured ones do not",tone(Color.White)==1&&tone(Color.Black)==-1&&tone(Color.OrangeRed)==0&&tone(Color.MediumSeaGreen)==0);}
  Look.Refresh(Model.Set);
 }
 static void Mode(string motion,string glass,string theme){Model.Set.Motion=motion;Model.Set.Glass=glass;Model.Set.Theme=theme;App.RefreshLook();}
 static void MotionTests(){
  var real=Native.Monitors();var A=real[0];ClearModel();App.shift=56;App.SyncMonitors(new List<Mon>{new Mon{H=A.H,Bounds=A.Bounds,Work=A.Work,Dpi=97,Device=A.Device}});var d=App.Docks[0];
  Mode("off","solid","dark");Model.Merge(new[]{Fake("a",1,A.H),Fake("b",1,A.H),Fake("c",1,A.H)});d.UpdateDock();
  d.SetHover("b");Model.Merge(new[]{Fake("a",1,A.H),Fake("b",1,A.H),Fake("c",1,A.H),Fake("d",1,A.H)});d.UpdateDock();
  Ok("V2","motion off: instant, no growth, no animation thread",d.SlotSize("d")==1&&d.Grow("b")==0&&!d.Animating&&!d.PacerStarted);d.SetHover(null);
  Mode("on","solid","dark");Pump(400);int frames=0;IsleDock.OnFrame=(q,ms)=>frames++;
  int y0=d.IconCenter("b");d.SetHover("b");bool run=d.Animating;bool done=Wait(()=>!d.Animating,2000);
  Ok("V2","hover grows the icon, then the loop stops",run&&done&&d.Grow("b")==1&&frames>2,frames+" frames, vblank="+d.Vblank);
  Ok("V2","click target does not move while hovered",d.IconCenter("b")==y0&&d.ItemAt(new Point(d.Left+5,y0-20))=="b"&&d.ItemAt(new Point(d.Left+5,y0+20))=="b"&&d.ItemAt(new Point(d.Left+5,y0-24))=="a"&&d.ItemAt(new Point(d.Left+5,y0+24))=="c");
  d.SetHover("c");bool blending=Wait(()=>d.Grow("b")>0&&d.Grow("b")<1&&d.Grow("c")>0&&d.Grow("c")<1,300);
  Ok("W92","hover crossfade and stable hit targets",blending&&d.IconCenter("b")==y0&&Wait(()=>!d.Animating));
  d.SetHover(null);Wait(()=>!d.Animating);frames=0;Pump(1500);Ok("V2","idle: zero animation frames",frames==0&&!d.Animating);
  Model.Merge(new[]{Fake("a",1,A.H),Fake("b",1,A.H),Fake("c",1,A.H),Fake("d",1,A.H),Fake("e",1,A.H)});d.UpdateDock();float first=d.SlotSize("e"),mn=1;bool mono=true;float last=0;
  var guard=Stopwatch.StartNew();while(d.Animating&&guard.ElapsedMilliseconds<3000){Application.DoEvents();float v=d.SlotSize("e");if(v<last)mono=false;if(v>0&&v<1)mn=Math.Min(mn,v);last=v;}
  Ok("V2","opening app: island grows smoothly",first==0&&mn<1&&mono&&d.SlotSize("e")==1);
  Model.Merge(new[]{Fake("b",1,A.H),Fake("c",1,A.H),Fake("d",1,A.H),Fake("e",1,A.H)});d.UpdateDock();bool ghost=d.SlotSize("a")>0;string hit=null;for(int y=d.Middle.Top-30;y<d.Middle.Bottom+30;y++)if(d.ItemAt(new Point(d.Left+5,d.Top+y))=="a")hit="a";
  Ok("V2","closing app shrinks in place and is not clickable",ghost&&hit==null&&Wait(()=>!d.Animating)&&d.ShownCount==4&&d.SlotSize("a")==0);
  // If the island grows between press and release, the wrong app does not open: the icon's identity is what counts.
  var target=Model.Items.Find(i=>i.Key=="c");target.Wins.Clear();target.Name="Pressed";d.UpdateDock();int yc=d.IconCenter("c")-d.Top;SendMessageW(d.Handle,0x201,(IntPtr)1,LP(20,yc));
  var more=new[]{"b","c","d","e","f","g"}.Select(k=>Fake(k,k=="c"?0:1,A.H)).ToList();more[1].Name="Pressed";Model.Merge(more);d.UpdateDock();Notice.LastTitle="";SendMessageW(d.Handle,0x202,IntPtr.Zero,LP(20,yc));
  Ok("V2","island resizes between press and release: pressed app is used",Notice.LastTitle=="Pressed could not be opened",Notice.LastTitle);Wait(()=>!d.Animating);
  Model.Merge(new[]{"b","c","d","e"}.Select(k=>Fake(k,1,A.H)));d.UpdateDock();Wait(()=>!d.Animating);
  d.SetHover("c");Wait(()=>!d.Animating);int yb=d.IconCenter("b")-d.Top,ye=d.IconCenter("e")-d.Top;
  SendMessageW(d.Handle,0x201,(IntPtr)1,LP(20,yb));SendMessageW(d.Handle,0x200,(IntPtr)1,LP(20,yb+20));SendMessageW(d.Handle,0x200,(IntPtr)1,LP(20,ye));SendMessageW(d.Handle,0x202,IntPtr.Zero,LP(20,ye));
  Ok("V2","dragging works with animations on",Model.Items.Select(i=>i.Key).SequenceEqual(new[]{"c","d","e","b"}),String.Join(",",Model.Items.Select(i=>i.Key)));
  App.SyncFullScreen(new HashSet<IntPtr>{A.H});bool gone=!d.Visible&&!d.Animating;App.SyncFullScreen(new HashSet<IntPtr>());bool back=d.Visible;Wait(()=>!d.Animating);Ok("V4","return from full screen fades in and settles",gone&&back&&!d.Animating);
  // Badge drawing
  d.SetHover(null);var chat=new[]{Fake("a",1,A.H),Fake("b",1,A.H),Fake("c",1,A.H)};chat[0].Name="Discord";chat[0].Key="exe:c:\\x\\discord.exe";chat[0].Wins[0].Title="(5) Discord";Badges.Flash(chat[1].Wins[0].H);Model.Merge(chat);d.UpdateDock();Wait(()=>!d.Animating);
  Func<Bitmap,string,int> red=(b,k)=>{int n=0,cy=d.IconCenter(k)-d.Top;for(int y=cy-22;y<cy;y++)for(int x=20;x<46;x++){var c=b.GetPixel(x,y);if(c.A>200&&c.R>170&&c.G<70&&c.B<90)n++;}return n;};
  using(var b=d.Draw())Ok("V3","number badge, attention dot, and none",red(b,"exe:c:\\x\\discord.exe")>60&&red(b,"b")>30&&red(b,"b")<red(b,"exe:c:\\x\\discord.exe")&&red(b,"c")==0,red(b,"exe:c:\\x\\discord.exe")+"/"+red(b,"b")+"/"+red(b,"c")+" px");
  IsleDock.OnFrame=null;
  // Themes and scales: side by side in one image
  var shots=new List<Bitmap>();foreach(var th in new[]{"dark","light"})foreach(var gl in new[]{"solid","clear"}){Mode("off",gl,th);bool tr=Look.SysTransparency;Look.SysTransparency=true;Look.Apply(Model.Set,false,false);using(var b=d.Draw())shots.Add(b.Clone(new Rectangle(0,d.Middle.Top-6,b.Width,d.Middle.Height+12),b.PixelFormat));Look.SysTransparency=tr;}
  Ok("V1","four looks differ",shots.Select(Pixels).Distinct().Count()==4);Mode("off","solid","dark");
  foreach(int dpi in new[]{96,120,144,192}){
   App.SyncMonitors(new List<Mon>{new Mon{H=A.H,Bounds=new Rectangle(-3840,-500,3840,2160),Work=new Rectangle(-3840,-500,3840,2160),Dpi=dpi,Device=A.Device}});d=App.Docks[0];d.UpdateDock();int w=48*dpi/96,y2=d.IconCenter(Model.Items[0].Key);
   Ok("V4",(dpi*100/96)+"% scale, negative coordinates: size and targets",d.Width==w&&d.Right==-56&&d.ItemAt(new Point(d.Left+5,y2))==Model.Items[0].Key&&d.ItemAt(new Point(d.Left+5,y2+w*44/48))==Model.Items[1].Key,d.Bounds+" middle="+d.Middle);
   using(var b=d.Draw())shots.Add(b.Clone(new Rectangle(0,d.Middle.Top-6,b.Width,d.Middle.Height+12),b.PixelFormat));}
  int W=shots.Sum(x=>x.Width+24)+24,H=shots.Max(x=>x.Height)+40;using(var sheet=new Bitmap(W,H)){using(var g=Graphics.FromImage(sheet)){g.Clear(Color.FromArgb(110,150,170));using(var br=new SolidBrush(Color.FromArgb(225,200,150)))for(int y=0;y<H;y+=40)g.FillRectangle(br,0,y,W,20);int x=24;foreach(var b in shots){g.DrawImage(b,x,20,b.Width,b.Height);x+=b.Width+24;}}sheet.Save(Path.Combine(Path.GetDirectoryName(Self),"looks.png"));}
  foreach(var b in shots)b.Dispose();
  // Blurred glass layer: as if transparency were on in the system; only placement, motion and cleanup are tested, not the blur itself.
  App.SyncMonitors(new List<Mon>{real[0]});d=App.Docks[0];d.UpdateDock();Model.Set.Glass="medium";Model.Set.Motion="on";Look.SysTransparency=true;Look.SysAnimations=true;Look.Apply(Model.Set,false,false);
  if(Look.Blur){d.LookChanged();Wait(()=>!d.Animating);Pump(100);Func<bool> under=()=>{var z=d.PaneBounds;var mid2=d.Middle;mid2.Offset(d.Location);return z.Count==3&&mid2.Contains(z[1])&&mid2.Height-z[1].Height<=6&&z.All(q=>d.Bounds.Contains(q));};bool b1=under();
   Model.Merge(new[]{"a","b","c","x","y"}.Select(k=>Fake(k,1,A.H)));d.UpdateDock();Wait(()=>!d.Animating);bool b2=under();d.Vanish();bool off=d.PaneBounds.Count==0;d.Appear();Wait(()=>!d.Animating);bool b3=under();
   Model.Set.Glass="solid";Look.Apply(Model.Set,false,false);d.LookChanged();Ok("V1","blur layer follows the islands, hides and is removed",b1&&b2&&off&&b3&&d.PaneBounds.Count==0,b1+" "+b2+" "+off+" "+b3);}
  else Console.WriteLine("SKIP V1 blur layer: this Windows version has no system blur");
  // The real "needs attention" flag comes from Windows
  ClearModel();App.SyncMonitors(new List<Mon>{real[0]});d=App.Docks[0];using(var c=new Control_()){
   var p=Run(Self,"windows 2 flash "+(A.Bounds.Left+100)+" "+(A.Bounds.Top+100)+" 300 200");Func<AppItem> mine=()=>{Model.Scan();return Model.Items.Find(x=>x.Wins.Any(q=>Native.Pid(q.H)==p.Id));};Func<int> badge=()=>{var i=mine();return i==null?0:Badges.For(i,i.Wins);};
   bool got=Wait(()=>badge()==Badges.Dot,5000);var it=mine();if(it!=null)foreach(var q in it.Wins)Badges.Seen(q.H);
   Ok("V3","real window asks for attention: dot appears, clears when seen",got&&badge()==0);Kill(p);}
  Mode("on","medium","dark");var self=Process.GetCurrentProcess();for(int i=0;i<5;i++)Cycle(real[0]);GC.Collect();GC.WaitForPendingFinalizers();Pump(300);self.Refresh();int g0=GetGuiResources(self.Handle,0),u0=GetGuiResources(self.Handle,1),th0=self.Threads.Count;
  for(int i=0;i<60;i++)Cycle(real[0]);GC.Collect();GC.WaitForPendingFinalizers();Pump(400);self.Refresh();int g1=GetGuiResources(self.Handle,0),u1=GetGuiResources(self.Handle,1),th1=self.Threads.Count;GC.KeepAlive(self);
  Ok("V2","60 dock rebuilds with animation leave nothing behind",g0>0&&g1-g0<=6&&u1-u0<=6&&th1-th0<=3,"gdi "+g0+">"+g1+" user "+u0+">"+u1+" threads "+th0+">"+th1);
  Mode("auto","auto","dark");
 }
 static int cyc;static void Cycle(Mon m){cyc++;App.SyncMonitors(new List<Mon>{new Mon{H=m.H,Bounds=m.Bounds,Work=m.Work,Dpi=96+cyc%2,Device=m.Device}});App.Docks[0].SetHover("");Pump(15);}
}
