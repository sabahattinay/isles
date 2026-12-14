using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// 0.4.0: verimlilik araçları. Gerçek pano, dosya, not ve pencere düzeni kullanılmaz.
static partial class Tests {
 class FakeClips:IClipSource{
  public bool Listening,Busy,Allowed=true;public string Text;public Func<Image> Img;public Clip Last;public int Reads;
  public void Listen(bool on){Listening=on;}public bool Read(out bool ok,out string t,out Image i){Reads++;ok=Allowed;t=Text;i=Img==null?null:Img();return !Busy;}public bool Put(Clip c){Last=c;return !Busy;}
 }
 static void Drop(Control c,string method,DragEventArgs e){for(var t=c.GetType();t!=null;t=t.BaseType){var m=t.GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);if(m!=null){m.Invoke(c,new object[]{e});return;}}}
 static void ToolTests(){
  ClearModel();App.Live=false;var d=OneDock();d.UpdateDock();
  // ---- Pomodoro ----
  double clock=1000;var rn=Pomodoro.Now;Pomodoro.Now=()=>clock;var day=new DateTime(2026,3,10);var rt=Stats.Today;Stats.Today=()=>day;Stats.Forget();
  Action<double> go=s=>{for(;s>0;s-=10){clock+=Math.Min(10,s)*1000;Pomodoro.Tick();}};
  Prefs.Put("pomo.focus","2");Prefs.Put("pomo.short","1");Prefs.Put("pomo.long","3");Prefs.Put("pomo.rounds","2");Pomodoro.Reset();
  bool len=Pomodoro.Remaining=="02:00";Pomodoro.Toggle();go(60);string mid=Pomodoro.Remaining;Pomodoro.Toggle();go(60);bool paused=Pomodoro.Remaining==mid;Pomodoro.Toggle();Notice.LastTitle="";go(60);
  Ok("P1","custom length, pause, finish, short break next",len&&mid=="01:00"&&paused&&Pomodoro.Current==Pomodoro.Phase.Short&&!Pomodoro.Running&&Pomodoro.Remaining=="01:00"&&Notice.LastTitle=="Focus finished",mid+" "+Pomodoro.Current);
  Prefs.Put("pomo.auto","1");Pomodoro.Toggle();go(60);bool f2=Pomodoro.Current==Pomodoro.Phase.Focus&&Pomodoro.Running;go(120);bool lg=Pomodoro.Current==Pomodoro.Phase.Long;go(180);Ok("P1","automatic flow, long break after the set rounds",f2&&lg&&Pomodoro.Current==Pomodoro.Phase.Focus&&Pomodoro.Round==0);
  var st=Stats.Get(day);Ok("P2","daily statistics count focus only",Math.Round(st[0])==240&&st[1]==2,Stats.Text(st));
  clock+=3600000;Pomodoro.Tick();Ok("P1","sleep is not counted as focus",Pomodoro.Remaining=="02:00"&&Math.Round(Stats.Get(day)[0])==240);
  day=day.AddDays(1);go(30);Pomodoro.Skip();Ok("P2","next day separate; skipped focus is not a session",Math.Round(Stats.Get(day)[0])==30&&Stats.Get(day)[1]==0&&Stats.Get(day.AddDays(-1))[1]==2);
  Stats.Save();Stats.Forget();Ok("P2","statistics survive restart",Math.Round(Stats.Get(day.AddDays(-1))[0])==240&&Stats.Get(day.AddDays(-1))[1]==2);
  Prefs.Put("pomo.focus","999");bool hi=Pomodoro.Minutes(Pomodoro.Phase.Focus)==180;Prefs.Put("pomo.focus","x");Ok("P1","wrong values fall back to limits or default",hi&&Pomodoro.Minutes(Pomodoro.Phase.Focus)==25);
  Modules.Open(d,"pomodoro");Shot(Sheet.Current,"pomodoro.png");Sheet.CloseAll();SettingsSheet.Page_(SettingsSheet.Timer_);Modules.Open(d,"settings");AllOf(Sheet.Current).OfType<Num>().First(c=>c.AccessibleName=="Focus").Value=50;Ok("P1","settings change the length",Pomodoro.Minutes(Pomodoro.Phase.Focus)==50&&Settings.Load(Env.FileIn("settings.txt")).Opt["pomo.focus"]=="50");Sheet.CloseAll();
  Pomodoro.Reset();Pomodoro.Now=rn;Stats.Today=rt;foreach(var k in Model.Set.Opt.Keys.Where(k=>k.StartsWith("pomo")).ToList())Prefs.Put(k,null);Pomodoro.Reset();

  // ---- Pano ----
  var src=new FakeClips();var rs=Clips.Source;var rw=Clips.Work;Clips.Stop();Clips.Source=src;Clips.Work=a=>a();
  src.Text="secret";Clips.Apply();Clips.Changed();Pump(250);Ok("P3","clipboard is off by default: not listened, not read",!src.Listening&&src.Reads==0&&Clips.Items.Count==0);
  Clips.Enable(true);src.Text="first";Clips.Changed();Clips.Changed();Wait(()=>Clips.Items.Count==1,2000);Pump(200);Ok("P3","turned on: copied text is kept once",src.Listening&&Clips.Items.Count==1&&src.Reads==1&&Clips.Items[0].Text=="first");
  var fl=new HashSet<string>{"ExcludeClipboardContentFromMonitorProcessing"};Func<string,bool> has=f=>fl.Contains(f);bool x1=!Clips.Allowed(has,f=>1);fl=new HashSet<string>{"Clipboard Viewer Ignore"};bool x2=!Clips.Allowed(has,f=>1);fl=new HashSet<string>{"CanIncludeInClipboardHistory"};bool x3=!Clips.Allowed(has,f=>0)&&Clips.Allowed(has,f=>1);fl.Clear();
  src.Allowed=false;src.Text="password";Clips.Take();Ok("P3","sensitive markers are respected",x1&&x2&&x3&&Clips.Allowed(has,f=>0)&&Clips.Items.Count==1);src.Allowed=true;
  src.Text="Çalışma ISPARTA notu";Clips.Take();src.Text="first";Clips.Take();Ok("P3","repeated copy moves up, no duplicate",Clips.Items.Count==2&&Clips.Items[0].Text=="first");
  Ok("P3","search ignores letter case",Clips.Search("çalışma").Count==1&&Clips.Search("isparta").Count==1&&Clips.Search("zzz").Count==0);
  src.Text=null;src.Img=()=>{var b=new Bitmap(300,200);using(var g=Graphics.FromImage(b))g.Clear(Color.Teal);return b;};Clips.Take();Clips.Take();Ok("P3","image kept once with thumbnail",Clips.Items.Count==3&&Clips.Items[0].Title=="Image 300 × 200"&&Clips.Items[0].Thumb.Width<=64&&Clips.Search("image").Count==1);src.Img=null;
  src.Text=new string('x',Clips.MaxText+1);Clips.Take();Ok("P3","oversized text refused and told",Clips.Items.Count==3&&Clips.Skipped!="");
  src.Busy=true;src.Text="later";Clips.Changed();Pump(300);src.Busy=false;Ok("P3","busy clipboard is retried",Wait(()=>Clips.Items[0].Text=="later",2000));
  Clips.Pin(Clips.Items.Find(c=>c.Text=="first"));Clips.Pin(Clips.Items.Find(c=>c.Png!=null));Prefs.Put("clip.max","10");for(int i=0;i<40;i++){src.Text="n"+i;Clips.Take();}
  Ok("P3","limit drops the oldest, pinned ones stay",Clips.Items.Count==10&&Clips.Items.Any(c=>c.Text=="first")&&Clips.Items[0].Text=="n39"&&Clips.Search("")[0].Pinned);
  var raw=File.ReadAllBytes(Env.FileIn("clips.bin"));Ok("P3","pinned file is encrypted, unpinned never reach the disk",System.Text.Encoding.UTF8.GetString(raw).IndexOf("first")<0&&!Directory.GetFiles(Env.Data,"*",SearchOption.AllDirectories).Where(f=>!f.EndsWith(".log")).Any(f=>File.ReadAllText(f).Contains("n39")));
  Modules.Open(d,"clips");Shot(Sheet.Current,"clips.png");var cs=Sheet.Current;AllOf(cs).OfType<TextBox>().First().Text="n38";Find<Button>("Copy").PerformClick();Ok("P3","panel: search and copy back",src.Last.Text=="n38"&&Sheet.Current==null&&Clips.Items[0].Text=="n38");
  Modules.Open(d,"clips");Find<Button>("Pause").PerformClick();int reads=src.Reads;src.Text="hidden";Clips.Changed();Pump(250);Ok("P3","pause: nothing recorded, history kept",!src.Listening&&src.Reads==reads&&Clips.Items.Count==10);
  Find<Button>("Clear unpinned").PerformClick();bool two=Clips.Items.Count==2;var all=Find<Button>("Clear all");all.PerformClick();bool asked=Clips.Items.Count==2;Clips.Stop();Clips.Load();bool back=Clips.Items.Count==2&&Clips.Items.All(c=>c.Pinned);all.PerformClick();Ok("P3","clear asks before pinned; pinned survive restart",two&&asked&&back&&Clips.Items.Count==0&&!File.Exists(Env.FileIn("clips.bin")));Sheet.CloseAll();
  Clips.Enable(true);for(int i=0;i<12;i++){int c=i;src.Text=null;src.Img=()=>{var b=new Bitmap(1000,900);var r=new Random(c);var bits=b.LockBits(new Rectangle(0,0,1000,900),System.Drawing.Imaging.ImageLockMode.WriteOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);var n=new byte[3600000];r.NextBytes(n);System.Runtime.InteropServices.Marshal.Copy(n,0,bits.Scan0,n.Length);b.UnlockBits(bits);return b;};Clips.Take();}
  Ok("P3","total image size stays under the limit",Clips.Items.Sum(c=>c.Bytes)<=Clips.MaxBytes&&Clips.Items.Count>2,Clips.Items.Sum(c=>c.Bytes)/1048576+" MB, "+Clips.Items.Count);
  Clips.Enable(false);Clips.Clear(true);Clips.Stop();Clips.Source=rs;Clips.Work=rw;src.Img=null;Prefs.Put("clip.max",null);Prefs.Put("clip.on",null);

  // ---- Notlar ----
  Modules.Open(d,"notes");var ns=(NotesSheet)Sheet.Current;ns.Text_="Alışveriş\r\nikinci satır";bool sv=Wait(()=>Notes.List().Count==1&&Notes.Read(Notes.List()[0])=="Alışveriş\r\nikinci satır",3000);Ok("P4","note saves itself",sv);
  ns.New();ns.Text_="second";Sheet.CloseAll();Ok("P4","closing at once keeps the last text",Notes.List().Count==2&&Notes.List().Any(n=>Notes.Read(n)=="second"));
  Modules.Open(d,"notes");ns=(NotesSheet)Sheet.Current;Shot(ns,"notes.png");Find<Button>("Delete").PerformClick();bool del=Notes.List().Count==1;Find<Button>("Undo delete").PerformClick();Ok("P4","delete and undo",del&&Notes.List().Count==2);
  ns.New();Sheet.CloseAll();Ok("P4","empty note leaves no file",Notes.List().Count==2);
  string dd=Env.Data;Modules.Open(d,"notes");ns=(NotesSheet)Sheet.Current;ns.New();string block=Path.Combine(dd,"blocked");File.WriteAllText(block,"x");Env.Data=block;ns.Text_="must not be lost";Sheet.CloseAll();Env.Data=dd;Ok("P4","disk refuses: text is kept for the next try",Notes.List().Any(n=>Notes.Read(n)=="must not be lost"));File.Delete(block);Notes.Forget();

  // ---- Raf ----
  string a1=Env.FileIn("shelf a.txt"),a2=Env.FileIn("shelf b.txt");File.WriteAllText(a1,"1");File.WriteAllText(a2,"2");Shelf.Items=null;
  var ev=new DragEventArgs(new DataObject(DataFormats.FileDrop,new[]{a1,a2}),0,0,0,DragDropEffects.Copy|DragDropEffects.Move|DragDropEffects.Link,DragDropEffects.None);Drop(d,"OnDragOver",ev);bool link=ev.Effect==DragDropEffects.Link;Drop(d,"OnDragDrop",ev);
  Ok("P5","files dropped on the dock go to the shelf, never as a move",link&&Shelf.Items.Count==2&&Sheet.Current is ShelfSheet&&Shelf.In(DragDropEffects.Move)==DragDropEffects.None&&(Shelf.Out&DragDropEffects.Move)==0);Shot(Sheet.Current,"shelf.png");
  Shelf.Add(new[]{a1.ToUpperInvariant()});bool dup=Shelf.Items.Count==2;Shelf.Items=null;Shelf.Load();bool keep=Shelf.Items.Count==2;File.Delete(a2);bool miss=Shelf.Missing(a2)&&!Shelf.Missing(a1)&&!Shelf.Missing("\\\\no-such-server\\x");
  Shelf.Remove(a1);Ok("P5","no duplicates, kept after restart, missing marked; removing keeps the file",dup&&keep&&miss&&File.Exists(a1)&&Shelf.Items.Count==1);Shelf.Clear();Sheet.CloseAll();

  // ---- Üstte tutma ve çalışma alanları: yalnız deneme pencereleri ----
  var mons=Native.Monitors();var mon=mons.Find(m=>m.Bounds.Width==1920)??mons[0];var wa=mon.Bounds;string arg="windows 2 normal "+(wa.Left+100)+" "+(wa.Top+100)+" 420 260";
  var p=Run(Self,arg);var mineP=new HashSet<int>{p.Id};Spaces.Filter=h=>Native.Title(h).StartsWith("Isles test");
  Func<List<IntPtr>> wins=()=>{var l=new List<IntPtr>();Native.EnumWindows((h,z)=>{if(Native.IsWindowVisible(h)&&Native.Title(h).StartsWith("Isles test"))l.Add(h);return true;},IntPtr.Zero);return l.OrderBy(h=>Native.Title(h)).ToList();};
  Wait(()=>wins().Count==2);var w1=wins()[0];var w2=wins()[1];Func<IntPtr,bool> topm=h=>(Native.GetWindowLong(h,-20)&8)!=0;
  Tops.Toggle(w1);bool on=topm(w1)&&!topm(w2);Tops.Toggle(w1);bool off=!topm(w1);Tops.Toggle(w1);Tops.Toggle(w2);Tops.ReleaseAll();Ok("P6","keep on top, undo, undo all",on&&off&&!topm(w1)&&!topm(w2));
  Tops.Toggle(w1);string rec=File.ReadAllText(Env.FileIn("ontop.state"));Tops.ReleaseAll();Native.SetWindowPos(w1,new IntPtr(-1),0,0,0,0,0x13);File.WriteAllText(Env.FileIn("ontop.state"),rec);Tops.Recover();Ok("P6","after a crash the next start releases it",!topm(w1)&&!File.Exists(Env.FileIn("ontop.state")));
  Native.SetWindowPos(w1,new IntPtr(-1),0,0,0,0,0x13);Notice.LastTitle="";bool no=!Tops.Toggle(w1)&&Notice.LastTitle=="This window is already on top"&&topm(w1);Native.SetWindowPos(w1,new IntPtr(-2),0,0,0,0,0x13);Ok("P6","a window its own app keeps on top is left alone",no);

  Spaces.Forget();Func<bool> finish=()=>Wait(()=>{Model.Scan();Spaces.Tick();return !Spaces.Busy;},30000);var r1=Native.Frame(w1);var r2=Native.Frame(w2);
  Native.ShowWindowAsync(w2,3);Wait(()=>Native.IsZoomed(w2));var sp=Spaces.Capture("Work");Spaces.Add(sp);Ok("P7","only layout is saved, no titles",sp.Wins.Count==2&&!File.ReadAllText(Env.FileIn("workspaces.txt")).Contains("Isles test"));
  Native.ShowWindowAsync(w2,9);Wait(()=>!Native.IsZoomed(w2));Native.SetWindowPos(w1,IntPtr.Zero,wa.Left+600,wa.Top+500,300,300,0x14);Native.ShowWindowAsync(w1,6);Wait(()=>Native.IsIconic(w1));
  Spaces.Forget();Spaces.Load();sp=Spaces.Items[0];Spaces.Restore(sp,true);finish();var n1=Native.Frame(w1);Ok("P7","moved, minimized and maximized windows return",n1==r1&&Native.IsZoomed(w2),r1+" "+n1+" | "+Spaces.Report);
  Spaces.Restore(Spaces.Before,false);finish();Ok("P7","undo restore",Native.IsIconic(w1)&&!Native.IsZoomed(w2));
  Kill(p);Wait(()=>wins().Count==0);foreach(var q in sp.Wins)q.Args=arg;sp.Wins.Add(new SpaceWin{Key="exe:none",Name="Old app",Path="C:\\none\\old.exe",Mon=sp.Wins[0].Mon,Rect=new Rectangle(0,0,300,300)});
  Spaces.Restore(sp,true);finish();var nw=wins();Ok("P7","closed app is opened and placed, missing app is named",nw.Count==2&&nw.Count(h=>Native.Frame(h)==r1)==1&&nw.Count(h=>Native.IsZoomed(h))==1&&Spaces.Report.Contains("Not found: Old app"),Spaces.Report);
  var only=mons.Where(m=>m.H!=mon.H).ToList();if(only.Count>0){Spaces.Displays=()=>only;Spaces.Restore(sp,true);finish();var main=only.Find(m=>m.Bounds.Contains(0,0))??only[0];Ok("P7","missing display: windows go inside the main one, told",wins().All(h=>Native.MonitorFromWindow(h,2)==main.H)&&main.Bounds.Contains(Native.Frame(wins()[0]))&&Spaces.Report.Contains("display is missing"),Spaces.Report);Spaces.Displays=Native.Monitors;}
  foreach(var h in wins()){int id=Native.Pid(h);if(id!=0)try{Process.GetProcessById(id).Kill();}catch{}}Wait(()=>wins().Count==0);
  var fit=Spaces.Fit(new Rectangle(2000,1200,900,700),new Size(2560,1440),new Rectangle(-1000,-500,1280,720));Ok("P7","fit to a smaller display",new Rectangle(-1000,-500,1280,720).Contains(fit)&&fit.Width>=200);
  Modules.Open(d,"spaces");Shot(Sheet.Current,"spaces.png");var db=Find<Button>("Delete");db.PerformClick();bool ask=Spaces.Items.Count==1;db.PerformClick();Ok("P7","delete asks first",ask&&Spaces.Items.Count==0);Sheet.CloseAll();
  File.WriteAllText(Env.FileIn("workspaces.txt"),"garbage");Spaces.Forget();Spaces.Load();Ok("P7","damaged file: empty list, copy kept",Spaces.Items.Count==0&&File.Exists(Env.FileIn("workspaces.txt.bad")));Spaces.Filter=h=>true;Spaces.Forget();

  // ---- Önizleme hiçbir araç dosyası yazmaz ----
  Notice.Hide_();var snap=Directory.GetFiles(Env.Data,"*",SearchOption.AllDirectories).Where(f=>!f.EndsWith(".log")).ToDictionary(f=>f,f=>File.GetLastWriteTimeUtc(f).Ticks);Env.ReadOnly=true;
  Modules.Open(d,"notes");((NotesSheet)Sheet.Current).New();((NotesSheet)Sheet.Current).Text_="preview";Sheet.CloseAll();bool mem=Notes.List().Any(n=>Notes.Read(n)=="preview");Shelf.Add(new[]{a1});Stats.Add(100,1);Stats.Save();Spaces.Load();Spaces.Add(new Space{Name="p"});Clips.Add(new Clip{Text="p",Id="tp"});Clips.Pin(Clips.Items[0]);Prefs.Put("pomo.focus","9");
  var after=Directory.GetFiles(Env.Data,"*",SearchOption.AllDirectories).Where(f=>!f.EndsWith(".log")).ToDictionary(f=>f,f=>File.GetLastWriteTimeUtc(f).Ticks);Env.ReadOnly=false;Ok("P8","preview: tools work but write nothing",mem&&snap.Count==after.Count&&snap.All(s=>after[s.Key]==s.Value));
  Notes.Forget();Shelf.Items=null;Spaces.Forget();Clips.Stop();Stats.Forget();Prefs.Put("pomo.focus",null);
  using(var m=Modules.ToolsMenu(d)){var tx=m.Items.Cast<ToolStripItem>().Select(i=>i.Text).ToList();Ok("P8","tools menu",tx.SequenceEqual(new[]{"Search","New note","Pomodoro and statistics…","Clipboard history (off)…","Quick notes…","File shelf…","Workspaces…","","Keep a window on top"}));}
  int px=d.CellCenter("#capture");Prefs.Put("tools","0");d.UpdateDock();Ok("P8","tools can be switched off",px>0&&d.CellCenter("#capture")<0);Prefs.Put("tools",null);d.UpdateDock();
  using(var b=d.Draw())b.Save(Path.Combine(Path.GetDirectoryName(Self),"dock4.png"));
 }
}
