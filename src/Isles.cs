using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly:AssemblyTitle("Isles")]
[assembly:AssemblyProduct("Isles")]
[assembly:AssemblyVersion("0.9.6.0")]
[assembly:AssemblyFileVersion("0.9.6.0")]

// Invisible control window: shortcuts and the guard's liveness check.
class Control_:Form {
 public string Shortcut="";
 static readonly int shell=Native.RegisterWindowMessageW("SHELLHOOK");
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.RegisterShellHookWindow(Handle);}
 protected override void OnHandleDestroyed(EventArgs e){Native.DeregisterShellHookWindow(Handle);base.OnHandleDestroyed(e);}
 public Control_(){Text="IslesControl";ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;CreateHandle();}
 protected override void SetVisibleCore(bool v){base.SetVisibleCore(false);}
 public void Register(){
  Keys_.Busy.Clear();Shortcut="";for(int i=0;i<Keys_.All.Length;i++)Native.UnregisterHotKey(Handle,i+1);
  for(int i=0;i<Keys_.All.Length;i++){string id=Keys_.All[i][0],t;int m,k;if(!Keys_.Parse(Keys_.Of(id),out m,out k,out t))continue;bool ok=Native.RegisterHotKey(Handle,i+1,(uint)(0x4000|m),(uint)k);if(!ok)Keys_.Busy.Add(id);if(id=="exit"&&ok)Shortcut=t;}
  // There is always a shortcut to exit.
  if(Shortcut==""&&Keys_.Of("exit")!="Ctrl+Alt+T"&&Native.RegisterHotKey(Handle,1,0x4003,0x54))Shortcut="Ctrl+Alt+T";
  if(Shortcut==""&&Native.RegisterHotKey(Handle,1,0x4007,0x54))Shortcut="Ctrl+Alt+Shift+T";
 }
 protected override void WndProc(ref Message m){if(m.Msg==0x312){int n=(int)m.WParam;if(n==1)App.Quit("shortcut");else if(n>1&&n<=Keys_.All.Length)App.OpenByKey(Keys_.All[n-1][0]);return;}
  // Resume from sleep: the graphics card may have dropped the surfaces, so the islands are rebuilt.
  if(m.Msg==0x7E)App.DisplayChanged(); if(m.Msg==0x218&&((int)m.WParam==0x12||(int)m.WParam==7))App.Resume();
  if(Env.Test!=""&&m.Msg==0x80FE){TestHooks.Run((int)m.WParam);return;}
  if(m.Msg==0x31D){Clips.Changed();return;}
  if(m.Msg==shell&&((long)m.WParam==4||(long)m.WParam==0x8004))App.SyncActive();
  if(m.Msg==shell&&(long)m.WParam==0x8006)Badges.Flash(m.LParam);
  if(m.Msg==0x1A||m.Msg==0x31A||m.Msg==0x15)App.LookDirty=true;base.WndProc(ref m);}
}

static class App {
 public static List<IsleDock> Docks=new List<IsleDock>();public static IntPtr Active;public static ContextMenuStrip Menu;public static bool LookDirty,Live;
 public static IntPtr ControlHandle{get{return control==null||!control.IsHandleCreated?IntPtr.Zero:control.Handle;}}
 static Control_ control;static EventWaitHandle stop;static Process watcher;public static int shift;static string monitorSig="";static HashSet<IntPtr> full=new HashSet<IntPtr>();
 static readonly int own=Process.GetCurrentProcess().Id;

 public static bool OldVersionRunning(){if(Env.Test!="")return false;Mutex m;if(!Mutex.TryOpenExisting("Local\\AdalarTrial1",out m))return false;m.Dispose();return true;}
 public static void Quit(string why){Env.Log("quit: "+why);Application.Exit();}
 public static string LastKey="";
 public static void Key(byte k,bool win){LastKey=(win?"Win+":"")+k;if(Env.Test!="")return; // tests never send keys
  if(win)Native.keybd_event(91,0,0,UIntPtr.Zero);Native.keybd_event(k,0,0,UIntPtr.Zero);Native.keybd_event(k,0,2,UIntPtr.Zero);if(win)Native.keybd_event(91,0,2,UIntPtr.Zero);}
 // The open panel is rebuilt in the same place with the new look: note, caret, scroll position and text are kept.
 public static void RefreshLook(){LookDirty=false;string old=Look.Palette;bool changed=Look.Refresh(Model.Set);var settings=Sheet.Current as SettingsSheet;if(settings!=null)settings.SyncGlass();if(!changed)return;Previews.Hide_();foreach(var d in Docks)d.LookChanged();
  if(old!=Look.Palette&&Sheet.Current!=null){if(Sheet.Current.IsHandleCreated)Sheet.Current.BeginInvoke(new Action(Sheet.Rebuild));else Sheet.Rebuild();}}
 // From the settings screen: the island style is rebuilt and the panel stays open.
 public static void ApplySettings(){RefreshLook();monitorSig="";if(Docks.Count>0)SyncMonitors(Docks.Select(d=>d.Monitor).ToList());Clips.Apply();}
 public static void Resume(){Env.Log("resume");resumed=true;}
 static bool resumed; public static void DisplayChanged(){Native.ResetDisplays();monitorSig="";}
 public static void RegisterKeys(){if(control!=null&&control.IsHandleCreated)control.Register();}
 public static void OpenByKey(string id){
  if(Docks.Count==0||Peeking||id!="settings"&&!Modules.Tools)return;var m=Native.MonitorFromWindow(Native.GetForegroundWindow(),2);var d=Docks.Find(x=>x.Monitor.H==m&&x.Visible)??Docks.Find(x=>x.Visible)??Docks[0];Modules.Open(d,id);
 }
 public static void SetLook(Action<Settings> a){a(Model.Set);Model.Save();RefreshLook();}
 public static void SyncActive(){
  var f=Native.GetForegroundWindow();
  if(f==Active||Native.Pid(f)==own)return;
  Active=f;Badges.Seen(f);UpdateAll();
 }
 public static void UpdateAll(){foreach(var d in Docks)if(d.Visible)d.UpdateDock();}

 // Monitors added or removed, resolution and scale changes. If the list is empty during sleep, the current islands are kept.
 public static bool SyncMonitors(List<Mon> mons){
  if(mons.Count==0)return false;string sig=String.Join(";",mons.Select(m=>m.Sig+"|"+m.Id+"|"+Prefs.Side(m)+"|"+Prefs.Size(m)));if(sig==monitorSig)return false;monitorSig=sig;
  Previews.Hide_();CloseMenu();var old=Docks;Docks=new List<IsleDock>();
  foreach(var m in mons){var d=new IsleDock(m,shift);Docks.Add(d);if(Peeking||full.Contains(m.H))continue;d.Appear();}
  var home=Sheet.Current==null?null:Docks.Find(d=>d.Monitor.H==Sheet.Current.Home.Monitor.H);if(home==null&&(Sheet.Current is NotesSheet||Sheet.Current is CaptureSheet)&&Docks.Count>0)home=Docks[0];if(home!=null&&(Sheet.Current is SettingsSheet||(Sheet.Current is NotesSheet||Sheet.Current is CaptureSheet)))Sheet.Current.Rehome(home);else Sheet.CloseAll();foreach(var d in old){d.Close();d.Dispose();}
  Env.Log("displays="+mons.Count+" docks="+Docks.Count);return true;
 }
 public static void SyncFullScreen(HashSet<IntPtr> now){
  full=now;
  foreach(var d in Docks){bool hide=full.Contains(d.Monitor.H)||Peeking;
   if(hide&&d.Visible){if(Previews.Current!=null&&Previews.Current.Home==d)Previews.Hide_();d.Vanish();}
   else if(!hide&&!d.Visible)d.Appear();}
 }

 public static ContextMenuStrip BuildMenu(IsleDock d,AppItem i){
  var m=new Menu_(d.S);Func<string,bool,Action,ToolStripMenuItem> item=(text,on,act)=>new ToolStripMenuItem(text,null,(s,a)=>act()){Checked=on};
  if(i!=null){
   var v=Model.Windows(i,d.Monitor.H);var head=m.Items.Add(i.Name.Replace("&","&&"));head.Enabled=false;
   m.Put(i.Wins.Count>0?Glyph.Add:Glyph.Open,i.Wins.Count>0?"Open new window":"Open",()=>Model.Launch(i));
   if(i.Pinned||i.Path!="")m.Put(i.Pinned?Glyph.Unpin:Glyph.Pin,i.Pinned?"Unpin":"Pin",()=>{Model.TogglePin(i);UpdateAll();});
   if(v.Count==1){var h=v[0].H;m.Put(Glyph.Window,"Keep on top",()=>Tops.Toggle(h)).Checked=Tops.Has(h);}
   if(v.Count>0)m.Put(Glyph.Close,v.Count==1?"Close window":"Close all windows ("+v.Count+")",()=>{foreach(var x in v)Model.Close(x.H);});
   m.Items.Add(new ToolStripSeparator());
  }else{
   if(d.Total>d.ShownCount){var all=new ToolStripMenuItem("All apps"){Tag=Glyph.Window};foreach(var x in Model.For(d.Monitor.H)){var c=x;all.DropDownItems.Add(x.Name.Replace("&","&&"),null,(s,a)=>d.Click_(c));}m.Items.Add(all);}
   if(Modules.Tools){var tools=new ToolStripMenuItem("Tools"){Tag=Glyph.Quick};using(var menu=Modules.ToolsMenu(d)){foreach(var entry in menu.Items.Cast<ToolStripItem>().ToArray())tools.DropDownItems.Add(entry);}m.Items.Add(tools);}
   m.Put(Glyph.Reset,"Reset Pomodoro",()=>{Pomodoro.Reset();UpdateAll();});
  }
  var st=Model.Set;Action<ToolStripMenuItem,string,bool,Action<Settings>> add=(to,text,on,act)=>to.DropDownItems.Add(item(text,on,()=>SetLook(act)));
  var theme=new ToolStripMenuItem("Theme"){Tag=Glyph.Palette};bool follow=Look.Follows(st);foreach(var x in Pal.All){var p=x;add(theme,p.Name,!follow&&Look.Design==p.Id,o=>Look.Choose(o,p.Id));}
  theme.DropDownItems.Add(new ToolStripSeparator());add(theme,"Follow Windows (Paper or Midnight)",follow,o=>{o.Opt.Remove("design");o.Theme="auto";});m.Items.Add(theme);
  var set=new ToolStripMenuItem("Settings"){Tag=Glyph.Settings};
  set.DropDownItems.Add(item("All settings…",false,()=>{if(d.IsDisposed)return;Sheet.CloseAll();Modules.Open(d,"settings");}));set.DropDownItems.Add(new ToolStripSeparator());
  set.DropDownItems.Add(item("Show windows from all displays",!st.MonitorOnly,()=>SetMode(false)));
  set.DropDownItems.Add(item("Show windows from this display only",st.MonitorOnly,()=>SetMode(true)));
  set.DropDownItems.Add(new ToolStripSeparator());
  var glass=new ToolStripMenuItem("Glass");
  for(int j=0;j<Look.Modes.Length;j++){
   string mode=Look.Modes[j],label=Look.Labels[j];
   if(mode=="auto")label+=Look.SysTransparency?" (on)":" (off)";
   if(mode=="custom"&&st.Glass!="custom")continue;
   add(glass,label,st.Glass==mode,x=>Look.SetGlass(x,mode,Prefs.Num(x,"opacity",90,60,100)));
  }
  glass.DropDownItems.Add(new ToolStripSeparator());add(glass,Look.BlurAvailable?"Background blur":"Background blur (unavailable: Windows transparency is off)",Look.Blur,x=>x.Blur=!x.Blur);glass.DropDownItems[glass.DropDownItems.Count-1].Enabled=Look.BlurAvailable&&Look.Glass!=0;
  var motion=new ToolStripMenuItem("Animations");add(motion,"Use Windows setting ("+(Look.SysAnimations?"on":"off")+")",st.Motion=="auto",x=>x.Motion="auto");add(motion,"On",st.Motion=="on",x=>x.Motion="on");add(motion,"Off (reduce motion)",st.Motion=="off",x=>x.Motion="off");
  set.DropDownItems.AddRange(new ToolStripItem[]{glass,motion,new ToolStripSeparator()});
  bool auto=Startup.Enabled;var boot=item(Env.ReadOnly?"Start with Windows (not available in preview)":"Start with Windows",auto,()=>{try{Startup.Enabled=!auto;}catch(Exception e){Notice.Show("Startup setting was not changed",e.Message);}});boot.Enabled=!Env.ReadOnly;set.DropDownItems.Add(boot);
  m.Items.Add(set);m.Items.Add(new ToolStripSeparator());
  m.Put(Glyph.Exit,"Exit && restore Windows taskbars",()=>Quit("menu")).ToolTipText=control!=null?control.Shortcut:"";
  return m;
 }
 public static void SetMode(bool only){Model.Set.MonitorOnly=only;Model.Save();Previews.Hide_();UpdateAll();}
 static void CloseMenu(){if(Menu!=null)Menu.Close();}
 // System tray: the taskbar hidden by Isles is shown briefly while the islands step aside. This is how to reach the tray while the real taskbar is hidden.
 static EventWaitHandle peek;static DateTime peekEnd;public static bool Peeking{get{return peek!=null;}}
 public static void Peek(){
  if(!Live){Notice.Show("The Windows taskbar is not hidden","This preview does not hide the taskbar. Use the tray icons on the Windows taskbar itself.");return;}
  if(peek!=null){EndPeek();return;}
  EventWaitHandle e;if(!EventWaitHandle.TryOpenExisting(Env.Name("Peek"),out e)){Notice.Show("Tray icons are not available","The Isles guard did not answer. Press Win+B or use Restore.cmd.");return;}
  peek=e;peekEnd=DateTime.UtcNow.AddSeconds(20);Previews.Hide_();Sheet.CloseAll();e.Set();foreach(var d in Docks)d.Vanish();
  Notice.Show("Windows taskbar shown for 20 seconds","Use the tray icons now. Click this message to hide it sooner.",EndPeek,20000);Env.Log("peek start");
 }
 public static void EndPeek(){if(peek==null)return;peek.Reset();peek.Dispose();peek=null;Notice.Hide_();Env.Log("peek end");SyncFullScreen(full);}
 public static void ShowMenu(IsleDock d,AppItem i,int y){Sheet.CloseAll();ShowMenu(d,BuildMenu(d,i),y);}
 public static void ShowMenu(IsleDock d,ContextMenuStrip m,int y){
  CloseMenu();Menu=m;var skin=m as Menu_;if(skin!=null){skin.Ready();skin.Animate(d.Monitor);}
  var r=Popup.Near(m.GetPreferredSize(Size.Empty),d,y);
  m.Closed+=(s,a)=>{if(Menu==m)Menu=null;if(Docks.Count>0)Docks[0].BeginInvoke(new Action(m.Dispose));};
  var watch=new System.Windows.Forms.Timer{Interval=40};
  // The island does not take focus, so clicks outside the menu and Esc are tracked here.
  watch.Tick+=(s,a)=>{
   if(Menu!=m){watch.Dispose();return;}
   bool click=((Native.GetAsyncKeyState(1)|Native.GetAsyncKeyState(2))&0x8000)!=0;
   if((Native.GetAsyncKeyState(27)&0x8000)!=0||(click&&Native.Pid(Native.WindowFromPoint(Cursor.Position))!=own))m.Close();
  };
  m.Show(r.Location);
  // The real width is known only after opening; if it overlaps the island, it is moved back.
  var real=Popup.Near(m.Size,d,y);if(real.Location!=m.Location)m.Location=real.Location;watch.Start();
 }

 [STAThread] static int Main(string[] args){
  Native.SetProcessDpiAwarenessContext((IntPtr)(-4));
  if(args.Contains("show-all-taskbars"))return Guard.Emergency(true);
  if(args.Contains("restore"))return Guard.Emergency(false);
  if(args.Contains("status")){Env.Log("status bars="+Bars.Count()+" old version="+OldVersionRunning());return 0;}
  return RunMain(args);
 }
 public static int Seconds(string[] args){int n;foreach(var a in args)if(int.TryParse(a,out n)&&n>0)return n;return 0;}
 static int RunMain(string[] args){
  bool preview=args.Contains("preview"),trial=args.Contains("trial"),first;int seconds=0;
  seconds=Seconds(args);
  if((preview||trial)&&seconds<=0)seconds=30;
  Application.EnableVisualStyles();Env.ReadOnly=preview;
  using(var mutex=new Mutex(true,Env.Name(preview?"Preview":"Main"),out first)){
   if(!first)return 3;
   if(!preview&&OldVersionRunning()){Env.Log("refused: old version is running");Notice.Block("The earlier version is still running","Close it with its × button first, then start Isles again. Nothing was changed.");return 4;}
   AppDomain.CurrentDomain.UnhandledException+=(s,e)=>{var x=e.ExceptionObject as Exception;Env.Log("crash "+(x==null?"?":x.GetType().Name+"\r\n"+x.StackTrace));Environment.Exit(1);};
   Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
   stop=new EventWaitHandle(false,EventResetMode.ManualReset,Env.Name(preview?"StopPreview":"Stop"));stop.Reset();
   if(trial)Env.Log("trial before bars="+Bars.Count());
   // If the previous session ended abruptly, restore what it left recorded first.
   if(!preview&&Bars.HasState)Bars.Restore(Bars.LoadState());
   shift=0;
   Model.Load();
   // Preview only, in memory only: shows the effects without touching saved preferences.
   if(preview&&args.Contains("effects")){Model.Set.Glass="medium";Model.Set.Motion="on";}
   if(preview)foreach(var p in Pal.All)if(args.Contains(p.Id)||p.Light&&args.Contains("light"))Look.Choose(Model.Set,p.Id);
   Look.Refresh(Model.Set);Active=Native.GetForegroundWindow();Model.Scan();
   var mons=Native.Monitors();if(preview||Env.Test!="")shift=mons.Max(m=>IsleDock.Width_(m))+4;
   SyncMonitors(mons);
   control=new Control_();control.Register();
   Env.Log((preview?"preview":trial?"trial":"live")+" ready ms="+(int)(DateTime.Now-Process.GetCurrentProcess().StartTime).TotalMilliseconds+" shortcut="+control.Shortcut);
   if(control.Shortcut!=Keys_.Of("exit"))Notice.Show(Keys_.Of("exit")+" is used by another app",control.Shortcut!=""?"Use "+control.Shortcut+" or the right-click menu to exit Isles.":"Use the right-click menu or Restore.cmd to exit Isles.");
   if(!preview){
    try{watcher=Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"IslesGuard.exe"),own+" "+control.Handle.ToInt64()){UseShellExecute=false,CreateNoWindow=true});}
    catch(Exception e){Env.Log("guard could not start "+e.GetType().Name);Previews.Hide_();foreach(var d in Docks)d.Dispose();Docks.Clear();Notice.Block("Isles could not start safely","IslesGuard.exe is missing or blocked. The Windows taskbar was not changed.");return 5;}
   }
   Live=!preview;Sys.Start();Tops.Recover();if(Env.Test!="")Clips.Source=new TestHooks.Clips_();Clips.Apply();
   int ticks=0;var started=DateTime.UtcNow;bool half=false;
   var timer=new System.Windows.Forms.Timer{Interval=250};
   timer.Tick+=(s,a)=>{
    ticks++;
    if(stop.WaitOne(0)){Quit("stop signal");return;}
    if(watcher!=null&&watcher.HasExited){Bars.Restore(Bars.LoadState());Env.Log("guard ended code="+watcher.ExitCode);Quit("guard ended");return;}
    if(resumed&&ticks%4==0){var now=Native.Monitors();if(now.Count>0){resumed=false;monitorSig="";LookDirty=true;Sys.Wake();}}
    if(ticks%4==0){SyncMonitors(Native.Monitors());if(Prefs.Shown("system")||Sheet.Current is SystemSheet)Sys.Tick();if(Sheet.Current!=null)Sheet.Current.Tick();}
    if(peek!=null&&DateTime.UtcNow>peekEnd)EndPeek();
    if(ticks%2==0)SyncFullScreen(FullScreen.Find(Docks.Select(d=>d.Monitor).ToList()));
    if(ticks%4==0||Previews.Current!=null)Model.Scan();
    Pomodoro.Tick();Spaces.Tick();var f=Native.GetForegroundWindow();if(Native.Pid(f)!=own)Active=f;Badges.Seen(Active);if(LookDirty||ticks%20==0)RefreshLook();
    UpdateAll();foreach(var d in Docks)d.HoverTick();Previews.Refresh_(true);
    double up=(DateTime.UtcNow-started).TotalSeconds;
    if(trial&&!half&&up>seconds/2.0){half=true;Env.Log("trial during bars="+Bars.Count()+" docks="+Docks.Count(d=>d.Visible));}
    if(seconds>0&&up>seconds)Quit("time is up");
   };
   timer.Start();Application.Run();Model.CancelSwitch();timer.Dispose();Sheet.CloseAll();Sys.Stop();Clips.Stop();Tops.ReleaseAll();Stats.Save();
   Previews.Hide_();foreach(var d in Docks)d.Dispose();control.Dispose();
   if(watcher!=null){stop.Set();if(!watcher.WaitForExit(6000))Env.Log("guard did not finish in time");if(Bars.HasState)Bars.Restore(Bars.LoadState());}
   if(trial)Env.Log("trial after bars="+Bars.Count());
   Env.Log("closed");return 0;
  }
 }
}
