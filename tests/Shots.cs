using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Screenshots of the real Isles.exe: sample data and its own backdrop window. IslesTests.exe shots <Isles.exe> <output folder>
static partial class Tests {
 class Backdrop:Form{
  public int Look_;protected override bool ShowWithoutActivation{get{return true;}}
  protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000088;return c;}}
  public Backdrop(Rectangle r){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;Bounds=r;DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){var c=new[]{new[]{0x3E54A0,0xB487C8},new[]{0xC4DCEF,0xF4E2CC},new[]{0x3A5484,0xC98A70}}[Look_];Func<int,Color> f=v=>Color.FromArgb(255,v>>16&255,v>>8&255,v&255);using(var b=new LinearGradientBrush(ClientRectangle,f(c[0]),f(c[1]),60f))e.Graphics.FillRectangle(b,ClientRectangle);}
 }
 class Doc:Form{
  protected override bool ShowWithoutActivation{get{return true;}}readonly int n;
  public Doc(int i,Rectangle r){n=i;Text="Demo: "+(i==0?"Trip plan.txt":"Budget.txt");StartPosition=FormStartPosition.Manual;Bounds=r;TopMost=true;BackColor=Color.White;}
  protected override void OnPaint(PaintEventArgs e){using(var f=new Font("Segoe UI",13,GraphicsUnit.Pixel))for(int i=0;i<9;i++)e.Graphics.DrawString(n==0?new[]{"Day 1: Galata, Karaköy","Day 2: Sultanahmet","Day 3: morning ferry"}[i%3]:"Item "+(i+1)+"      "+(i*35+40)+" TL",f,Brushes.Black,16,14+i*24);}
 }
 static int Shots(string exe,string to){
  isles=Path.GetFullPath(exe);to=Path.GetFullPath(to);string data=Path.Combine(Path.GetDirectoryName(Self),"shots-data");if(Directory.Exists(data))Directory.Delete(data,true);
  Environment.SetEnvironmentVariable("ISLES_TEST","SHOT");Environment.SetEnvironmentVariable("ISLES_DEMO","1");Environment.SetEnvironmentVariable("ISLES_DATA",data);Directory.CreateDirectory(Path.Combine(data,"notes"));
  var s=new Settings();s.Opt["clip.on"]="1";s.Save(Env.FileIn("settings.txt"));
  string check="☑ Galata Tower\r\n☐ Karaköy walk\r\n☐ Coffee at the pier\r\n☐ Evening ferry";var notes=new[]{"Istanbul trip\r\nA slow weekend by the water. Start early, walk a lot, keep the evening free.\r\n\r\n"+check,"Project ideas\r\n• Reading list\r\n• Photo book","Shopping\r\n☐ Coffee\r\n☐ Bread","Book notes\r\nChapter 3","Birthday dinner\r\nSaturday 19:30"};
  for(int i=0;i<notes.Length;i++){string f=Path.Combine(data,"notes","n"+i+".txt");File.WriteAllText(f,notes[i]);File.SetLastWriteTime(f,DateTime.Now.AddMinutes(-3*i));}
  var mins=new[]{75,50,100,25,125,50,75};File.WriteAllText(Env.FileIn("stats.txt"),String.Join("\n",mins.Select((m,i)=>DateTime.Today.AddDays(i-6).ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)+"\t"+m*60+"\t"+m/25)));
  var mon=Native.Monitors().Find(m=>m.Bounds.Width==1920&&m.Dpi==96)??Native.Monitors()[0];int wide=Math.Min(1000,mon.Bounds.Width-60);var area=new Rectangle(mon.Bounds.Right-50-wide,mon.Bounds.Top,wide,mon.Bounds.Height);
  var back=new Backdrop(area);back.Show();var d1=new Doc(0,new Rectangle(area.Left+30,area.Top+60,420,280));d1.Show();var d2=new Doc(1,new Rectangle(area.Left+60,area.Bottom-380,420,280));d2.Show();Pump(300);
  // Only the area containing the panels is captured; sample document windows appear in the live preview.
  for(int t=0;t<3;t++){
   string id=Pal.All[t].Id,dir=Path.Combine(to,id);Directory.CreateDirectory(dir);foreach(var f in Directory.GetFiles(dir,"*.png"))File.Delete(f);back.Look_=t;back.Invalidate();
   var p=Run(isles,"preview 90 "+id+" effects");Func<Process,IntPtr> dock=q=>DocksOf(q).FirstOrDefault(h=>area.Contains(Native.Frame(h)));if(!Wait(()=>ControlOf(p)!=IntPtr.Zero&&dock(p)!=IntPtr.Zero,8000)){Console.WriteLine("did not start "+id);Kill(p);continue;}Pump(1200);
   Hook(p,34);for(int i=0;i<6;i++){Hook(p,10);Pump(120);}Hook(p,14);
   Action<string,int> shot=(name,hook)=>{Hook(p,14);Pump(150);if(hook>=0)Hook(p,hook);Pump(1100);var old=Native.Frame(dock(p));Grab(p,area,Path.Combine(dir,name+".png"),old);};
   shot("dock",-1);shot("notes",2);shot("pomodoro",0);shot("system",6);shot("calendar",7);shot("clipboard",1);shot("shelf",3);shot("workspaces",4);for(int i=0;i<6;i++)shot("settings-"+(i+1),24+i);shot("menu",30);shot("menu-tools",33);shot("preview",31);shot("notice",32);
   Console.WriteLine(id+" "+Directory.GetFiles(dir,"*.png").Length+" images");Kill(p);Pump(400);
  }
  d1.Close();d2.Close();back.Close();return 0;
 }
 // The smallest area covering the Isles windows visible at that moment.
 static void Grab(Process p,Rectangle area,string file,Rectangle dock){
  Pump(60);var r=Rectangle.Empty;Native.EnumWindows((h,x)=>{if(Native.Pid(h)!=p.Id||!Native.IsWindowVisible(h))return true;var f=Native.Frame(h);f.Intersect(area);if(f.Width<60||f.Height<40||f.Height>area.Height*0.95)return true;r=r.IsEmpty?f:Rectangle.Union(r,f);return true;},IntPtr.Zero);
  if(r.IsEmpty)r=new Rectangle(dock.Left-110,dock.Top,dock.Width+110,dock.Height);else{r=Rectangle.Union(Rectangle.Inflate(r,14,14),new Rectangle(dock.Left,r.Top,dock.Width,r.Height));}r.Intersect(area);
  using(var b=new Bitmap(r.Width,r.Height)){using(var g=Graphics.FromImage(b))g.CopyFromScreen(r.Location,Point.Empty,r.Size);b.Save(file);}
 }
}
