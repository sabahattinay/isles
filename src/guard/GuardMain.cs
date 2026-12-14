using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

[assembly:AssemblyTitle("Isles guard")]
[assembly:AssemblyProduct("Isles")]

// Çubuk gizliyken ana programı izler; kapanma, kilitlenme ya da durdurma işaretinde çubukları geri getirir.
// Ayrı ve 32 bit: bellek için. Ana programın dosyası bozulsa bile çalışır.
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
  // Kısa süreli gösterme: sistem tepsisi simgelerine ulaşmak için. Ana program kapatır; en çok 30 sn sürer.
  var peek=new EventWaitHandle(false,EventResetMode.ManualReset,Bars.Name("Peek"));
  EventWaitHandle legacy=null;
  // Eski sürümün Restore.cmd dosyası çalıştırılırsa Isles da bırakır.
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
      // Önce kayıt, sonra gizleme: arada çökme olursa Restore neyi geri getireceğini bilir.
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
