using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Theme, glass and motion decisions. The "auto" options follow the Windows setting.
class Pal {
 public string Id,Name,About;public bool Light;public Color Back,Edge,Text,Sub,Accent,Fill,OnFill,Mint,Lilac,Active,Hover,Mark,Card,Track;
 static Color C(int v){return Color.FromArgb(255,v>>16&255,v>>8&255,v&255);}
 static Pal Make(string id,string name,string about,bool light,params int[] v){return new Pal{Id=id,Name=name,About=about,Light=light,Back=C(v[0]),Edge=C(v[1]),Text=C(v[2]),Sub=C(v[3]),Accent=C(v[4]),Fill=C(v[5]),OnFill=C(v[6]),Mint=C(v[7]),Lilac=C(v[8]),Active=C(v[9]),Hover=C(v[10]),Mark=C(v[11]),Card=C(v[12]),Track=C(v[13])};}
 public static readonly Pal[] All={
  Make("midnight","Midnight","Navy glass, list and ring",false,0x101B35,0x43507A,0xF5F7FF,0xB9C6E1,0xB69AFB,0x7655D6,0xFFFFFF,0x7BE2C6,0xB69AFB,0x413873,0x223052,0x8FA0C4,0x1A2746,0x3C4870),
  Make("paper","Paper","Warm paper, tabs and bar",true,0xFCF8F2,0xDCD5C9,0x16242A,0x53646A,0x086D67,0x086D67,0xFFFFFF,0x0B756B,0x6B4BB8,0xDDEBE5,0xF1EBE1,0x74838A,0xF5EFE5,0xDAD5CB),
  Make("orbit","Orbit","Graphite, folding notes and dial",false,0x202226,0x41444C,0xF5F5F7,0xBBBCC4,0xFF903F,0xFF903F,0x202226,0x74E0BE,0xC3A6F2,0x403630,0x30333A,0x90929C,0x292C32,0x474A52)};
 public static Pal Of(string id){return All.FirstOrDefault(p=>p.Id==id)??All[0];}
}

static class Look {
 // Design: the card chosen by the user, if any. Otherwise derived from the old theme setting: dark is Midnight, light is Paper, auto is one of the two depending on Windows.
 public static string Design="midnight";public static bool Contrast_;
 public static Color Accent,Fill,OnFill,Track;
 public static string DesignOf(Settings s,bool systemLight){string d=Prefs.Get(s,"design","");return Pal.All.Any(p=>p.Id==d)?d:s.Theme=="light"||s.Theme=="auto"&&systemLight?"paper":"midnight";}
 public static bool Follows(Settings s){return s.Theme=="auto"&&!Pal.All.Any(p=>p.Id==Prefs.Get(s,"design",""));}
 // Saved custom colours are not deleted. Without color.use they apply as in the earlier version; choosing a theme card sets it to 0.
 public static bool OwnColours(Settings s){return Prefs.Get(s,"color.use","1")!="0"&&(Prefs.Colour(s,"color.back")!=null||Prefs.Colour(s,"color.accent")!=null);}
 public static void Choose(Settings s,string id){s.Opt["design"]=id;if(s.Opt.ContainsKey("color.back")||s.Opt.ContainsKey("color.accent"))s.Opt["color.use"]="0";}
 public static readonly string[] Modes={"auto","solid","subtle","medium","clear","custom"};
 public static readonly string[] Labels={"Use Windows setting","Solid","Subtle","Medium","Clear","Custom"};
 public static void SetGlass(Settings s,string mode,int percent=90){
  s.Glass=mode;
  s.Opt.Remove("opacity");
  s.Opt.Remove("glass.force");
  if(mode=="custom")s.Opt["opacity"]=percent.ToString();
  // Explicit presets apply only to Isles. Auto follows Windows again.
  if(mode!="auto"&&mode!="solid")s.Opt["glass.force"]="1";
 }
 public static int Percent{get{return (int)Math.Round(Alpha*100.0/255);}}
 // Only the islands use the configured opacity. Panels always have a solid background.
 public static bool Light,Motion,Blur,SysTransparency,SysAnimations;public static int Glass; // 0 solid, 1 subtle, 2 medium, 3 strong
 public static Color Back,Edge,Text,Sub,Mint,Lilac,Active,Hover,Mark,Card;
 static string sig="";
 public static string Stamp{get{return sig;}}
 static int Reg(string n,int d){try{return Convert.ToInt32(Registry.GetValue("HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize",n,d));}catch{return d;}}
 // System backdrop blur is available on Windows 11 22H2 and later while transparency is on.
 public static bool BlurAvailable{get{return SysTransparency&&Build>=22621;}}
 static readonly int Build=ReadBuild();
 static int ReadBuild(){int b;object v=null;try{v=Registry.GetValue("HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion","CurrentBuildNumber","0");}catch{}return int.TryParse(v as string,out b)?b:0;}
 public static bool Refresh(Settings s){
  int a;SysAnimations=!Native.SystemParametersInfoW(0x1042,0,out a,0)||a!=0;
  bool contrast=SystemInformation.HighContrast;SysTransparency=Reg("EnableTransparency",1)!=0&&!contrast;
  return Apply(s,Reg("SystemUsesLightTheme",0)!=0,contrast);
 }
 public static bool Apply(Settings s,bool systemLight,bool contrast){
  var p=Pal.Of(Design=DesignOf(s,systemLight));Light=p.Light;Contrast_=contrast;
  Motion=s.Motion=="on"||(s.Motion=="auto"&&SysAnimations);
  bool see=!contrast&&(SysTransparency||Prefs.Get(s,"glass.force","")=="1");Glass=!see?0:s.Glass=="subtle"?1:s.Glass=="medium"?2:s.Glass=="clear"?3:s.Glass=="auto"||s.Glass=="custom"?2:0;
  Blur=Glass>0&&s.Blur&&BlurAvailable;
  Back=p.Back;Edge=p.Edge;Text=p.Text;Sub=p.Sub;Accent=p.Accent;Fill=p.Fill;OnFill=p.OnFill;Mint=p.Mint;Lilac=p.Lilac;Active=p.Active;Hover=p.Hover;Mark=p.Mark;Card=p.Card;Track=p.Track;
  if(contrast){Func<Color,Color> o=c=>Color.FromArgb(255,c.R,c.G,c.B);Back=Card=o(SystemColors.Window);Text=Sub=Edge=Mark=o(SystemColors.WindowText);Light=Lum(Back)>.4;Fill=o(SystemColors.Highlight);OnFill=o(SystemColors.HighlightText);Accent=Mint=Lilac=Text;Hover=Active=Mix(Back,Text,.15);Track=Mix(Back,Text,.35);}
  if(!contrast&&OwnColours(s))Tint(Prefs.Colour(s,"color.back"),Prefs.Colour(s,"color.accent"));
  int level=Glass==0?255:Blur?new[]{0,204,179,153}[Glass]:new[]{0,242,227,209}[Glass],own=Prefs.Num(s,"opacity",0,60,100);if(see&&own>0&&s.Glass!="solid"){level=(int)Math.Round(own*2.55);if(level<255&&Glass==0)Glass=1;if(level==255){Glass=0;Blur=false;}}
  // With a custom colour, the background is made more opaque until text is readable over both black and white.
  if(!Blur)while(level<255&&new[]{Text,Sub,Mint,Lilac,Accent}.Any(c=>Worst(c,level)<4.5))level++;Alpha=level;
  string n=SysTransparency+"|"+contrast+"|"+Alpha+"|"+Text.ToArgb()+"|"+Light+"|"+Motion+"|"+Glass+"|"+Blur+"|"+Mint.ToArgb()+"|"+Back.ToArgb()+"|"+Accent.ToArgb()+"|"+Design;bool changed=n!=sig;sig=n;return changed;
 }
 // Without blur, the background is kept more opaque so text is readable over any backdrop.
 public static int Alpha=255;
 // Have the panel colours changed?
 public static string Palette{get{return Back.ToArgb()+"|"+Text.ToArgb()+"|"+Mint.ToArgb()+"|"+Accent.ToArgb()+"|"+Design;}}
 static double Lum(Color c){Func<int,double> f=v=>{double x=v/255.0;return x<=.03928?x/12.92:Math.Pow((x+.055)/1.055,2.4);};return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
 public static double Contrast(Color a,Color b){double x=Lum(a),y=Lum(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
 public static Color Mix(Color a,Color b,double k){return Color.FromArgb((int)Math.Round(a.R+(b.R-a.R)*k),(int)Math.Round(a.G+(b.G-a.G)*k),(int)Math.Round(a.B+(b.B-a.B)*k));}
 static double Worst(Color c,int alpha){return Math.Min(Contrast(c,Mix(Color.Black,Back,alpha/255.0)),Contrast(c,Mix(Color.White,Back,alpha/255.0)));}
 static Color Readable(Color c,params Color[] on){for(double k=0;k<1;k+=.05){var x=Mix(c,Text,k);if(on.All(b=>Contrast(x,b)>=4.5))return x;}return Text;}
 // User colour: the text colour is chosen by brightness, other shades are derived from the background.
 static void Tint(Color? back,Color? accent){
  if(back!=null){
   Back=back.Value;Light=Contrast(Color.Black,Back)>=Contrast(Color.White,Back);var full=Light?Color.Black:Color.White;Text=Mix(full,Back,.06);if(Contrast(Text,Back)<7)Text=full;
   Hover=Mix(Back,full,.12);Active=Mix(Back,full,.2);Card=Mix(Back,full,.05);Edge=Mix(Back,full,.3);if(Contrast(Text,Active)<4.5){Active=Hover=Card=Back;}
   Sub=Readable(Mix(Text,Back,.25),Back);Mark=Mix(Text,Back,.3);Mint=Readable(Light?Color.FromArgb(0,88,70):Color.FromArgb(95,235,197),Back);Lilac=Readable(Light?Color.FromArgb(92,52,176):Color.FromArgb(189,165,255),Back);
   Accent=Readable(Accent,Back);Track=Mix(Back,full,.22);
  }
  if(accent!=null)Accent=Mint=Readable(accent.Value,Back);
  Fill=Accent;OnFill=Contrast(Color.White,Fill)>=4.5?Color.White:Color.Black;if(Contrast(Accent,Active)<3)Active=Mix(Back,Text,.12);
 }
}

// Blurred glass behind the island. Uses Windows' own backdrop; created only while Look.Blur is on.
class Pane:Form {
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000088;return cp;}}
 public Pane(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;BackColor=Color.Black;}
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);int round=2,dark=Look.Light?0:1,acrylic=3,none=-2;
  Native.DwmSetWindowAttribute(Handle,33,ref round,4);Native.DwmSetWindowAttribute(Handle,20,ref dark,4);Native.DwmSetWindowAttribute(Handle,34,ref none,4);
  var m=new Native.RECT{L=-1,T=-1,R=-1,B=-1};Native.DwmExtendFrameIntoClientArea(Handle,ref m);Native.DwmSetWindowAttribute(Handle,38,ref acrylic,4);
  IntPtr r;Native.SendMessageTimeoutW(Handle,0x86,(IntPtr)1,IntPtr.Zero,2,100,out r);
 }
 // The window is never activated; it is treated as active so that Windows does not turn the glass into its "inactive" flat colour.
 protected override void WndProc(ref Message m){if(m.Msg==0x86)m.WParam=(IntPtr)1;base.WndProc(ref m);}
}

// Persistent drawing surface: hands only the changed band to Windows, without allocating a new bitmap per frame.
class Surface:IDisposable {
 IntPtr dc,bmp,old;public readonly Bitmap Image;public readonly Graphics G;public readonly Size Size;
 public Surface(Size s){
  Size=s;dc=Native.CreateCompatibleDC(IntPtr.Zero);IntPtr bits;bmp=Native.CreateSurface(dc,s,out bits);
  if(bmp==IntPtr.Zero){Native.DeleteDC(dc);throw new OutOfMemoryException("surface");}
  old=Native.SelectObject(dc,bmp);Image=new Bitmap(s.Width,s.Height,s.Width*4,PixelFormat.Format32bppPArgb,bits);G=Graphics.FromImage(Image);
 }
 public bool Push(IntPtr h,Point at,Rectangle dirty,byte alpha){G.Flush(FlushIntention.Sync);return Native.PushLayer(h,at,Size,dc,dirty,alpha);}
 public void Dispose(){G.Dispose();Image.Dispose();Native.SelectObject(dc,old);Native.DeleteObject(bmp);Native.DeleteDC(dc);}
}

// Runs only during animation: waits for the monitor's real vertical refresh and requests a frame.
// There is no fixed FPS; the thread sleeps while idle and is never created if motion is off.
class Pacer:IDisposable {
 public const int Frame=0x8001;
 // Windows composes all displays at a common pace. Following it reduces latency on fast displays; on a 60 Hz display the monitor's own pace is enough.
 public static int Force=0; // measurement only: 1 monitor, 2 compositor
 readonly string device;readonly IntPtr target;Thread thread;readonly AutoResetEvent go=new AutoResetEvent(false);volatile bool run,quit;int pending;
 public long Waits;public bool Vblank;public bool Running{get{return run;}}public bool Started{get{return thread!=null;}}
 public Pacer(string d,IntPtr h){device=d;target=h;}
 public void Start(){
  if(run||quit)return;run=true;
  if(thread==null){thread=new Thread(Loop,262144){IsBackground=true,Name="pacer",Priority=ThreadPriority.AboveNormal};thread.Start();}
  go.Set();
 }
 public void Stop(){run=false;}
 public void Done(){Interlocked.Exchange(ref pending,0);}
 void Loop(){
  uint adapter,source;bool ok=Native.OpenDisplay(device,out adapter,out source),clock=Force==0?Native.RefreshRate(device)>75:Force==2;
  while(true){
   go.WaitOne();
   while(run&&!quit){
    Vblank=clock&&Native.WaitClock()||ok&&Native.WaitVblank(adapter,source);
    if(!Vblank&&Native.DwmFlush()!=0)Thread.Sleep(15); // display is off
    Waits++;
    if(run&&!quit&&Interlocked.CompareExchange(ref pending,1,0)==0&&!Native.PostMessageW(target,Frame,IntPtr.Zero,IntPtr.Zero))Interlocked.Exchange(ref pending,0);
   }
   if(quit)break;
  }
  if(ok)Native.CloseDisplay(adapter);
 }
 public void Dispose(){quit=true;run=false;go.Set();}
}

// Badge sources: (1) the unread count an app writes in its own title, (2) Windows' "needs attention" flag.
// A number is accepted only when it appears with the app's own name; otherwise nothing is made up.
static class Badges {
 public const int Dot=-1;
 static readonly HashSet<IntPtr> asking=new HashSet<IntPtr>();
 public static void Flash(IntPtr h){if(h!=IntPtr.Zero&&h!=App.Active)asking.Add(h);}
 public static void Seen(IntPtr h){asking.Remove(h);}
 public static void Forget(Predicate<IntPtr> gone){asking.RemoveWhere(gone);}
 // Only apps that generate their whole title, and only the exact format. Browser tabs, document names and folder names do not count.
 public static int FromTitle(string key,string app,string title){
  if(String.IsNullOrEmpty(key)||title==null)return 0;int n;
  if(key.EndsWith("\\telegram.exe")||key.StartsWith("id:telegram"))return title.StartsWith("Telegram (")&&title.EndsWith(")")&&Number(title.Substring(10,title.Length-11),out n)?n:0;
  if(key.Contains("whatsappdesktop"))return Lead(title,"WhatsApp",false,out n)?n:0;
  if(key.EndsWith("\\discord.exe")||key.StartsWith("id:com.squirrel.discord"))return Lead(title,"Discord",true,out n)?n:0;
  // Web app installed from a browser: its identity contains "_crx_" and its title is "Name - (3) Name" or "(3) Name".
  if(key.Contains("_crx_")&&!String.IsNullOrEmpty(app)){if(title.StartsWith(app+" - ",StringComparison.Ordinal))title=title.Substring(app.Length+3);return Lead(title,app,false,out n)?n:0;}
  return 0;
 }
 static bool Lead(string t,string name,bool more,out int n){
  n=0;int e=t.IndexOf(") ");if(!t.StartsWith("(")||e<2||!Number(t.Substring(1,e-1),out n))return false;
  string rest=t.Substring(e+2);return rest==name||(more&&(rest.StartsWith(name+" | ")||rest.StartsWith(name+" - ")));
 }
 static bool Number(string s,out int n){return int.TryParse(s.TrimEnd('+'),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out n)&&n>0&&n<100000;}
 public static int For(AppItem i,IEnumerable<Win> wins){
  int max=0;bool ask=false;foreach(var w in wins){max=Math.Max(max,FromTitle(i.Key,i.Name,w.Title));ask|=asking.Contains(w.H);}
  return max>0?max:ask?Dot:0;
 }
}
