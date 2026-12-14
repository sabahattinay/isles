using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// 0.7.0: three themes, shared screens. All data is fake; the real mouse, keyboard, clipboard and settings are not used.
static partial class Tests {
 static void Design(string id){App.SetLook(s=>Look.Choose(s,id));Wait(()=>Sheet.Current==null||Sheet.Current.BackColor==Look.Back,3000);Pump(30);}
 static readonly string[] kinds7={"pomodoro","clips","notes","shelf","spaces","settings","system","calendar"};
 static void Clean7(){Sheet.CloseAll();Notes.Forget();string n=Path.Combine(Env.Data,"notes");if(Directory.Exists(n))Directory.Delete(n,true);}
 static void DesignTests(){
  ClearModel();ClearOpt();Clean7();App.Live=false;Sys.Stop();var au=new FakeAudio();Sys.Audio=au;Sys.ReadAudio();Sys.Wifi=Link.Connected;Sys.Bluetooth=Link.Off;Sys.Power=Sys.FromRaw(0,0,82,15120);var A=Native.Monitors()[0];
  // ---- Transition rule ----
  Func<string,string,bool,string> rule=(theme,design,win)=>{var s=new Settings{Theme=theme};if(design!="")s.Opt["design"]=design;return Look.DesignOf(s,win);};
  Ok("D1","old choices map to a theme: dark, light, Windows",rule("dark","",true)=="midnight"&&rule("light","",false)=="paper"&&rule("auto","",true)=="paper"&&rule("auto","",false)=="midnight"&&rule("light","orbit",true)=="orbit"&&rule("dark","bad",true)=="midnight"&&Look.DesignOf(new Settings(),true)=="midnight");
  var o=new Settings{Theme="light"};o.Opt["color.back"]="#203040";o.Opt["color.accent"]="#FFAA00";Look.Apply(o,false,false);bool kept=Look.Back==Color.FromArgb(255,0x20,0x30,0x40);Look.Choose(o,"orbit");Look.Apply(o,false,false);bool plain=Look.Back==Pal.Of("orbit").Back&&o.Opt["color.back"]=="#203040"&&o.Opt["color.accent"]=="#FFAA00"&&o.Theme=="light";o.Opt["color.use"]="1";Look.Apply(o,false,false);
  Ok("D1","own colors stay after the update, a theme card pauses but never deletes them",kept&&plain&&Look.Back==Color.FromArgb(255,0x20,0x30,0x40));Look.Refresh(Model.Set);
  // ---- Readability ----
  double worst=99;string where="";foreach(var p in Pal.All)foreach(var gl in new[]{"solid","subtle","medium","clear"})foreach(bool tr in new[]{false,true}){
   var s=new Settings{Glass=gl,Blur=false};Look.Choose(s,p.Id);if(tr)s.Opt["glass.force"]="1";Look.Apply(s,false,false);Action<string,Color,Color> c=(n,x,y)=>{double k=Contrast(x,y);if(k<worst){worst=k;where=p.Id+" "+gl+" "+n;}};
   foreach(var bg in new[]{Look.Back,Look.Card,Look.Hover,Look.Active}){c("text",Look.Text,bg);}foreach(var bg in new[]{Look.Back,Look.Card,Look.Hover,Look.Active})c("helper on "+bg.Name,Look.Sub,bg);c("accent",Look.Accent,Look.Back);c("button",Look.OnFill,Look.Fill);
   foreach(var bg in new[]{Color.Black,Color.White}){c("text over glass",Look.Text,Over(Look.Back,Look.Alpha,bg));c("helper over glass",Look.Sub,Over(Look.Back,Look.Alpha,bg));}}
  Ok("D2","three themes, every glass level: text at least 4.5:1",worst>=4.5,"worst "+worst.ToString("0.00")+" "+where);
  Look.Apply(new Settings(),false,true);bool hc=Look.Alpha==255&&Look.Back.ToArgb()==SystemColors.Window.ToArgb()&&Contrast(Look.Text,Look.Back)>=4.5;Look.Refresh(Model.Set);Ok("D2","high contrast uses the Windows colors",hc);
  // ---- Note preservation ----
  var d=OneDock();Model.Merge(new[]{Fake("a",1,A.H),Fake("b",2,A.H)});Model.Set.Pins.Add(new Pin{Key="a",Name="a",Path="C:\\none\\a.exe"});Prefs.Put("key.notes","Ctrl+Alt+Shift+F20");
  double clock=5000;var rn=Pomodoro.Now;Pomodoro.Now=()=>clock;Pomodoro.Reset();Pomodoro.Toggle();for(int i=0;i<10;i++){clock+=10000;Pomodoro.Tick();}string left=Pomodoro.Remaining;
  string body=String.Join("\r\n",Enumerable.Range(1,60).Select(i=>(i%3==0?"☑ ":"☐ ")+"line "+i));Design("midnight");Modules.Open(d,"notes");var ns=(NotesSheet)Sheet.Current;ns.New();ns.Text_="İstanbul gezisi\r\n"+body;ns.Save();string file=ns.Open;ns.Box.Select(400,7);ns.Box.First=25;Application.DoEvents();
  bool hold=true;string why="";int top=ns.Box.First;foreach(var id in new[]{"paper","orbit","midnight","orbit","paper","midnight"}){
   ns=(NotesSheet)Sheet.Current;ns.Box.SelectedText="unsav"+id[0]+"!";ns.Box.Select(400,7);ns.Box.First=top;string want=ns.Text_;Design(id);ns=Sheet.Current as NotesSheet;if(ns==null){hold=false;why=id+" closed";break;}
   int w=ns.Box.SelectionStart;bool ok=ns.Open==file&&ns.Text_==want&&Notes.Read(file)==want&&w==400&&ns.Box.SelectionLength==7&&Math.Abs(ns.Box.First-top)<=2&&Look.Design==id;if(!ok){hold=false;why=id+" caret="+w+"+"+ns.Box.SelectionLength+" first="+ns.Box.First+"/"+top+" text="+(ns.Text_==want)+" file="+(ns.Open==file);break;}}
  Ok("D3","six theme changes: same note, text, caret and scroll; unsaved words kept",hold,why);
  Ok("D3","timer, pins and shortcuts untouched by theme changes",Pomodoro.Running&&Pomodoro.Remaining==left&&Model.Set.Pins.Count==1&&Keys_.Of("notes")=="Ctrl+Alt+Shift+F20",left+" "+Pomodoro.Remaining);Pomodoro.Reset();Pomodoro.Now=rn;
  // ---- Notes, three layouts ----
  foreach(var id in new[]{"midnight","paper","orbit"}){
   Clean7();Design(id);Modules.Open(d,"notes");ns=(NotesSheet)Sheet.Current;ns.New();ns.Text_="First\r\n• one\r\n☐ two";ns.Save();string f1=ns.Open;ns.New();ns.Text_="Second";ns.Save();
   bool made=Notes.List().Count==2&&File.ReadAllText(Path.Combine(Notes.Dir,f1))=="First\r\n• one\r\n☐ two";ns.Go(1);bool opened=ns.Open==f1;int at=ns.Text_.IndexOf("☐")-"First\r\n".Length;ns.Box.Tick_(at);ns.Save();bool tick=Notes.Read(f1)=="First\r\n• one\r\n☑ two"&&ns.SaveState=="Saved";
   for(int i=0;i<40;i++){File.WriteAllText(Path.Combine(Notes.Dir,"20200101-0000"+i.ToString("00")+".txt"),"Old note "+i+(i==7?" "+new string('W',90):""));}Sheet.CloseAll();Modules.Open(d,"notes");ns=(NotesSheet)Sheet.Current;bool all=ns.Count==42;var tabs=AllOf(ns).OfType<Tabs>().FirstOrDefault();ns.Go(41);Application.DoEvents();
   bool over=id=="midnight"?AllOf(ns).OfType<Rows>().First().Scroll.Needed&&AllOf(ns).OfType<Rows>().First().SelectedIndex==41:id=="paper"?tabs.Overflow&&tabs.ClientRectangle.Contains(tabs.Box(41)):ns.HasCard&&ns.Listed==42;string cut=Cut(ns);
   Ok("D4",id+": create, edit, tick, 42 notes all reachable",made&&opened&&tick&&all&&over&&cut=="","made="+made+" open="+opened+" tick="+tick+" over="+over+" "+cut);}
  string longOne=new string('x',4000)+"\r\nrest";Ok("D4","very long first line and odd line ends are not changed",NotesSheet.Round(longOne)==longOne&&NotesSheet.Round("a\r\nb")=="a\r\nb"&&NotesSheet.Round("a")=="a"&&NotesSheet.Round("\r\nb")=="\r\nb"&&NotesSheet.Round("a\r\n")=="a\r\n");
  // ---- Chart ----
  var day=new DateTime(2026,3,10);var rt=Stats.Today;Stats.Today=()=>day;Stats.Forget();string sf=Env.FileIn("stats.txt");if(File.Exists(sf))File.Delete(sf);Modules.Open(d,"pomodoro");var ps=(PomodoroSheet)Sheet.Current;bool empty=ps.Chart.Empty;Sheet.CloseAll();
  File.WriteAllText(sf,"2026-03-03\t9999\t9\n2026-03-04\t3600\t2\n2026-03-08\t1500\t1\n2026-03-10\t5400\t3\n");Stats.Forget();bool chart=true;foreach(var id in new[]{"midnight","paper","orbit"}){Design(id);Modules.Open(d,"pomodoro");ps=(PomodoroSheet)Sheet.Current;chart&=!ps.Chart.Empty&&Week.Minutes_(day).SequenceEqual(new[]{60,0,0,0,25,0,90})&&ps.Chart.Values[6].Contains("1 h 30 min · 3 sessions")&&AllOf(ps).Any(c=>c.Text=="Last 7 days: 2 h 55 min in total");Sheet.CloseAll();}
  Ok("D5","seven-day chart: real local minutes, eighth day left out, text values, empty state",empty&&chart);Stats.Today=rt;File.Delete(sf);Stats.Forget();
  Pomodoro.Now=()=>clock;Pomodoro.Reset();Modules.Open(d,"pomodoro");ps=(PomodoroSheet)Sheet.Current;Find<Button>("Start").PerformClick();bool st=Pomodoro.Running;for(int i=0;i<33;i++){clock+=12000;Pomodoro.Tick();}ps.Tick();bool sync=ps.Time=="18:24"&&Pomodoro.Remaining=="18:24"&&ps.Round_=="Session 1 of 4";Find<Button>("Pause").PerformClick();bool pa=!Pomodoro.Running;Find<Button>("Skip").PerformClick();bool sk=Pomodoro.OnBreak;Find<Button>("Reset").PerformClick();Ok("D5","timer buttons: start, pause, skip, reset; panel and island agree",st&&sync&&pa&&sk&&ps.Time=="25:00",ps.Time);Sheet.CloseAll();Pomodoro.Reset();Pomodoro.Now=rn;
  // ---- Keyboard and accessible name ----
  string bad="";foreach(var id in new[]{"midnight","paper","orbit"}){Design(id);foreach(var k in kinds7)for(int pg=0;pg<(k=="settings"?6:1);pg++){SettingsSheet.Page_(pg);Sheet.CloseAll();Sheet.Toggle(d,k,()=>Modules.Create(d,k));
   foreach(var c in AllOf(Sheet.Current).Where(c=>c.TabStop&&c.Visible&&!(c is Panel)))if(String.IsNullOrEmpty(c.AccessibleName)&&String.IsNullOrEmpty(c.Text))bad+=id+"/"+k+pg+" "+c.GetType().Name+"; ";
   var seen=new HashSet<Control>();Control q=Sheet.Current;for(int i=0;i<200;i++){q=Sheet.Current.GetNextControl(q,true);if(q==null)break;seen.Add(q);}if(AllOf(Sheet.Current).OfType<Button>().Any(b=>!seen.Contains(b)||!b.TabStop))bad+=id+"/"+k+pg+" not in tab order; ";}}
  Ok("D6","every control has a spoken name and is in the keyboard order",bad=="",bad);
  Sheet.CloseAll();Design("paper");SettingsSheet.Page_(SettingsSheet.Appearance);Modules.Open(d,"settings");var tb=AllOf(Sheet.Current).OfType<Tabs>().First();tb.Press(Keys.Right);bool t1=SettingsSheet.Tab==1;tb.Press(Keys.End);tb.Press(Keys.Left);bool t2=SettingsSheet.Tab==4;SettingsSheet.Page_(SettingsSheet.Timer_);Sheet.CloseAll();Modules.Open(d,"settings");
  var num=AllOf(Sheet.Current).OfType<Num>().First(c=>c.AccessibleName=="Focus");num.Bar.Press(Keys.Right);bool n1=num.Value==26;num.Bar.Press(Keys.End);bool n2=num.Value==180;num.Typed="45";bool n3=Pomodoro.Minutes(Pomodoro.Phase.Focus)==45;num.Typed="abc";bool n4=num.Typed=="45";num.Typed="9999";Ok("D6","tabs, sliders and exact values by keyboard, wrong text goes back",t1&&t2&&n1&&n2&&n3&&n4&&num.Value==180);Sheet.CloseAll();
  foreach(var k in Model.Set.Opt.Keys.Where(k=>k.StartsWith("pomo")).ToList())Prefs.Put(k,null);
  // ---- Layout: themes, edges, scales, small screens, negative coordinates ----
  Clean7();Directory.CreateDirectory(Notes.Dir);for(int i=0;i<9;i++)File.WriteAllText(Path.Combine(Notes.Dir,"n"+i+".txt"),"Çok uzun bir not başlığı, satıra sığmayacak kadar uzun "+i+"\r\n"+body);Clips.Source=new FakeClips();Clips.Items.Add(new Clip{Text=new string('w',3000),Id="t1"});
  string fail7="";int n7=0;var mons7=new[]{new Rectangle(-4480,991,1920,1080),new Rectangle(-1366,-768,1366,768),new Rectangle(0,0,1440,2560),new Rectangle(3000,-1500,1280,720)};
  foreach(var id in new[]{"midnight","paper","orbit"}){Design(id);foreach(var b in mons7)foreach(int dpi in new[]{96,120,144,192})foreach(var edge in new[]{"right","left","top","bottom"}){
   if(b.Width==1440&&dpi!=96&&dpi!=192)continue;Model.Set.Opt["edge"]=edge;App.shift=0;App.SyncMonitors(new List<Mon>{new Mon{H=new IntPtr(900),Bounds=b,Work=b,Dpi=dpi,Id="L",Device="none"}});var q=App.Docks[0];
   foreach(var k in kinds7){int pages=k=="settings"&&edge=="right"?6:1;for(int pg=0;pg<pages;pg++){SettingsSheet.Page_(pg);Sheet.CloseAll();Sheet.Toggle(q,k,()=>Modules.Create(q,k));var s=Sheet.Current;n7++;string cut=Cut(s);bool fitsW=s.Width<b.Width-q.Width||!(edge=="right"||edge=="left");
     if(!b.Contains(s.Bounds)||fitsW&&s.Bounds.IntersectsWith(q.Bounds)&&s.Height<b.Height-q.Height-12||cut!="")fail7+=id+" "+k+pg+" "+b.Size+" "+dpi+" "+edge+" "+s.Bounds+" "+cut+"; ";}}}}
  Ok("D7",n7+" panel layouts (3 themes, 4 edges, 100-200%, negative and small displays): inside, nothing cut",fail7=="",fail7.Length>900?fail7.Substring(0,900):fail7);Sheet.CloseAll();Clips.Items.Clear();Model.Set.Opt.Remove("edge");d=OneDock();
  // ---- Menu ----
  foreach(var id in new[]{"orbit"}){Design(id);using(var m=App.BuildMenu(d,null)){var th=m.Items.Cast<ToolStripItem>().OfType<ToolStripMenuItem>().First(i=>i.Text=="Theme");var names=th.DropDownItems.OfType<ToolStripMenuItem>().ToList();bool mark=names.Single(i=>i.Checked).Text=="Orbit";names.First(i=>i.Text=="Paper").PerformClick();bool sw=Look.Design=="paper"&&Settings.Load(Env.FileIn("settings.txt")).Opt["design"]=="paper";names.Last().PerformClick();Ok("D8","menu switches the theme, marks the current one, can follow Windows",mark&&sw&&Look.Follows(Model.Set)&&names.Count==4);}}
  // ---- Settings: cards, custom colour, reset ----
  Model.Set.Theme="dark";Design("midnight");SettingsSheet.Page_(SettingsSheet.Appearance);Modules.Open(d,"settings");AllOf(Sheet.Current).OfType<ThemeCard>().First(c=>c.Text=="Orbit").PerformClick();Wait(()=>Look.Design=="orbit"&&AllOf(Sheet.Current).OfType<ThemeCard>().Any(c=>c.Text=="Orbit"&&c.On));var cards=AllOf(Sheet.Current).OfType<ThemeCard>().ToList();bool one=cards.Count==3&&cards.Count(c=>c.On)==1&&(cards.First(c=>c.On).AccessibilityObject.State&AccessibleStates.Checked)!=0;
  Ok("D8","theme cards: one click, panel stays open, choice is remembered",one&&Settings.Load(Env.FileIn("settings.txt")).Opt["design"]=="orbit");Sheet.CloseAll();
  SettingsSheet.Page_(SettingsSheet.General);Prefs.Put("icon","33");Modules.Open(d,"settings");var rs=Find<Button>("Reset to defaults");rs.PerformClick();bool ask=Prefs.IconSize==33;rs.PerformClick();Application.DoEvents();bool def=Prefs.IconSize==28&&Look.Design=="midnight"&&Model.Set.Pins.Count==1;Find<Button>("Undo import").PerformClick();Ok("D8","reset asks first, keeps pins, can be undone",ask&&def&&Prefs.IconSize==33&&Look.Design=="orbit");Sheet.CloseAll();ClearOpt();
  // ---- Motion ----
  Prefs.Put("speed",null);Model.Set.Motion="off";Look.Refresh(Model.Set);d=OneDock();int s0=Fade.Steps;var w0=Stopwatch.StartNew();Modules.Open(d,"system");bool still=Fade.Live==0&&Fade.Steps==s0&&Sheet.Current.Opacity==1&&!Sheet.Current.Moving;Sheet.CloseAll();Model.Set.Motion="on";Look.Refresh(Model.Set);d=OneDock();Modules.Open(d,"system");bool mv=Sheet.Current.Moving;var place=Rectangle.Empty;var w1=Stopwatch.StartNew();bool end=Wait(()=>!Sheet.Current.Moving,2000);long took=w1.ElapsedMilliseconds;place=Sheet.Current.Bounds;int idle=Fade.Steps;Pump(300);bool quiet=Fade.Steps==idle&&Fade.Live==0;
  Sheet.CloseAll();Modules.Open(d,"clips");Sheet.CloseAll();bool cancel=Fade.Live==0;Ok("D9","panel opening: none when animations are off; short, ends by itself, can be interrupted",still&&mv&&end&&quiet&&cancel&&took<700&&place.Right<=d.Left,"still="+still+" moving="+mv+" end="+end+" "+took+" ms quiet="+quiet+" cancel="+cancel);
  // ---- Leaks ----
  Model.Set.Motion="off";Look.Refresh(Model.Set);var self=Process.GetCurrentProcess();Action gc=()=>{for(int i=0;i<2;i++){GC.Collect();GC.WaitForPendingFinalizers();Application.DoEvents();}self.Refresh();};Action<int> cycle=i=>{Design(Pal.All[i%3].Id);Sheet.CloseAll();SettingsSheet.Page_(i%6);string k=kinds7[i%8];Sheet.Toggle(d,k,()=>Modules.Create(d,k));Application.DoEvents();Design(Pal.All[(i+1)%3].Id);Sheet.CloseAll();using(var m=App.BuildMenu(d,Model.Items[0])){}Application.DoEvents();};
  for(int i=0;i<24;i++)cycle(i);gc();int g0=GetGuiResources(self.Handle,0),u0=GetGuiResources(self.Handle,1),h0=self.HandleCount;long m0=self.PrivateMemorySize64;for(int i=0;i<120;i++)cycle(i);gc();int g1=GetGuiResources(self.Handle,0),u1=GetGuiResources(self.Handle,1),h1=self.HandleCount;long m1=self.PrivateMemorySize64;
  Ok("D9","240 theme changes with 120 panels: nothing left behind",g1-g0<=10&&u1-u0<=10&&h1-h0<=25&&(m1-m0)/1048576<=12,"gdi "+g0+">"+g1+" user "+u0+">"+u1+" handles "+h0+">"+h1+" private "+m0/1048576+">"+m1/1048576+" MB");
  // ---- Theme previews write nothing: real program ----
  Clean7();ClearModel();ClearOpt();Model.Set.Opt["design"]="paper";Model.Save();Notice.Hide_();var snap=Snapshot();bool ran=true;foreach(var id in new[]{"midnight","paper","orbit"}){var p=Run(isles,"preview 3 "+id+" effects");Pump(1500);Hook(p,2);Pump(400);Hook(p,29);ran&=p.WaitForExit(9000)&&p.ExitCode==0;}Ok("D10","theme previews in the real program write no setting",ran&&Same(snap,Snapshot()));
  ClearOpt();Sys.Stop();Clips.Stop();Clips.Source=new RealClipboard();Model.Save();App.shift=56;
 }
}
