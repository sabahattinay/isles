using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// 0.5.0: personalization.
static partial class Tests {
 static void ClearOpt(){Model.Set.Opt.Clear();Model.Set.Theme="dark";Model.Set.Glass="auto";Model.Set.Motion="off";Model.Set.Blur=true;Look.Refresh(Model.Set);}
 // Clipped or overflowing item: does not fit its container, is cut off horizontally, or is a label whose text does not fit. Scrolled content may overflow vertically.
 static string Cut(Sheet s){
  foreach(var c in AllOf(s)){if(!c.Visible||c==s||c is Bar)continue;var p=c.Parent;if(p==null)continue;bool scroll=p.Parent!=null&&p.Parent.Parent==s;
   if(c.Left<0&&!(p.Parent==s)||c.Right>p.ClientSize.Width+(p.Parent==s?4:0)||!scroll&&p.Parent!=s&&!(p is Field)&&(c.Top<0||c.Bottom>p.ClientSize.Height))return c.GetType().Name+" \""+c.Text+"\" "+c.Bounds+" in "+p.ClientSize;
   if(c is Label&&c.Text!=""&&TextRenderer.MeasureText(c.Text,c.Font,Size.Empty,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding).Width>c.Width)return "text \""+c.Text+"\" "+c.Width;
   if(c.GetType()==typeof(Btn)){var b=(Btn)c;if(!b.IconOnly&&(b.Style_==Shape.Quiet||b.Style_==Shape.Main)&&TextRenderer.MeasureText(b.Text,b.Font,Size.Empty,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding).Width+(b.Glyph_==""?8:30)*b.K>b.Width)return "button \""+b.Text+"\" "+b.Width;}}
  return "";
 }
 static void PrefTests(){
  ClearModel();ClearOpt();App.Live=false;Sys.Stop();var real=Native.Monitors();var A=real[0];App.shift=56;
  Func<int,Mon> mk=dpi=>new Mon{H=A.H,Bounds=A.Bounds,Work=A.Bounds,Dpi=dpi,Id="M1",Device=A.Device};
  Func<string,int,IsleDock> dock=(edge,dpi)=>{Model.Set.Opt["edge"]=edge;App.SyncMonitors(new List<Mon>{mk(97)});App.SyncMonitors(new List<Mon>{mk(dpi)});App.Docks[0].UpdateDock();return App.Docks[0];};
  Model.Merge(new[]{Fake("a",1,A.H),Fake("b",2,A.H),Fake("c",1,A.H)});var shots=new List<Bitmap>();
  foreach(var edge in new[]{"right","left","top","bottom"})foreach(int dpi in new[]{96,144}){
   var d=dock(edge,dpi);bool v=edge=="right"||edge=="left";int thick=48*dpi/96;var b=A.Bounds;
   bool place=b.Contains(d.Bounds)&&(v?d.Width==thick&&d.Height==b.Height:d.Height==thick&&d.Width==b.Width)&&(edge=="right"?d.Right==b.Right-56:edge=="left"?d.Left==b.Left+56:edge=="top"?d.Top==b.Top+56:d.Bottom==b.Bottom-56);
   Func<string,Point> at=k=>v?new Point(d.Left+d.Width/2,d.IconCenter(k)):new Point(d.IconCenter(k),d.Top+d.Height/2);bool hit=new[]{"a","b","c"}.All(k=>d.ItemAt(at(k))==k);
   Pomodoro.Reset();int pc=d.CellCenter("#pomo")-(v?d.Top:d.Left);var lp=v?LP(d.Width/2,pc):LP(pc,d.Height/2);SendMessageW(d.Handle,0x201,(IntPtr)1,lp);bool ran=Pomodoro.Running;Pomodoro.Reset();
   Modules.Open(d,"pomodoro");var s=Sheet.Current.Bounds;bool sheet=b.Contains(s)&&!s.IntersectsWith(d.Bounds)&&(v||Math.Abs(s.Left+s.Width/2-d.CellCenter("#pomo"))<=1);Sheet.CloseAll();App.ShowMenu(d,Model.Items[0],d.IconCenter("a"));var m=App.Menu.Bounds;bool menu=b.Contains(m)&&!m.IntersectsWith(d.Bounds);App.Menu.Close();Application.DoEvents();
   int ya=d.IconCenter("a"),yc=d.IconCenter("c"),o=v?d.Top:d.Left;Func<int,IntPtr> pt=q=>v?LP(d.Width/2,q-o):LP(q-o,d.Height/2);SendMessageW(d.Handle,0x201,(IntPtr)1,pt(ya));SendMessageW(d.Handle,0x200,(IntPtr)1,pt(ya+20));SendMessageW(d.Handle,0x200,(IntPtr)1,pt(yc));SendMessageW(d.Handle,0x202,IntPtr.Zero,pt(yc));bool drag=Model.Items[2].Key=="a";Model.Move("a","b");d.UpdateDock();
   Ok("K1",edge+" edge at "+dpi*100/96+"%: place, hit, drag, panel and menu",place&&hit&&ran&&sheet&&menu&&drag,"place="+place+" hit="+hit+" click="+ran+" sheet="+sheet+" bounds="+s+" anchor="+d.CellCenter("#pomo")+" menu="+menu+m+d.Bounds+" drag="+drag);if(dpi==96)shots.Add(d.Draw());}
  using(var all=new Bitmap(1400,260)){using(var g=Graphics.FromImage(all)){g.Clear(Color.SteelBlue);int y=10;foreach(var b in shots){if(b.Width>b.Height){var mid=b.Width/2;g.DrawImage(b,new Rectangle(10,y,250,48),0,0,250,48,GraphicsUnit.Pixel);g.DrawImage(b,new Rectangle(300,y,400,48),mid-200,0,400,48,GraphicsUnit.Pixel);g.DrawImage(b,new Rectangle(740,y,300,48),b.Width-300,0,300,48,GraphicsUnit.Pixel);y+=60;}b.Dispose();}}all.Save(Path.Combine(Path.GetDirectoryName(Self),"edges.png"));}

  Prefs.Put("edge",null);Prefs.Put("edge@M1","top");Prefs.Put("size@M1","150");App.SyncMonitors(new List<Mon>());App.SyncMonitors(new List<Mon>{mk(96),new Mon{H=new IntPtr(77),Bounds=new Rectangle(A.Bounds.X,A.Bounds.Y,800,600),Work=new Rectangle(A.Bounds.X,A.Bounds.Y,800,600),Id="M2",Device="x"}});
  Ok("K2","one display has its own edge and size, the other keeps the default",App.Docks[0].Side==Edge.Top&&App.Docks[0].Height==72&&App.Docks[1].Side==Edge.Right&&App.Docks[1].Width==48);
  Ok("K2","real displays have distinct lasting identities",real.Select(m=>m.Id).Distinct().Count()==real.Count&&real.All(m=>m.Id!=""));
  Prefs.Put("edge@M1",null);Prefs.Put("size@M1",null);Prefs.Put("edge","5");Prefs.Put("size","9999");Ok("K2","wrong values: default edge, size kept in limits",Prefs.Side(mk(96))==Edge.Right&&Prefs.Size(mk(96))==200);ClearOpt();

  Prefs.Put("islands","system,apps,focus");var e=dock("right",96);Ok("K3","island order",e.CellCenter("#clock")<e.IconCenter("a")&&e.IconCenter("a")<e.CellCenter("#pomo"));
  Prefs.Put("islands","apps,apps,nonsense");Ok("K3","damaged order is completed",Prefs.Order.SequenceEqual(new[]{"apps","focus","system"}));Prefs.Put("islands",null);
  Prefs.Put("show.focus","0");e=dock("right",96);bool f0=e.CellCenter("#pomo")<0&&e.CellCenter("#clock")>0;Prefs.Put("show.apps","0");e=dock("right",96);bool f1=e.Total==0&&e.CellCenter("")<0;Prefs.Put("show.system","0");e=dock("right",96);Ok("K3","islands hide; clock remains without exit icon",f0&&f1&&e.CellCenter("#clock")>0&&e.CellCenter("#exit")==IsleDock.None);ClearOpt();
  Sys.Audio=new FakeAudio();Sys.ReadAudio();bool v1=Modules.Indicators.Contains("#volume");Prefs.Put("ind.volume","0");Ok("K3","single indicator can be hidden",v1&&!Modules.Indicators.Contains("#volume"));Sys.Stop();ClearOpt();

  Prefs.Put("icon","20");e=dock("right",96);Func<IsleDock,int> ink=q=>{using(var b=q.Draw()){int n=0,c=q.IconCenter("a")-q.Top;for(int y=c-20;y<c+20;y++)if(b.GetPixel(24,y).ToArgb()!=b.GetPixel(24,c-21).ToArgb())n++;return n;}};int small=ink(e);Prefs.Put("icon","34");e=dock("right",96);int large=ink(e);Ok("K4","icon size",large>small,small+" < "+large+" px");
  Func<IsleDock,int> round=q=>{using(var b=q.Draw()){int n=0;while(n<30&&b.GetPixel(2+n,q.Middle.Top+1).A<128)n++;return n;}};Prefs.Put("corner","1");int sq=round(dock("right",96));Prefs.Put("corner","44");int rd=round(dock("right",96));Ok("K4","corner roundness",rd>sq+8,sq+" < "+rd+" px");
  double worst=99;foreach(var back in new[]{"#000000","#FFFFFF","#808080","#777777","#C00020","#FFEE00","#0078D4","#1D6F42"})foreach(var acc in new[]{"#FF0000","#101010","#F0F0F0","#00FF00"})foreach(var op in new[]{"80","100"})foreach(bool tr in new[]{false,true}){Model.Set.Opt["color.back"]=back;Model.Set.Opt["color.accent"]=acc;Model.Set.Opt["opacity"]=op;Look.SysTransparency=tr;Look.Apply(Model.Set,false,false);
   foreach(var c in new[]{Look.Text,Look.Sub,Look.Mint,Look.Lilac})worst=Math.Min(worst,Contrast(c,Look.Back));foreach(var bg in new[]{Color.Black,Color.White})if(!Look.Blur)worst=Math.Min(worst,Contrast(Look.Text,Over(Look.Back,Look.Alpha,bg)));worst=Math.Min(worst,Contrast(Look.Text,Look.Active));}
  Ok("K4","any color choice keeps text readable (4.5:1)",worst>=4.5,"worst "+worst.ToString("0.00"));ClearOpt();
  Model.Set.Opt["opacity"]="85";Look.SysTransparency=false;Look.Apply(Model.Set,false,false);bool solid=Look.Alpha==255;Model.Set.Opt["glass.force"]="1";Look.Apply(Model.Set,false,false);bool forced=Look.Alpha<230&&!Look.Blur;Look.Apply(Model.Set,false,true);Ok("K4","opacity: solid while Windows transparency is off unless allowed; high contrast always solid",solid&&forced&&Look.Alpha==255);ClearOpt();
  Model.Set.Motion="on";Func<string,long> time=sp=>{Prefs.Put("speed",sp);Look.Refresh(Model.Set);var q=dock("right",96);Wait(()=>!q.Animating);q.SetHover("b");var w=System.Diagnostics.Stopwatch.StartNew();Wait(()=>!q.Animating,4000);return w.ElapsedMilliseconds;};long slow=time("25"),fast=time("400");Ok("K4","animation speed",slow>fast*3,slow+" > "+fast+" ms");ClearOpt();

  int mo,ke;string tx;Ok("K5","shortcut rules",Keys_.Parse("Ctrl+Alt+T",out mo,out ke,out tx)&&mo==3&&ke==0x54&&Keys_.Parse("Alt+F5",out mo,out ke,out tx)&&ke==0x74&&!Keys_.Parse("T",out mo,out ke,out tx)&&!Keys_.Parse("Shift+T",out mo,out ke,out tx)&&!Keys_.Parse("Ctrl+Ctrl+A",out mo,out ke,out tx)&&!Keys_.Parse("Ctrl+F12",out mo,out ke,out tx)&&!Keys_.Parse("Ctrl+",out mo,out ke,out tx));
  Prefs.Put("key.exit","rubbish");bool ex=Keys_.Of("exit")=="Ctrl+Alt+T";Prefs.Put("key.exit",null);
  using(var c1=new Control_())using(var c2=new Control_()){Prefs.Put("key.exit","Ctrl+Alt+Shift+F22");Prefs.Put("key.notes","Ctrl+Alt+Shift+F23");c1.Register();bool first=c1.Shortcut=="Ctrl+Alt+Shift+F22"&&Keys_.Busy.Count==0;c2.Register();bool second=c2.Shortcut!=""&&c2.Shortcut!="Ctrl+Alt+Shift+F22"&&Keys_.Busy.Contains("notes")&&Keys_.Busy.Contains("exit");Ok("K5","busy shortcut: reported, exit falls back to another",ex&&first&&second,c2.Shortcut);
   e=dock("right",96);SendMessageW(c1.Handle,0x312,(IntPtr)5,IntPtr.Zero);Ok("K5","shortcut opens its panel",Sheet.Current is NotesSheet);Sheet.CloseAll();}ClearOpt();

  Model.Set.Pins.Add(new Pin{Key="exe:mine",Name="PrivateName",Path="C:\\private\\p.exe"});Model.Set.Order.Add("exe:privateorder");foreach(var kv in new[]{"edge=left","color.back=#203040","key.notes=Alt+F7","clip.on=1","pomo.focus=40","secret=x"})Prefs.Put(kv.Split('=')[0],kv.Split('=')[1]);Model.Set.Theme="light";
  string ex1=Transfer.Export(Model.Set);Ok("K6","export has no personal content",ex1.IndexOf("private",StringComparison.OrdinalIgnoreCase)<0&&!ex1.Contains("clip.on")&&!ex1.Contains("secret")&&ex1.Contains("opt\tedge\tleft"));
  var own=new Settings();own.Pins.Add(new Pin{Key="exe:own",Name="Own",Path="C:\\o.exe"});own.Order.Add("exe:own");own.Opt["icon"]="20";var im=Transfer.Import(ex1+"opt\tclip.on\t1\r\npin\tbad\tb\tc\td\t0\r\n",own);
  Ok("K6","import takes the look, keeps own pins, never turns clipboard on",im.Theme=="light"&&im.Opt["edge"]=="left"&&!im.Opt.ContainsKey("icon")&&im.Pins.Count==1&&im.Pins[0].Key=="exe:own"&&!im.Opt.ContainsKey("clip.on"));
  Model.Set=own;string bad=Env.FileIn("bad.isles"),good=Env.FileIn("good.isles");File.WriteAllText(bad,"isles-settings 1\r\ntheme\tlight");File.WriteAllText(good,ex1);Notice.LastTitle="";e=dock("right",96);bool rej=!SettingsSheet.Import(bad)&&Notice.LastTitle=="Settings were not imported"&&Model.Set.Theme=="dark"&&!SettingsSheet.Import(Env.FileIn("none.isles"));
  SettingsSheet.Page_(SettingsSheet.General);Modules.Open(App.Docks[0],"settings");bool acc2=SettingsSheet.Import(good)&&Model.Set.Opt["edge"]=="left"&&App.Docks[0].Side==Edge.Left;Application.DoEvents();Find<Button>("Undo import").PerformClick();Ok("K6","wrong file refused; import applies at once and can be undone",rej&&acc2&&Model.Set.Opt["edge"]=="right"&&Model.Set.Opt["icon"]=="20"&&Model.Set.Theme=="dark"&&Model.Set.Pins.Count==1);Sheet.CloseAll();

  File.WriteAllText(Env.FileIn("old2.txt"),"isles-settings 1\nmonitorOnly\t1\ntheme\tlight\nglass\tclear\nblur\t0\nmotion\ton\npin\texe:a\tA\tC:\\a.exe\t\t0\norder\texe:a\n");File.WriteAllText(Env.FileIn("old4.txt"),"isles-settings 1\nmonitorOnly\t0\ntheme\tdark\nglass\tauto\nblur\t1\nmotion\tauto\norder\texe:a\nopt\tpomo.focus\t40\nopt\tclip.on\t1\n");
  var o2=Settings.Load(Env.FileIn("old2.txt"));var o4=Settings.Load(Env.FileIn("old4.txt"));Ok("K7","0.2.0 and 0.4.0 settings load",o2.MonitorOnly&&o2.Theme=="light"&&o2.Glass=="clear"&&!o2.Blur&&o2.Pins.Count==1&&o4.Opt["pomo.focus"]=="40"&&o4.Opt["clip.on"]=="1");
  ClearModel();ClearOpt();Model.Merge(new[]{Fake("a",1,A.H),Fake("b",2,A.H)});e=dock("right",96);
  for(int t=0;t<6;t++){SettingsSheet.Page_(t);Modules.Open(App.Docks[0],"settings");Shot(Sheet.Current,"settings"+t+".png");string cut=Cut(Sheet.Current);bool fits=cut=="";Ok("K8","settings page "+(t+1)+" fits",fits&&A.Bounds.Contains(Sheet.Current.Bounds),cut);Sheet.CloseAll();}
  SettingsSheet.Page_(SettingsSheet.Appearance);Modules.Open(App.Docks[0],"settings");AllOf(Sheet.Current).OfType<ThemeCard>().First(c=>c.Text=="Paper").PerformClick();bool lit=Wait(()=>Look.Light&&Sheet.Current is SettingsSheet&&Sheet.Current.BackColor==Look.Back,3000);
  AllOf(Sheet.Current).OfType<Num>().First(c=>c.AccessibleName=="Icon size").Value=34;var before=App.Docks[0];bool ap=Wait(()=>App.Docks[0]!=before,3000)&&Sheet.Current is SettingsSheet;Ok("K8","changes apply at once, the panel stays open and they are saved",lit&&ap&&Settings.Load(Env.FileIn("settings.txt")).Opt["icon"]=="34"&&Settings.Load(Env.FileIn("settings.txt")).Opt["design"]=="paper");Sheet.CloseAll();
  var sn=File.ReadAllBytes(Env.FileIn("settings.txt"));Env.ReadOnly=true;SettingsSheet.Page_(SettingsSheet.Islands);Modules.Open(App.Docks[0],"settings");Find<CheckBox>("Battery").Checked=false;Pump(350);Env.ReadOnly=false;Ok("K8","preview: settings are not saved",!Prefs.On("ind.battery",true)&&File.ReadAllBytes(Env.FileIn("settings.txt")).SequenceEqual(sn));Sheet.CloseAll();
  ClearModel();ClearOpt();Model.Save();
 }
}
