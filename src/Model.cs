using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;

class Win{public IntPtr H,Mon;public string Title="";public bool Iconic;}
class AppItem{
 public string Key="",Name="",Path="",Args="";public bool Packaged,Pinned;public Bitmap Icon;public List<Win> Wins=new List<Win>();
 public string ShellPath{get{return Packaged?"shell:AppsFolder\\"+Path:Path;}}
}

// Open windows and pins, grouped by app and ordered.
static class Model {
 public static Settings Set=new Settings();
 public static List<AppItem> Items=new List<AppItem>();
 static string File_{get{return Env.FileIn("settings.txt");}}
 static readonly int own=Process.GetCurrentProcess().Id;
 class Ident{public int Pid;public string Key,Name,Path,Args;public bool Packaged;}
 static Dictionary<IntPtr,Ident> idents=new Dictionary<IntPtr,Ident>();

 public static void Load(){Set=Settings.Load(File_);}
 public static void Save(){Set.Save(File_);}

 static Ident Identify(IntPtr h,int pid){
  string proc,path=Native.ProcessPath(pid,out proc);var p=Native.AppProps(h);string exe=path==""?"":System.IO.Path.GetFileName(path);
  var r=new Ident{Pid=pid,Path=path,Args="",Name=""};
  // The Radar main window carries the Python icon. The Windows registration gives the right icon and launch target.
  if(exe.Equals("pythonw.exe",StringComparison.OrdinalIgnoreCase)&&Native.Title(h)=="Radar"
     &&Native.ShellName(@"shell:AppsFolder\id3-preflight")=="Radar"){
   r.Key="app:id3-preflight";r.Name="Radar";r.Packaged=true;r.Path="id3-preflight";return r;
  }
  bool host=exe.Equals("ApplicationFrameHost.exe",StringComparison.OrdinalIgnoreCase);
  // Child processes started by a packaged app also carry the package identity; count only those in the package folder.
  if(host&&p[0]!=""){r.Packaged=true;r.Path=p[0];}
  else if(proc!=""&&path.IndexOf("\\WindowsApps\\",StringComparison.OrdinalIgnoreCase)>=0){r.Packaged=true;r.Path=proc;}
  if(r.Packaged){r.Key="app:"+r.Path.ToLowerInvariant();r.Name=Native.ShellName("shell:AppsFolder\\"+r.Path);}
  else{
   string exePath,args;
   if(p[1]!=""&&SplitCommand(p[1],out exePath,out args)){r.Path=exePath;r.Args=args;r.Name=p[2].StartsWith("@")?"":p[2];}
   r.Key=p[0]!=""?"id:"+p[0].ToLowerInvariant():path!=""?"exe:"+path.ToLowerInvariant():"pid:"+pid;
   if(r.Name=="")try{r.Name=(FileVersionInfo.GetVersionInfo(path).FileDescription??"").Trim();}catch{}
  }
  if(r.Name=="")r.Name=exe==""?"App":System.IO.Path.GetFileNameWithoutExtension(exe);
  return r;
 }
 public static bool SplitCommand(string c,out string exe,out string args){
  exe=args="";c=Environment.ExpandEnvironmentVariables(c.Trim());
  if(c.StartsWith("\"")){int e=c.IndexOf('"',1);if(e<0)return false;exe=c.Substring(1,e-1);args=c.Substring(e+1).Trim();}
  else{int e=c.IndexOf(".exe",StringComparison.OrdinalIgnoreCase);if(e<0)return false;exe=c.Substring(0,e+4);args=c.Substring(e+4).Trim();}
  return exe!="";
 }
 static bool Listed(IntPtr h,int pid){
  if(pid==own||!Native.IsWindowVisible(h))return false;
  int ex=Native.GetWindowLong(h,-20);
  if((ex&0x80)!=0||(Native.GetWindow(h,4)!=IntPtr.Zero&&(ex&0x40000)==0))return false;
  return Native.Class(h)!="Progman"&&!Native.Cloaked(h);
 }
 public static void Scan(){
  if(TestHooks.Demo){Merge(TestHooks.Windows());return;}
  var wins=new List<KeyValuePair<Ident,Win>>();var seen=new HashSet<IntPtr>();
  Native.EnumWindows((h,x)=>{
   int pid=Native.Pid(h);if(!Listed(h,pid))return true;
   string t=Native.Title(h);if(t=="")return true;
   Ident id;if(!idents.TryGetValue(h,out id)||id.Pid!=pid)idents[h]=id=Identify(h,pid);
   seen.Add(h);wins.Add(new KeyValuePair<Ident,Win>(id,new Win{H=h,Title=t,Iconic=Native.IsIconic(h),Mon=Native.MonitorFromWindow(h,2)}));return true;
  },IntPtr.Zero);
  foreach(var h in idents.Keys.Where(k=>!seen.Contains(k)).ToList())idents.Remove(h);
  Badges.Forget(h=>!seen.Contains(h));
  // Identities are sorted by window handle so that a window coming to the front does not move within the icon.
  Merge(wins.OrderBy(w=>w.Value.H.ToInt64()).Select(w=>new AppItem{Key=w.Key.Key,Name=w.Key.Name,Path=w.Key.Path,Args=w.Key.Args,Packaged=w.Key.Packaged,Wins=new List<Win>{w.Value}}));
 }
 public static void Merge(IEnumerable<AppItem> windows){
  var next=new Dictionary<string,AppItem>();var old=Items.ToDictionary(i=>i.Key);
  foreach(var p in Set.Pins)next[p.Key]=new AppItem{Key=p.Key,Name=p.Name,Path=p.Path,Args=p.Args,Packaged=p.Packaged,Pinned=true};
  foreach(var w in windows){AppItem i;if(next.TryGetValue(w.Key,out i))i.Wins.AddRange(w.Wins);else next[w.Key]=w;}
  foreach(var i in next.Values){AppItem o;if(old.TryGetValue(i.Key,out o)){i.Icon=o.Icon;old.Remove(i.Key);}else i.Icon=MakeIcon(i);}
  foreach(var o in old.Values)if(o.Icon!=null)o.Icon.Dispose();
  var fresh=next.Keys.Where(k=>!Set.Order.Contains(k)).ToList();
  if(fresh.Count>0){Set.Order.AddRange(fresh);Set.Prune(next.Keys);Save();}
  var rank=new Dictionary<string,int>();for(int n=0;n<Set.Order.Count;n++)rank[Set.Order[n]]=n;
  Items=next.Values.OrderBy(i=>rank.ContainsKey(i.Key)?rank[i.Key]:int.MaxValue).ToList();
 }
 static Bitmap MakeIcon(AppItem i){
  Bitmap b=null;
  if(!i.Packaged&&i.Wins.Count>0)b=Native.WindowIcon(i.Wins[0].H);
  if(b==null&&i.Path!="")b=Native.ShellIcon(i.ShellPath);
  return b??SystemIcons.Application.ToBitmap();
 }
 public static List<AppItem> For(IntPtr mon){
  if(!Set.MonitorOnly)return Items;
  return Items.Where(i=>i.Pinned||i.Wins.Any(w=>w.Mon==mon)).ToList();
 }
 public static List<Win> Windows(AppItem i,IntPtr mon){return Set.MonitorOnly?i.Wins.Where(w=>w.Mon==mon).ToList():i.Wins;}

 public static void TogglePin(AppItem i){
  if(Set.Pins.RemoveAll(p=>p.Key==i.Key)==0&&i.Path!="")Set.Pins.Add(new Pin{Key=i.Key,Name=i.Name,Path=i.Path,Args=i.Args,Packaged=i.Packaged});
  Save();Scan();
 }
 // Puts the dragged icon in the target's place; the ones in between shift.
 public static void Move(string key,string target){
  int from=Set.Order.IndexOf(key),to=Set.Order.IndexOf(target);if(from<0||to<0||from==to)return;
  Set.Order.RemoveAt(from);Set.Order.Insert(to,key);Save();
  Items=Items.OrderBy(i=>Set.Order.IndexOf(i.Key)).ToList();
 }
 public static bool Launch(AppItem i){string why;if(TryLaunch(i,out why))return true;Notice.Show(i.Name+" could not be opened",why);return false;}
 public static bool TryLaunch(AppItem i,out string why){
  why="";
  try{
   bool there=i.Packaged?Native.ShellExists(i.ShellPath):File.Exists(i.Path);
   if(!there){why="The app was moved or uninstalled. Right-click its icon to unpin it."+(i.Packaged?"":"\n"+i.Path);return false;}
   var s=i.Packaged?new ProcessStartInfo("explorer.exe",i.ShellPath):new ProcessStartInfo(i.Path,i.Args){WorkingDirectory=System.IO.Path.GetDirectoryName(i.Path)};
   s.UseShellExecute=true;using(Process.Start(s)){}
   return true;
  }catch(Exception e){Env.Log("launch failed "+e.GetType().Name);why=e.Message;return false;}
 }
 // A second click can arrive before Windows has finished minimizing.
 // Test windows are opened without activation. The window manager is still
 // responsible for real minimize and restore operations in those tests.
 internal static Func<IntPtr> Foreground=Native.GetForegroundWindow;
 internal static Func<IntPtr,bool> RequestFocus=Native.SetForegroundWindow;
 static IntPtr minimizing;
 static readonly Stopwatch sinceMinimize=new Stopwatch();
 static System.Windows.Forms.Timer pending;
 static void CancelFocus(){
  if(pending==null)return;
  pending.Stop();pending.Dispose();pending=null;
 }
 internal static void CancelSwitch(){CancelFocus();minimizing=IntPtr.Zero;}
 public static void Activate(IntPtr h,bool toggle){
  CancelFocus();
  if(!Native.IsWindow(h))return;
  bool inFlight=minimizing==h&&sinceMinimize.ElapsedMilliseconds<450;
  minimizing=IntPtr.Zero;
  bool down=Native.IsIconic(h);
  if(toggle&&!down&&!inFlight&&Foreground()==h){
   if(Native.ShowWindowAsync(h,6)){minimizing=h;sinceMinimize.Restart();}
   return;
  }
  if(!down&&!inFlight){
   RequestFocus(h);App.SyncActive();return;
  }
  // Queue restore behind the outstanding minimize, without blocking the dock.
  int pid=Native.Pid(h),input=Native.LastInput();
  Native.ShowWindowAsync(h,9);
  RequestFocus(h);
  var elapsed=Stopwatch.StartNew();
  pending=new System.Windows.Forms.Timer{Interval=25};
  pending.Tick+=(s,e)=>{
   if(elapsed.ElapsedMilliseconds>420||Native.Pid(h)!=pid){CancelFocus();return;}
   if(Native.IsIconic(h))return;
   if(Foreground()!=h&&input!=0&&Native.LastInput()==input)RequestFocus(h);
   App.SyncActive();CancelFocus();
  };
  pending.Start();
 }
 public static void Close(IntPtr h){Native.PostMessageW(h,0x10,IntPtr.Zero,IntPtr.Zero);}
}

// Does the topmost real window on the monitor cover the whole screen?
static class FullScreen {
 static readonly string[] shell={"Progman","WorkerW","Windows.UI.Core.CoreWindow","XamlExplorerHostIslandWindow","MultitaskingViewFrame","ForegroundStaging","Shell_TrayWnd","Shell_SecondaryTrayWnd"};
 static readonly int own=Process.GetCurrentProcess().Id;
 public static bool Covers(Rectangle frame,Rectangle monitor,bool zoomed,bool caption){return frame.Contains(monitor)&&!(zoomed&&caption);}
 public static HashSet<IntPtr> Find(List<Mon> mons){
  var full=new HashSet<IntPtr>();var done=new HashSet<IntPtr>();
  Native.EnumWindows((h,p)=>{
   if(!Native.IsWindowVisible(h)||Native.IsIconic(h))return true;
   int ex=Native.GetWindowLong(h,-20);
   // Tool windows and click-through overlays (such as a graphics card overlay) do not count.
   if((ex&(0x80|0x20|0x08000000))!=0||Native.Pid(h)==own||Native.Cloaked(h)||shell.Contains(Native.Class(h)))return true;
   var f=Native.Frame(h);if(f.Width<2||f.Height<2)return true;
   var m=Native.MonitorFromWindow(h,0);if(m==IntPtr.Zero||!done.Add(m))return done.Count<mons.Count;
   var mon=mons.Find(x=>x.H==m);
   if(mon!=null&&Covers(f,mon.Bounds,Native.IsZoomed(h),(Native.GetWindowLong(h,-16)&0xC00000)==0xC00000))full.Add(m);
   return done.Count<mons.Count;
  },IntPtr.Zero);
  return full;
 }
}
