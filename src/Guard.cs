using System;
using System.Linq;
using System.Threading;

// Geri dönüş komutları. Gözetici döngüsü ayrı programdadır: src/guard/GuardMain.cs
static class Guard {
 // Restore.cmd: yalnız Isles'ın gizlediği kayıtlı çubukları açar.
 // all (Show-All-Taskbars.cmd): kullanıcının bilinçli seçimi, kim gizlemiş olursa olsun hepsini açar.
 public const int NothingRecorded=6;
 public static int Emergency(bool all){
  EventWaitHandle ev;
  if(EventWaitHandle.TryOpenExisting(Env.Name("Stop"),out ev)){
   using(ev){ev.Set();for(int i=0;i<30;i++){Mutex m;if(!Mutex.TryOpenExisting(Env.Name("Main"),out m))break;m.Dispose();Thread.Sleep(100);}}
  }
  bool damaged=Bars.Damaged;var mine=Bars.LoadState();bool ok=Bars.Restore(all?Bars.All():mine);
  Env.Log((all?"show all":"restore")+" ok="+ok+" recorded="+mine.Count+(damaged?" record damaged":"")+" bars="+Bars.Count());
  if(!all&&mine.Count==0&&!Bars.All().Any(Bars.IsWindowVisible)&&!App.OldVersionRunning()){
   Notice.Block("No taskbar was restored",(damaged?"The Isles record is damaged.":"Isles has no record of hiding a taskbar.")+" To show every Windows taskbar, run Show-All-Taskbars.cmd.");
   return NothingRecorded;
  }
  return ok?0:1;
 }
}
