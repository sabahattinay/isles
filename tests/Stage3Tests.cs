using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

// 0.3.0: system island. All changes are tried on a fake device; real audio, network and Bluetooth are only read.
static partial class Tests {
 class FakeAudio:IAudio{
  public string DeviceName="Output a"; public bool On=true,M,Accept=true;public float V=.5f;public string Def="a";public int Sets;
  public bool Read(out float v,out bool m){v=V;m=M;return On;}public void SetVolume(float v){V=v;Sets++;}public void SetMuted(bool m){M=m;}
  public List<AudioDevice> Devices(){return new[]{"a","b"}.Select(i=>new AudioDevice{Id=i,Name=i=="a"?DeviceName:"Output "+i,Default=i==Def}).ToList();}
  public bool SetDefault(string id){if(Accept)Def=id;return Accept;}
 }
 static IsleDock OneDock(int dpi=96){var A=Native.Monitors()[0];App.shift=Math.Max(App.shift,56);App.SyncMonitors(new List<Mon>());App.SyncMonitors(new List<Mon>{new Mon{H=A.H,Bounds=A.Bounds,Work=A.Bounds,Dpi=dpi,Id="T1",Device=A.Device}});return App.Docks[0];}
 static void Press(IsleDock d,string cell,uint down){int p=d.CellCenter(cell)-d.Top;SendMessageW(d.Handle,down,(IntPtr)1,LP(d.Width/2,p));if(down==0x201)SendMessageW(d.Handle,0x202,IntPtr.Zero,LP(d.Width/2,p));}
 static void Wheel(IsleDock d,string cell,int n){SendMessageW(d.Handle,0x20A,(IntPtr)(n*120<<16),LP(d.Left+d.Width/2,d.CellCenter(cell)));}
 static IEnumerable<Control> AllOf(Control c){return c.Controls.Cast<Control>().SelectMany(x=>new[]{x}.Concat(AllOf(x)));}
 static T Find<T>(string text) where T:Control{return AllOf(Sheet.Current).OfType<T>().First(x=>x.Text==text);}
 static void Shot(Form f,string name){Application.DoEvents();using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Self),name));}}

 static void SystemTests(){
  ClearModel();Sys.Stop();App.Live=false;var d=OneDock();d.UpdateDock();
  Ok("S1","no hardware: no invented indicators",Modules.Indicators.Count==0&&d.CellCenter("#volume")<0&&d.CellCenter("#battery")<0&&d.CellCenter("#clock")>0);
  var au=new FakeAudio();Sys.Audio=au;Sys.Wifi=Link.Connected;Sys.Bluetooth=Link.Off;Sys.Power=Sys.FromRaw(0,0,42,7500);Sys.ReadAudio();d.UpdateDock();
  Ok("S1","present hardware shows its indicator",String.Join("",Modules.Indicators)=="#volume#network#bluetooth#battery"&&Modules.Indicators.All(i=>d.CellCenter(i)>0));
  Ok("S2","volume: wheel up and down, 2% steps",new Func<bool>(()=>{Wheel(d,"#volume",1);bool a=Math.Abs(au.V-.52f)<.001;Wheel(d,"#volume",-1);Wheel(d,"#volume",-1);return a&&Math.Abs(au.V-.48f)<.001;})(),au.V.ToString());
  au.V=.99f;for(int i=0;i<3;i++)Wheel(d,"#volume",1);bool top=au.V==1;au.V=.01f;for(int i=0;i<3;i++)Wheel(d,"#volume",-1);Ok("S2","volume stays between 0 and 100",top&&au.V==0);
  au.V=.5f;Press(d,"#volume",0x207);bool mu=au.M;Press(d,"#volume",0x207);bool un=!au.M;au.M=true;Wheel(d,"#volume",1);Ok("S2","middle click mutes and unmutes; volume up unmutes",mu&&un&&!au.M);
  Wheel(d,"#clock",1);Ok("S2","wheel elsewhere never changes volume",Math.Abs(au.V-.52f)<.001);
  au.On=false;Sys.ReadAudio();int sets=au.Sets;Sys.Step(1);Sys.ToggleMute();d.UpdateDock();Ok("S2","output removed: indicator goes, nothing is set",!Modules.Indicators.Contains("#volume")&&au.Sets==sets&&!au.M);au.On=true;Sys.ReadAudio();d.UpdateDock();

  string uri="";var ru=Modules.OpenUri;Modules.OpenUri=u=>{uri=u;return true;};
  Press(d,"#volume",0x201);var sh=Sheet.Current as SystemSheet;Ok("S3","system panel opens beside the dock, inside display",sh!=null&&d.Monitor.Bounds.Contains(sh.Bounds)&&sh.Right<=d.Left,sh==null?"":sh.Bounds.ToString());
  Shot(sh,"system-panel.png");
  AllOf(Sheet.Current).OfType<Choice>().First().SelectedIndex=1;Ok("S3","output device selection",au.Def=="b");
  au.Accept=false;Notice.LastTitle="";AllOf(Sheet.Current).OfType<Choice>().First().SelectedIndex=0;Ok("S3","selection refused: told, Windows page offered",au.Def=="b"&&Notice.LastTitle=="Output was not changed"&&uri=="ms-settings:sound");
  Sheet.CloseAll();Press(d,"#network",0x201);Find<Button>("Wi-Fi").PerformClick();bool w=uri=="ms-settings:network-wifi";Press(d,"#bluetooth",0x201);Find<Button>("Bluetooth").PerformClick();Ok("S3","Wi-Fi and Bluetooth pages",w&&uri=="ms-settings:bluetooth"&&Sheet.Current==null);
  Press(d,"#battery",0x201);Find<Button>("Quick settings").PerformClick();bool qa=App.LastKey=="Win+65";Press(d,"#battery",0x201);Find<Button>("Notifications").PerformClick();Ok("S3","quick settings and notification center shortcuts",qa&&App.LastKey=="Win+78");
  Press(d,"#battery",0x201);bool open=Sheet.Current!=null;Press(d,"#battery",0x201);Ok("S3","second click closes the panel",open&&Sheet.Current==null);
  Modules.OpenUri=ru;

  var p=Sys.FromRaw(1,8,80,-1);var none=Sys.FromRaw(1,128,255,-1);var low=Sys.FromRaw(0,4,5,600);
  Ok("S4","battery: charging, discharging, none, unknown",p.Present&&p.Charging&&p.Minutes==-1&&!none.Present&&!Sys.FromRaw(255,255,255,-1).Present&&low.Percent==5&&low.Minutes==10&&!low.Plugged);
  Sys.Power=p;bool c1=Modules.BatteryText=="Battery: 80% · charging";Sys.Power=Sys.FromRaw(0,0,42,7500);Ok("S4","battery text",c1&&Modules.BatteryText=="Battery: 42% · about 2 h 5 min left",Modules.BatteryText);
  var seen=new HashSet<string>();foreach(Link l in Enum.GetValues(typeof(Link))){Sys.Wifi=l;seen.Add(Modules.NetworkText);}Sys.Wifi=Link.Off;Sys.Wired=true;Ok("S4","each network state has its own text",seen.Count==5&&Modules.NetworkText.StartsWith("Wired network: connected"));Sys.Wired=false;

  Ok("S5","calendar grid",CalendarSheet.GridStart(new DateTime(2028,2,1),DayOfWeek.Monday)==new DateTime(2028,1,31)&&CalendarSheet.GridStart(new DateTime(2026,2,1),DayOfWeek.Sunday)==new DateTime(2026,2,1)&&CalendarSheet.GridStart(new DateTime(2026,2,1),DayOfWeek.Monday)==new DateTime(2026,1,26));
  Ok("S5","month change over year ends and limits",CalendarSheet.Shift(new DateTime(2026,12,1),1)==new DateTime(2027,1,1)&&CalendarSheet.Shift(new DateTime(2026,1,1),-1)==new DateTime(2025,12,1)&&CalendarSheet.Shift(new DateTime(9998,12,1),5).Year==9998);
  Press(d,"#clock",0x201);var cal=Sheet.Current as CalendarSheet;string h0=cal.Head_;cal.Go(1);bool ch=cal.Head_!=h0;cal.Go(-1);Ok("S5","calendar opens from the clock, months move",ch&&cal.Head_==h0&&cal.Days.Contains("28")&&d.Monitor.Bounds.Contains(cal.Bounds));Shot(cal,"calendar.png");
  Find<Button>("Notifications").PerformClick();Ok("S5","calendar closes on choosing notifications",Sheet.Current==null&&App.LastKey=="Win+78");

  Notice.LastTitle="";App.Peek();Ok("S6","tray in preview: explains, hides nothing",Notice.LastTitle=="The Windows taskbar is not hidden"&&d.Visible&&!App.Peeking);
  App.Live=true;d.UpdateDock();using(var ev=new EventWaitHandle(false,EventResetMode.ManualReset,Env.Name("Peek"))){
   Press(d,"#tray",0x201);bool on=App.Peeking&&ev.WaitOne(0)&&!d.Visible;App.SyncFullScreen(new HashSet<IntPtr>());bool still=!d.Visible;App.EndPeek();Ok("S6","tray button: docks step aside and return",on&&still&&!ev.WaitOne(0)&&d.Visible&&!App.Peeking);}
  App.Live=false;
  var b=StartBars(3,1);var pre=Bars.All().First(x=>!Bars.IsWindowVisible(x));var m=Run(isles,"trial 90");Wait(()=>Vis()==0&&Bars.HasState);Pump(800);
  using(var ev=EventWaitHandle.OpenExisting(Env.Name("Peek"))){
   ev.Set();bool shown=Wait(()=>Vis()==2);Pump(1200);bool stays=Vis()==2&&!Bars.IsWindowVisible(pre);ev.Reset();Ok("S6","guard shows only its own bars, then hides them again",shown&&stays&&Wait(()=>Vis()==0));
   var sw=Stopwatch.StartNew();ev.Set();Wait(()=>Vis()==2);Ok("S6","forgotten: guard hides by itself",Wait(()=>Vis()==0,40000),sw.ElapsedMilliseconds/1000+" s");
   ev.Set();Wait(()=>Vis()==2);m.Kill();Pump(1500);Ok("S6","main killed meanwhile: bars stay restored",Vis()==2&&!Bars.IsWindowVisible(pre)&&!Bars.HasState);
  }Kill(b);

  Sys.Stop();var real=new CoreAudio();float v;bool mt;bool has=real.Read(out v,out mt);int n=real.Devices().Count;Ok("S7","real sound is readable (read only)",has==(n>0)&&(!has||v>=0&&v<=1),"outputs="+n);
  Sys.Start();Wait(()=>false,1500);Console.WriteLine("INFO real states: wifi="+Sys.Wifi+" wired="+Sys.Wired+" bluetooth="+Sys.Bluetooth+" battery="+Sys.Power.Present);
  var self=Process.GetCurrentProcess();int h1=0;for(int i=0;i<300;i++){real.Read(out v,out mt);if(i==50){self.Refresh();h1=self.HandleCount;}}self.Refresh();Ok("S7","300 readings leak no handles",self.HandleCount-h1<=10,h1+">"+self.HandleCount);
  OneDock();d=App.Docks[0];Press(d,"#clock",0x201);Sheet.CloseAll();int g1=GetGuiResources(self.Handle,0),u1=GetGuiResources(self.Handle,1);for(int i=0;i<60;i++){Press(d,"#clock",0x201);Application.DoEvents();Sheet.CloseAll();}GC.Collect();GC.WaitForPendingFinalizers();Application.DoEvents();int g2=GetGuiResources(self.Handle,0),u2=GetGuiResources(self.Handle,1);
  Ok("S7","60 panels leave nothing behind",g2-g1<=8&&u2-u1<=8,"gdi "+g1+">"+g2+" user "+u1+">"+u2);Sys.Stop();
 }
}
