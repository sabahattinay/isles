using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;

// Only when ISLES_TEST is defined: lets the long-run test drive the real program. The clipboard is fake here too.
static class TestHooks {
 static int seed;
 // For screenshots only: sample data instead of real windows, audio and network. Has no effect without ISLES_TEST.
 public static readonly bool Demo=Env.Test!=""&&Environment.GetEnvironmentVariable("ISLES_DEMO")=="1";
 class Audio_:IAudio{float v=.62f;bool m;public bool Read(out float a,out bool b){a=v;b=m;return true;}public void SetVolume(float a){v=a;}public void SetMuted(bool b){m=b;}public List<AudioDevice> Devices(){return new List<AudioDevice>{new AudioDevice{Id="1",Name="Speakers",Default=true},new AudioDevice{Id="2",Name="Headphones"}};}public bool SetDefault(string id){return true;}}
 public static void Fake(){Sys.Audio=new Audio_();Sys.ReadBattery=()=>new Battery{Present=true,Percent=82,Minutes=252};Sys.ReadWifi=Sys.ReadBluetooth=()=>Link.Connected;Sys.ReadWired=()=>false;}
 static readonly string[][] apps={new[]{"explorer.exe","File Explorer","2"},new[]{"system32\\notepad.exe","Notepad","2"},new[]{"system32\\mstsc.exe","Remote Desktop","1"},new[]{"system32\\charmap.exe","Character Map","1"},new[]{"regedit.exe","Registry Editor","1"},new[]{"system32\\cleanmgr.exe","Disk Cleanup","0"},new[]{"system32\\magnify.exe","Magnifier","0"}};
 public static IEnumerable<AppItem> Windows(){
  var real=new List<IntPtr>();Native.EnumWindows((h,p)=>{if(Native.IsWindowVisible(h)&&Native.Title(h).StartsWith("Demo: "))real.Add(h);return true;},IntPtr.Zero);string w=Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\";
  var mon=App.Docks.Count>0?App.Docks[0].Monitor.H:IntPtr.Zero;var a=new List<AppItem>();for(int n=0;n<apps.Length;n++){var i=new AppItem{Key="demo:"+n,Name=apps[n][1],Path=w+apps[n][0]};int k=int.Parse(apps[n][2]);i.Pinned=k==0;
   for(int j=0;j<k;j++)i.Wins.Add(n==1&&j<real.Count?new Win{H=real[j],Title=Native.Title(real[j]).Substring(6),Mon=mon}:new Win{H=new IntPtr(0x7F000000+n*16+j),Title=apps[n][1],Mon=mon});a.Add(i);}
  if(real.Count>0)App.Active=real[0];return a;
 }
 static readonly string[] texts={"https://example.com/istanbul-ferry-timetable","Galata Tower opens at 08:30, buy tickets online","Meeting moved to Thursday 14:00","#7655D6","Passport, charger, camera, umbrella, comfortable shoes","Dear team,\r\n\r\nPlease find the updated travel plan below. The first two days stay the same; on day three we take the morning ferry and come back before sunset.\r\n\r\nBest regards"};
 public class Clips_:IClipSource{
  public void Listen(bool on){}public bool Put(Clip c){return true;}
  public bool Read(out bool allowed,out string text,out Image image){
   allowed=true;text=null;image=null;seed++;if(Demo&&seed!=3){text=texts[seed%texts.Length];return true;}if(Demo)seed=5;if(seed%5!=0){text="sample "+seed+" "+new string('x',2000);return true;}
   var b=new Bitmap(1280,800,PixelFormat.Format32bppArgb);using(var g=Graphics.FromImage(b)){g.Clear(Color.White);var r=new Random(seed);for(int i=0;i<900;i++)using(var q=new SolidBrush(Color.FromArgb(r.Next(256),r.Next(256),r.Next(256))))g.FillRectangle(q,r.Next(1280),r.Next(800),r.Next(60),r.Next(30));}image=b;return true;
  }
 }
 static readonly string[] sheets={"pomodoro","clips","notes","shelf","spaces","settings","system","calendar"};
 static IsleDock Main_{get{return App.Docks.Find(x=>x.Monitor.Bounds.Width==1920)??App.Docks[0];}}
 public static void Run(int n){
  if(App.Docks.Count==0)return;var d=Demo?Main_:App.Docks[seed%App.Docks.Count];
  if(n<8){Sheet.CloseAll();if(n==6)Modules.Click(d,"#battery");else if(n==7)Modules.Click(d,"#clock");else Modules.Open(d,sheets[n]);}
  else if(n==10){Clips.Enable(true);Clips.Take();}
  // Clipboard upper limit: large images that do not compress.
  else if(n==17){var b=new Bitmap(1000,900,PixelFormat.Format32bppArgb);var q=b.LockBits(new Rectangle(0,0,1000,900),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb);var z=new byte[3600000];new Random(seed++).NextBytes(z);System.Runtime.InteropServices.Marshal.Copy(z,0,q.Scan0,z.Length);b.UnlockBits(q);Clips.TakeImage(b);}
  else if(n==11){if(!Pomodoro.Running)Pomodoro.Toggle();}
  else if(n==12)throw new InvalidOperationException("test crash");
  else if(n==13)App.Resume();
  else if(n==14){Sheet.CloseAll();if(Demo){Notice.Hide_();Previews.Hide_();if(App.Menu!=null)App.Menu.Close();}}
  else if(n==15){foreach(var x in App.Docks)x.SetHover(Model.Items.Select(i=>i.Key).Skip(seed++%3).FirstOrDefault());}
  else if(n>=20&&n<23){string id=Pal.All[n-20].Id;App.SetLook(s=>Look.Choose(s,id));}
  else if(n>=24&&n<30){Sheet.CloseAll();SettingsSheet.Page_(n-24);Modules.Open(Main_,"settings");}
  else if(n==30)App.ShowMenu(Main_,Model.Items[1],Main_.IconCenter(Model.Items[1].Key));
  else if(n==31){Sheet.CloseAll();Pointer.Pos=()=>Previews.Current!=null?Previews.Current.Location:new Point(-30000,0);Previews.Open(Main_,Model.Items[1]);}
  else if(n==32)Notice.Show("Focus finished","Short break (5 min) is next. Click here to start it.");
  else if(n==33)App.ShowMenu(Main_,Modules.ToolsMenu(Main_),Main_.CellCenter("#capture"));
  // Running timer: 6 min 36 s in by the fake clock, second round.
  else if(n==34){double t=0;Pomodoro.Now=()=>t;Pomodoro.Reset();Pomodoro.Round=1;Pomodoro.Toggle();for(int i=0;i<396;i+=12){t+=12000;Pomodoro.Tick();}}
  else if(n==16)foreach(var x in App.Docks)x.SetHover(null);
 }
}
