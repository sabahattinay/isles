using System;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;

static partial class Tests {
 [System.Runtime.InteropServices.DllImport("psapi.dll")]
 static extern bool GetProcessMemoryInfo(IntPtr h,[System.Runtime.InteropServices.Out] long[] counters,int size);
 static void ClipCost(){
  ClearModel();ClearOpt();Look.Choose(Model.Set,"paper");Look.Refresh(Model.Set);var d=OneDock();
  Model.Merge(new[]{Fake("One",1,d.Monitor.H),Fake("Two",2,d.Monitor.H),Fake("Many",12,d.Monitor.H)});
  d.UpdateDock();var src=new FakeClips();Clips.Stop();Clips.Source=src;
  using(var b=d.Draw())b.Save(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Self),"counts93.png"));
  using(var badge=new Bitmap(60,48))using(var g=Graphics.FromImage(badge)){
   Ui.Smooth(g);IsleDock.DrawWindowCount(g,2,new PointF(24,24));
   Ok("C93","round count, clear corners and notification area",badge.GetPixel(5,28).A==0&&badge.GetPixel(9,35).A>0&&badge.GetPixel(36,12).A==0);
  }
  var proc=Process.GetCurrentProcess();
  var info=new long[10];var handle=proc.Handle;
  Func<long> mem=()=>{if(!GetProcessMemoryInfo(handle,info,80))throw new InvalidOperationException();return info[9];};
  using(var warm=new System.Windows.Forms.Timer{Interval=15}){warm.Tick+=(a,b)=>mem();warm.Start();Pump(750);}GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
  long baseMem=mem();double mb=1048576.0;
  Action<string,Action> measure=(label,work)=>{
   long peak=mem();var cpu=proc.TotalProcessorTime;var watch=Stopwatch.StartNew();
   using(var sample=new System.Windows.Forms.Timer{Interval=15}){
    sample.Tick+=(a,b)=>peak=Math.Max(peak,mem());sample.Start();work();sample.Stop();
   }
   double pct=100*(proc.TotalProcessorTime-cpu).TotalMilliseconds/(watch.Elapsed.TotalMilliseconds*Environment.ProcessorCount);
   long end=mem();peak=Math.Max(peak,end);
   Console.WriteLine("C93 {0} private={1:F2} delta={2:F2} peakDelta={3:F2} cpu={4:F3}% ms={5} stored={6:F2} count={7} reads={8}",label,end/mb,(end-baseMem)/mb,(peak-baseMem)/mb,pct,watch.ElapsedMilliseconds,Clips.Items.Sum(c=>c.Bytes)/mb,Clips.Items.Count,src.Reads);
  };
  measure("off",()=>Pump(3500));Clips.Enable(true);
  measure("enabled",()=>Pump(3500));
  measure("50texts",()=>{for(int j=0;j<50;j++){src.Text=new string('x',2000)+j;Clips.Take();}Pump(500);});
  src.Text=null;int seq=0;
  src.Img=()=>{
   var b=new Bitmap(1920,1080);var r=new Random(++seq);
   using(var g=Graphics.FromImage(b)){
    g.Clear(Color.White);
    for(int j=0;j<1200;j++)using(var ink=new SolidBrush(Color.FromArgb(r.Next(0xffffff)|unchecked((int)0xff000000))))g.FillRectangle(ink,r.Next(1900),r.Next(1070),r.Next(120),r.Next(35));
   }return b;
  };
  measure("10screens",()=>{for(int j=0;j<10;j++){Clips.Take();Pump(400);}Pump(800);});
  Ok("C93","ten screenshots kept",Clips.Items.Count(x=>x.Png!=null)==10);
  measure("idleAfter",()=>Pump(3500));
  Clips.Stop();src.Img=null;Clips.Enable(true);
  measure("largeTexts",()=>{for(int j=0;j<50;j++){src.Text=new string((char)(100+j),199999);Clips.Take();}Pump(500);});
  GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();
  Console.WriteLine("C93 liveManaged={0:F2} MB",GC.GetTotalMemory(false)/mb);
  Ok("C93","long text is stored once",Clips.Items.All(c=>Object.ReferenceEquals(c.Id,c.Text))&&Clips.Items.Sum(c=>c.Bytes)<=Clips.MaxBytes);
  int count=Clips.Items.Count;
  Clips.Add(new Clip{Png=new byte[Clips.MaxBytes+1],Thumb=new Bitmap(1,1),Id="oversize"});
  Ok("C93","oversized entry cannot evict existing history",Clips.Items.Count==count&&Clips.Skipped!="");
  Clips.Stop();Clips.Enable(false);Clips.Source=new RealClipboard();ClearOpt();
 }
}
