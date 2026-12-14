using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

[assembly:AssemblyTitle("Isles guard")]
[assembly:AssemblyProduct("Isles")]

// Watches the main program while the taskbar is hidden; restores the taskbars on exit, hang or a stop signal.
// Separate and 32-bit to save memory. Works even if the main program's file is damaged.
static class GuardMain {
 const int NoBars=2;
 [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern int WaitForSingleObject(IntPtr h,int ms);
 [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h,uint msg,IntPtr w,IntPtr l,uint f,uint t,out IntPtr r);
 static int Main(string[] a){
  int id;long hwnd;if(a.Length!=2||!int.TryParse(a[0],out id)||!long.TryParse(a[1],out hwnd))return 1;
  var parent=OpenProcess(0x100000,false,id);if(parent==IntPtr.Zero)return 1;
  var window=new IntPtr(hwnd);
  var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Bars.Name("Stop"));
  // Temporary show: for reaching system tray icons. The main program ends it; lasts 30 s at most.
  var peek=new EventWaitHandle(false,EventResetMode.ManualReset,Bars.Name("Peek"));
  EventWaitHandle legacy=null;
  // If the old version's Restore.cmd is run, Isles lets go as well.
  if(Bars.Test=="")legacy=new EventWaitHandle(false,EventResetMode.ManualReset,"Local\\AdalarTrialStop");
  var mine=Bars.LoadState();
  try{
   for(int i=0;Bars.All().Count==0;i++){if(i>100||stop.WaitOne(0)||WaitForSingleObject(parent,200)==0)return NoBars;}
   Bars.Log("guard ready bars="+Bars.Count());
   var fights=new Queue<int>();int bad=0,tick=0,peeking=0;
   while(true){
    if(stop.WaitOne(0)||(legacy!=null&&legacy.WaitOne(0))){Bars.Log("guard stop signal");break;}
    if(WaitForSingleObject(parent,0)==0){Bars.Log("guard parent exited");break;}
    if(tick%3==0){IntPtr r;bad=SendMessageTimeoutW(window,0,IntPtr.Zero,IntPtr.Zero,2,2000,out r)!=IntPtr.Zero?0:bad+1;if(bad>=2){Bars.Log("guard parent not responding");break;}}
    if(peek.WaitOne(0)){
     if(peeking==0){Bars.Log("guard peek");foreach(var h in mine)if(Bars.Is(h))Bars.Show(h);}
     if(++peeking>100){peek.Reset();}
    }else{
     peeking=0;var add=false;int shown=0;var alive=new List<IntPtr>();foreach(var h in mine)if(Bars.Is(h))alive.Add(h);
     var now=new List<IntPtr>();foreach(var h in Bars.All())if(Bars.IsWindowVisible(h)){now.Add(h);if(!alive.Contains(h)){alive.Add(h);add=true;}}
     if(now.Count>0){
      // Record first, then hide: if a crash happens in between, Restore knows what to bring back.
      if(add||alive.Count!=mine.Count||!Bars.HasState){mine=alive;Bars.SaveState(mine);Bars.Log("guard hiding bars="+mine.Count);}
      foreach(var h in now){Bars.Hide(h);shown++;fights.Enqueue(Environment.TickCount);}
      while(fights.Count>0&&unchecked(Environment.TickCount-fights.Peek())>10000)fights.Dequeue();
      if(fights.Count>40){Bars.Log("guard gave up: Windows keeps showing its taskbar");break;}
     }
    }
    tick++;if(WaitForSingleObject(parent,300)==0)break;
   }
   return 0;
  }catch(Exception e){Bars.Log("guard error "+e.GetType().Name);return 1;}
  finally{bool ok=Bars.Restore(mine);Bars.Log("guard restored ok="+ok+" bars="+Bars.Count());}
 }
}
