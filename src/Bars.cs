using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

// Shared by the main program and the small guard process. LINQ, WinForms and the Process class are avoided to save memory.
// ISLES_TEST is set only by automated tests: fake bar windows are managed instead of the real Windows taskbar.
static class Bars {
 delegate bool Visit(IntPtr h,IntPtr p);
 [DllImport("user32.dll")] static extern bool EnumWindows(Visit cb,IntPtr p);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassNameW(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h,StringBuilder b,int n);
 [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h,out int pid);
 [DllImport("kernel32.dll")] static extern int GetCurrentProcessId();
 public static readonly string Test=Environment.GetEnvironmentVariable("ISLES_TEST")??"";
 public static string Data=Environment.GetEnvironmentVariable("ISLES_DATA")??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data");
 public static bool ReadOnly=false;
 public static string Name(string s){return "Local\\Isles"+s+Test;}
 public static string FileIn(string n){try{Directory.CreateDirectory(Data);}catch{}return Path.Combine(Data,n);}
 public static void Log(string s){
  for(int i=0;i<3;i++)try{
   string f=FileIn(ReadOnly?"preview.log":"isles.log");
   if(File.Exists(f)&&new FileInfo(f).Length>262144){File.Delete(f+".old");File.Move(f,f+".old");}
   File.AppendAllText(f,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+" ["+GetCurrentProcessId()+"] "+s+Environment.NewLine);return;
  }catch{Thread.Sleep(5);}
 }
 static string Class(IntPtr h){var b=new StringBuilder(128);GetClassNameW(h,b,128);return b.ToString();}
 static int Pid(IntPtr h){int p;GetWindowThreadProcessId(h,out p);return p;}
 public static bool Is(IntPtr h){
  string c=Class(h);
  if(Test!=""){if(!c.StartsWith("WindowsForms10."))return false;var b=new StringBuilder(128);GetWindowTextW(h,b,128);return b.ToString()=="IslesFakeBar"+Test;}
  return c=="Shell_TrayWnd"||c=="Shell_SecondaryTrayWnd";
 }
 public static List<IntPtr> All(){
  var a=new List<IntPtr>();EnumWindows((h,p)=>{if(Is(h)){if(Class(h)=="Shell_TrayWnd")a.Insert(0,h);else a.Add(h);}return true;},IntPtr.Zero);return a;
 }
 public static int Visible(List<IntPtr> a){int n=0;foreach(var h in a)if(IsWindowVisible(h))n++;return n;}
 public static string Count(){var a=All();return Visible(a)+"/"+a.Count;}
 public static void Hide(IntPtr h){ShowWindowAsync(h,0);}
 public static void Show(IntPtr h){ShowWindowAsync(h,8);}

 // Only the taskbars hidden by Isles are recorded. Two copies; the last line shows that the file was written completely.
 static string StateFile{get{return FileIn("taskbars.state");}}
 public static void SaveState(List<IntPtr> bars){
  var l=new List<string>();foreach(var h in bars)l.Add(h.ToInt64()+" "+Pid(h));l.Add("end "+l.Count);
  foreach(var f in new[]{StateFile+".bak",StateFile}){File.WriteAllLines(f+".tmp",l.ToArray());if(File.Exists(f))File.Replace(f+".tmp",f,null);else File.Move(f+".tmp",f);}
 }
 public static bool HasState{get{return File.Exists(StateFile)||File.Exists(StateFile+".bak");}}
 static string[] ReadState(){
  foreach(var f in new[]{StateFile,StateFile+".bak"})try{if(File.Exists(f)){var l=File.ReadAllLines(f);if(l.Length>0&&l[l.Length-1]=="end "+(l.Length-1))return l;}}catch{}
  return null;
 }
 public static bool Damaged{get{return HasState&&ReadState()==null;}}
 public static List<IntPtr> LoadState(){
  var a=new List<IntPtr>();var s=ReadState();if(s==null)return a;
  foreach(var l in s){var p=l.Split(' ');long h;int pid;if(p.Length==2&&long.TryParse(p[0],out h)&&int.TryParse(p[1],out pid)&&Pid(new IntPtr(h))==pid)a.Add(new IntPtr(h));}
  return a;
 }
 public static bool Restore(List<IntPtr> bars){
  for(int i=0;i<8;i++){
   bool all=true;foreach(var h in bars)if(Is(h)&&!IsWindowVisible(h)){all=false;Show(h);}
   if(all){try{File.Delete(StateFile);File.Delete(StateFile+".bak");}catch{}return true;}
   Thread.Sleep(120);
  }
  return false;
 }
}
