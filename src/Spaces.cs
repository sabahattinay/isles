using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Keeps another program's window on top. Only windows pinned by Isles are reverted; all are released on exit.
static class Tops {
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h);
 static readonly Dictionary<IntPtr,int> mine=new Dictionary<IntPtr,int>();
 static string File_{get{return Env.FileIn("ontop.state");}}
 static bool Top(IntPtr h){return (Native.GetWindowLong(h,-20)&8)!=0;}
 static bool Put(IntPtr h,bool top){if(IsHungAppWindow(h))return false;Native.SetWindowPos(h,new IntPtr(top?-1:-2),0,0,0,0,0x13);return Top(h)==top;}
 static void Prune(){foreach(var h in mine.Keys.ToList())if(!Native.IsWindow(h)||Native.Pid(h)!=mine[h])mine.Remove(h);}
 public static bool Has(IntPtr h){int p;return mine.TryGetValue(h,out p)&&Native.Pid(h)==p;}
 public static int Count{get{Prune();return mine.Count;}}
 public static bool Toggle(IntPtr h){
  Prune();if(Has(h)){if(!Put(h,false)&&Native.IsWindow(h))return Fail();mine.Remove(h);Save();return true;}
  if(Top(h)){Notice.Show("This window is already on top","Its own app keeps it on top, so Isles leaves it as it is.");return false;}
  if(!Put(h,true))return Fail();mine[h]=Native.Pid(h);Save();return true;
 }
 static bool Fail(){Notice.Show("Window was not changed","It may be running as administrator or not responding.");return false;}
 public static void ReleaseAll(){foreach(var h in mine.Keys.ToList())if(Has(h))Put(h,false);mine.Clear();Save();}
 static void Save(){if(Env.ReadOnly)return;if(mine.Count>0)Store.Write(File_,String.Join("\r\n",mine.Select(m=>m.Key.ToInt64()+" "+m.Value)));else try{File.Delete(File_);}catch{}}
 // If the previous session crashed, release the windows left on top.
 public static void Recover(){
  if(Env.ReadOnly||!File.Exists(File_))return;
  try{foreach(var l in File.ReadAllLines(File_)){var p=l.Split(' ');long h;int pid;if(p.Length==2&&long.TryParse(p[0],out h)&&int.TryParse(p[1],out pid)&&Native.Pid(new IntPtr(h))==pid)mine[new IntPtr(h)]=pid;}}catch(Exception e){Env.Log("on-top record failed "+e.GetType().Name);}
  ReleaseAll();
 }
}

class SpaceWin{public string Key="",Name="",Path="",Args="",Mon="";public bool Packaged;public int State;public Rectangle Rect;} // Rect is relative to the top left of the screen; State 0 normal, 1 maximized, 2 minimized
class Space{public string Name="";public Dictionary<string,Size> Mons=new Dictionary<string,Size>();public List<SpaceWin> Wins=new List<SpaceWin>();}

// Workspace: which app is where on which display. Window titles and document names are not saved.
static class Spaces {
 [StructLayout(LayoutKind.Sequential)] struct PLACE{public int len,flags,show;public Point min,max;public Native.RECT normal;}
 [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h,ref PLACE p);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out Native.RECT r);
 public static Func<IntPtr,bool> Filter=h=>true; // test windows only, in tests
 public static Func<List<Mon>> Displays=Native.Monitors;
 public const int Max=30;public static List<Space> Items;public static Space Before;
 static string File_{get{return Env.FileIn("workspaces.txt");}}
 const string Head="isles-workspaces 1";
 static string C(string s){return (s??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');}
 public static void Forget(){Items=null;jobs.Clear();Before=null;}
 public static void Load(){
  if(Items!=null)return;Items=new List<Space>();
  try{
   if(!File.Exists(File_))return;var l=File.ReadAllLines(File_,Encoding.UTF8);if(l.Length==0||l[0]!=Head){if(!Env.ReadOnly)File.Copy(File_,File_+".bad",true);return;}Space s=null;
   foreach(var p in l.Skip(1).Select(x=>x.Split('\t'))){int a,b;
    if(p[0]=="space"&&p.Length==2)Items.Add(s=new Space{Name=p[1]});
    else if(p[0]=="display"&&p.Length==4&&s!=null&&int.TryParse(p[2],out a)&&int.TryParse(p[3],out b)&&a>0&&b>0)s.Mons[p[1]]=new Size(a,b);
    else if(p[0]=="window"&&p.Length==12&&s!=null){var n=new int[5];if(Enumerable.Range(0,5).All(i=>int.TryParse(p[7+i],out n[i]))&&n[3]>0&&n[4]>0)s.Wins.Add(new SpaceWin{Key=p[1],Name=p[2],Path=p[3],Args=p[4],Packaged=p[5]=="1",Mon=p[6].Substring(1),State=p[6][0]-'0',Rect=new Rectangle(n[1],n[2],n[3],n[4])});}
   }
  }catch(Exception e){Env.Log("workspaces read failed "+e.GetType().Name);}
 }
 static bool Save(){
  var o=new List<string>{Head};foreach(var s in Items){o.Add("space\t"+C(s.Name));foreach(var m in s.Mons)o.Add("display\t"+C(m.Key)+"\t"+m.Value.Width+"\t"+m.Value.Height);
   foreach(var w in s.Wins)o.Add(String.Join("\t",new[]{"window",C(w.Key),C(w.Name),C(w.Path),C(w.Args),w.Packaged?"1":"0",w.State+C(w.Mon),"0",w.Rect.X.ToString(),w.Rect.Y.ToString(),w.Rect.Width.ToString(),w.Rect.Height.ToString()}));}
  return Env.ReadOnly||Store.Write(File_,String.Join("\r\n",o));
 }
 static string Id(Mon m){return m.Id!=""?m.Id:m.Device;}
 public static Space Capture(string name){
  Model.Scan();var mons=Displays();var s=new Space{Name=name};foreach(var m in mons)s.Mons[Id(m)]=m.Bounds.Size;
  foreach(var i in Model.Items)foreach(var w in i.Wins){
   if(!Filter(w.H)||s.Wins.Count>=100)continue;var m=mons.Find(x=>x.H==Native.MonitorFromWindow(w.H,2))??mons[0];Native.RECT r;var p=new PLACE();p.len=Marshal.SizeOf(p);if(!GetWindowPlacement(w.H,ref p)||!GetWindowRect(w.H,out r))continue;
   int state=Native.IsIconic(w.H)?2:Native.IsZoomed(w.H)?1:0;var q=state==0?Rectangle.FromLTRB(r.L,r.T,r.R,r.B):Rectangle.FromLTRB(p.normal.L,p.normal.T,p.normal.R,p.normal.B);if(q.Width<1||q.Height<1)continue;q.Offset(-m.Bounds.Left,-m.Bounds.Top);
   s.Wins.Add(new SpaceWin{Key=i.Key,Name=i.Name,Path=i.Path,Args=i.Args,Packaged=i.Packaged,Mon=Id(m),State=state,Rect=q});
  }
  return s;
 }
 public static bool Add(Space s){Load();int i=Items.FindIndex(x=>x.Name.Equals(s.Name,StringComparison.OrdinalIgnoreCase));if(i>=0)Items[i]=s;else if(Items.Count>=Max)return false;else Items.Add(s);return Save();}
 public static void Remove(Space s){Items.Remove(s);Save();}
 // If the display is missing or its size changed, scale down and fit inside the work area.
 public static Rectangle Fit(Rectangle rel,Size old,Rectangle work){
  double kx=work.Width/(double)old.Width,ky=work.Height/(double)old.Height;int w=Math.Max(Math.Min(200,work.Width),Math.Min(work.Width,(int)(rel.Width*Math.Min(1,kx)))),h=Math.Max(Math.Min(120,work.Height),Math.Min(work.Height,(int)(rel.Height*Math.Min(1,ky))));
  int x=work.Left+(int)(rel.X*kx),y=work.Top+(int)(rel.Y*ky);return new Rectangle(Math.Max(work.Left,Math.Min(x,work.Right-w)),Math.Max(work.Top,Math.Min(y,work.Bottom-h)),w,h);
 }
 public static Rectangle Target(SpaceWin w,Space s,List<Mon> mons,out bool lost){
  var m=mons.Find(x=>Id(x)==w.Mon);lost=m==null;if(m==null)m=mons.Find(x=>x.Bounds.Contains(0,0))??mons[0];Size old;if(!s.Mons.TryGetValue(w.Mon,out old))old=m.Bounds.Size;
  if(!lost&&old==m.Bounds.Size){var r=w.Rect;r.Offset(m.Bounds.Location);return r;}return Fit(w.Rect,old,m.Work);
 }
 // ---- Restoring: advances step by step from the main timer without blocking the interface. ----
 class Job{public SpaceWin W;public Rectangle To;public IntPtr H;public int Step;public DateTime Due;}
 static readonly List<Job> jobs=new List<Job>();static HashSet<IntPtr> used=new HashSet<IntPtr>();static int placed,refused,fewer;static HashSet<string> absent=new HashSet<string>(),late=new HashSet<string>(),gone=new HashSet<string>();static bool quiet;
 public static bool Busy{get{return jobs.Count>0;}}public static string Report="";
 public static void Restore(Space s,bool open){
  if(Busy)return;var now=Capture("Previous layout");if(open)Before=now;jobs.Clear();used.Clear();placed=refused=fewer=0;absent.Clear();late.Clear();gone.Clear();quiet=!open;var mons=Displays();var launched=new HashSet<string>();
  foreach(var w in s.Wins){
   bool lost;var j=new Job{W=w,To=Target(w,s,mons,out lost)};if(lost)gone.Add(w.Mon);var it=Model.Items.Find(i=>i.Key==w.Key);var free=it==null?null:it.Wins.Find(x=>Filter(x.H)&&!used.Contains(x.H));
   if(free!=null){j.H=free.H;used.Add(free.H);jobs.Add(j);continue;}
   if(!open){fewer++;continue;}
   if(it!=null&&it.Wins.Any(x=>Filter(x.H))&&!launched.Contains(w.Key)){fewer++;continue;}
   if(launched.Add(w.Key)){string why;if(!Model.TryLaunch(new AppItem{Key=w.Key,Name=w.Name,Path=w.Path,Args=w.Args,Packaged=w.Packaged},out why)){absent.Add(w.Name);continue;}}
   else if(absent.Contains(w.Name))continue;
   j.Due=DateTime.UtcNow.AddSeconds(20);jobs.Add(j);
  }
  if(jobs.Count==0)Finish();else Tick();
 }
 static void Place(Job j){
  var h=j.H;if(Native.IsIconic(h)||Native.IsZoomed(h))Native.ShowWindowAsync(h,4);
  Native.SetWindowPos(h,IntPtr.Zero,j.To.X,j.To.Y,j.To.Width,j.To.Height,0x4014);if(j.Step>0){if(j.W.State==1)Native.ShowWindowAsync(h,3);else if(j.W.State==2)Native.ShowWindowAsync(h,7);}
 }
 static bool Done(Job j){
  if(j.W.State==1)return Native.IsZoomed(j.H);if(j.W.State==2)return Native.IsIconic(j.H);Native.RECT r;return GetWindowRect(j.H,out r)&&Math.Abs(r.L-j.To.X)<=2&&Math.Abs(r.T-j.To.Y)<=2&&!Native.IsIconic(j.H)&&!Native.IsZoomed(j.H);
 }
 public static void Tick(){
  if(jobs.Count==0)return;var now=DateTime.UtcNow;
  foreach(var j in jobs.ToList()){
   if(j.H==IntPtr.Zero){
    var it=Model.Items.Find(i=>i.Key==j.W.Key);var w=it==null?null:it.Wins.Find(x=>Filter(x.H)&&!used.Contains(x.H));
    if(w!=null){j.H=w.H;used.Add(w.H);j.Due=now.AddMilliseconds(500);}else if(now>j.Due){late.Add(j.W.Name);jobs.Remove(j);}
    continue;
   }
   if(now<j.Due)continue;
   // A window moving to a display with a different scale may resize itself, so it is placed twice.
   if(j.Step<2){Place(j);j.Step++;j.Due=now.AddMilliseconds(350);continue;}
   if(Done(j))placed++;else refused++;jobs.Remove(j);
  }
  if(jobs.Count==0)Finish();
 }
 static void Finish(){
  var t=new List<string>{placed+(placed==1?" window placed.":" windows placed.")};
  if(absent.Count>0)t.Add("Not found: "+String.Join(", ",absent)+".");if(late.Count>0)t.Add("Did not open a window in time: "+String.Join(", ",late)+".");
  if(fewer>0)t.Add(fewer+" saved window"+(fewer==1?" is":"s are")+" not open now.");if(refused>0)t.Add(refused+" could not be moved.");if(gone.Count>0)t.Add(gone.Count+(gone.Count==1?" display is":" displays are")+" missing; those windows went to the main display.");
  Report=String.Join(" ",t);Env.Log("workspace placed="+placed+" missing="+absent.Count+" late="+late.Count+" refused="+refused+" displays missing="+gone.Count);Notice.Show(quiet?"Previous layout restored":"Workspace restored",Report);
 }
}

class SpacesSheet:Sheet {
 const int WD=388;readonly Rows list;readonly TextBox name;readonly Btn undo,go,del;
 public SpacesSheet(IsleDock d):base(d,"Workspaces",WD,Glyph.Spaces){
  Spaces.Load();Y=P(Look.Design=="midnight"?12:0);list=Add(new Rows(P(56)){K=K,Font=Body,AccessibleName="Saved workspaces",Name_=i=>Spaces.Items[i].Name,Empty="No workspaces yet. Arrange your windows, then save them below."},12,WD-24-8,56*4,10);list.Scroll.K=K;Put(list.Scroll,WD-18,0,7,56*4-8).Top=list.Top+P(4);
  list.Paint_=(g,r,i)=>{var s=Spaces.Items[i];int x=r.Left+P(48);Ui.Icon(g,Glyph.Spaces,Glyphs,i==list.SelectedIndex?Look.Accent:Look.Sub,new RectangleF(r.Left+P(8),r.Top,P(32),r.Height));list.Line(g,s.Name,new Rectangle(x,r.Top+P(8),r.Right-x-P(8),P(20)),Look.Text,Bold);list.Line(g,s.Wins.Count+(s.Wins.Count==1?" window · ":" windows · ")+s.Wins.Select(w=>w.Key).Distinct().Count()+" apps · "+s.Mons.Count+(s.Mons.Count==1?" display":" displays"),new Rectangle(x,r.Top+P(29),r.Right-x-P(8),P(18)),Look.Sub,Small);};
  list.SelectedIndexChanged+=(s,e)=>{if(Sel!=null)name.Text=Sel.Name;};list.DoubleClick+=(s,e)=>Go();list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter)Go();};
  go=Make(Shape.Main,Glyph.Window,"Restore",Go);undo=Flat("Undo restore",()=>{var b=Spaces.Before;Close();if(b!=null){Spaces.Before=null;Spaces.Restore(b,false);}});del=Confirm("Delete","Delete it?",()=>{if(Sel!=null)Spaces.Remove(Sel);Fill();},Glyph.Delete);Row(go,undo,del);
  Y+=P(4);Section("Save the current windows");var f=Put(new Field(K,Body,"",Glyphs,"Workspace name"),Pad,0,WD-2*Pad-100,38);f.Top=Y;name=f.Box;name.MaxLength=40;name.AccessibleName="Workspace name";
  var save=Flat("Save",()=>{string n=name.Text.Trim();if(n=="")n="Workspace "+(Spaces.Items.Count+1);if(!Spaces.Add(Spaces.Capture(n)))Notice.Show("Workspace was not saved",Spaces.Items.Count>=Spaces.Max?"Delete one of the "+Spaces.Max+" workspaces first.":"The data folder could not be written.");Fill();},Glyph.Save);Put(save,WD-Pad-92,0,92,38).Top=Y;Y+=P(46);
  Line("Same name overwrites. Window titles stay private.",true);if(Env.ReadOnly)Line("Preview: workspaces are not saved to disk.",true);Fill();Finish();
 }
 Space Sel{get{int i=list.SelectedIndex;return i>=0&&i<Spaces.Items.Count?Spaces.Items[i]:null;}}
 void Go(){var s=Sel;if(s==null)return;Close();Spaces.Restore(s,true);}
 void Fill(){list.Fill(Spaces.Items.Count,list.SelectedIndex);undo.Enabled=Spaces.Before!=null;go.Enabled=del.Enabled=Sel!=null;}
 public override object Keep(){return new object[]{name.Text,list.SelectedIndex};}public override void Restore(object o){var a=o as object[];if(a==null)return;if((int)a[1]>=0&&(int)a[1]<list.Items.Count)list.SelectedIndex=(int)a[1];name.Text=(string)a[0];}
}
