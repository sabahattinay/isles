using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The mouse position is read in one place; tests replace it without touching the real mouse.
static class Pointer {
 public static Func<Point> Pos=()=>Cursor.Position;
 public static Func<Point,IntPtr> Over=Native.WindowFromPoint;
}
enum Edge{Right,Left,Top,Bottom}

// The three islands on one edge of a monitor. Layout is computed on a single axis along the edge, based on a thickness of 48 units and scaled by S.
class IsleDock:Form {
 const int W=48,Step=44;
 class Slot{public string Key;public AppItem Item;public Bitmap Src,Rest;public float Size,Grow,Focus;public bool Gone;public int Tone;public void Free(){if(Src!=null)Src.Dispose();if(Rest!=null)Rest.Dispose();Src=Rest=null;}}
 class Cell{public string Id;public float At,Len;public Slot Slot;}
 class Isle{public string Kind;public float At,Len;public List<Cell> Cells=new List<Cell>();public Rectangle Last;public string Stamp="";}
 public readonly Mon Monitor;public readonly Edge Side;public readonly float S;
 readonly bool V;readonly float L;readonly int icon;readonly float corner;
 int offset,pressAt;string press,dragTo,hoverKey,hoverDone="";bool dragging,filled;DateTime hoverSince;float fade=1;
 List<AppItem> view=new List<AppItem>();List<Slot> slots=new List<Slot>();int capacity;Isle[] isles;
 Surface surface;Pacer pacer;Pane[] panes;Stopwatch clock=new Stopwatch();
 public static Action<IsleDock,double> OnFrame=null; // measurement only
 readonly Tip tip;
 static readonly StringFormat center=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap};
 static readonly Font f14=F(Faces.Strong,14),f13=F(Faces.Strong,13),f12=F(Faces.Body,12),icons=F(Faces.Icon,13),icons16=F(Faces.Icon,19),toolFont=F(Faces.Icon,22),fBadge=new Font("Segoe UI",9.5f,FontStyle.Bold,GraphicsUnit.Pixel);
 static Font F(string n,float s){return Faces.Make(n,s,FontStyle.Regular,GraphicsUnit.Pixel);}
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08080088;return cp;}}

 readonly Rectangle intended; public IsleDock(Mon m,int shift){
  Monitor=m;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;Cursor=Cursors.Hand;
  Side=Prefs.Side(m);V=Side==Edge.Right||Side==Edge.Left;int w=Width_(m);S=w/(float)W;tip=new Tip(S,true){InitialDelay=120};var r=m.Bounds;
  Bounds=intended=Side==Edge.Right?new Rectangle(r.Right-w-shift,r.Top,w,r.Height):Side==Edge.Left?new Rectangle(r.Left+shift,r.Top,w,r.Height):Side==Edge.Top?new Rectangle(r.Left,r.Top+shift,r.Width,w):new Rectangle(r.Left,r.Bottom-w-shift,r.Width,w);
  L=(V?r.Height:r.Width)/S;icon=Prefs.IconSize;corner=Prefs.Corner;isles=Prefs.Order.Select(k=>new Isle{Kind=k}).ToArray();
  AllowDrop=Modules.Tools;
  previewDelay.Tick+=(sender,args)=>{previewDelay.Stop();HoverTick();};
 }
 // Match the reserved space on the right if there is any; otherwise use 48 px at the display scale. The user's size preference is applied after that.
 public static int Width_(Mon m){int gap=Prefs.Side(m)==Edge.Right?m.Bounds.Right-m.Work.Right:0;int b=Math.Max(46,Math.Min(144,gap>=40&&gap<=160?gap:48*m.Dpi/96));int requested=Math.Max(32,Math.Min(200,b*Prefs.Size(m)/100));
  bool vertical=Prefs.Side(m)==Edge.Right||Prefs.Side(m)==Edge.Left;
  int span=vertical?m.Bounds.Height:m.Bounds.Width;
  // In tight spaces, leave room for every tool and at least one app.
  return Modules.Tools&&Prefs.Shown("focus")?Math.Min(requested,Math.Max(32,span*48/552)):requested;}
 public static GraphicsPath Round(RectangleF r,float d){d=Math.Max(1,Math.Min(d,Math.Min(r.Width,r.Height)));var p=new GraphicsPath();p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}

 // ---- Layout ----
 PointF C(float main,float cross){return V?new PointF(cross,main):new PointF(main,cross);}
 RectangleF R(float main,float cross,float lenMain,float lenCross){return V?new RectangleF(cross,main,lenCross,lenMain):new RectangleF(main,cross,lenMain,lenCross);}
 int Main(int x,int y){return V?y:x;}
 int Origin{get{return V?Top:Left;}}
 IEnumerable<Slot> Live{get{return slots.Where(s=>!s.Gone);}}
 public int ShownCount{get{return Live.Count();}}
 public int Total{get{return view.Count;}}
 public bool Animating{get{return pacer!=null&&pacer.Running;}}
 public bool PacerStarted{get{return pacer!=null&&pacer.Started;}}
 public bool Vblank{get{return pacer!=null&&pacer.Vblank;}}
 public float Grow(string key){var s=slots.Find(x=>x.Key==key);return s==null?0:s.Grow;}
 public float SlotSize(string key){var s=slots.Find(x=>x.Key==key);return s==null?0:s.Size;}
 static List<string> Indicators(){return Modules.Indicators;}
 static readonly string[] shortcuts={"#capture","#clips","#shelf","#search"};
 int ToolStep{get{return L<620?28:L<690?36:44;}}
 int ToolCount{get{return !Modules.Tools?0:Math.Max(0,Math.Min(4,(int)((L-100-(V?78:96)-LenOf("system",true))/ToolStep)));}}
 float ToolSpan{get{return ToolCount==0?0:ToolCount*ToolStep+8;}}
 float LenOf(string kind,bool target){
  if(!Prefs.Shown(kind))return 0;
  if(kind=="focus")return (V?78:96)+ToolSpan;
  if(kind=="system"){int n=Indicators().Count;return (n>0?n*26+6:0)+(V?61:58);}
  float c=1;foreach(var s in slots)c+=target?(s.Gone?0:1):s.Size;return c*Step+12;
 }
 float[] Ats(float[] len,bool rest){
  if(Side==Edge.Right){
   // Center the visible islands together, leaving no gap for hidden groups.
   const float gap=10;
   float span=0;
   foreach(float length in len)if(length>0)span+=length+(span>0?gap:0);
   float pos=Math.Max(0,(L-span)/2);
   if(rest)pos=(float)Math.Floor(pos);
   var positions=new float[len.Length];
   for(int i=0;i<len.Length;i++){
    positions[i]=pos;
    if(len[i]>0)pos+=len[i]+gap;
   }
   return positions;
  }
  if(isles[0].Kind=="focus"&&isles[1].Kind=="apps"){
   float gap=len[0]>0&&len[1]>0?10:0, block=len[0]+gap+len[1], foot=L-8-len[2];
   float top=Math.Max(8,Math.Min((L-block)/2,foot-(len[2]>0?10:0)-block));
   if(rest)top=(float)Math.Floor(top);
   return new[]{top,top+len[0]+gap,(float)Math.Floor(foot)};
  }
  float lo=8+(len[0]>0?len[0]+10:0),hi=L-8-(len[2]>0?len[2]+10:0)-len[1],m=Math.Max(lo,Math.Min((L-len[1])/2,hi));
  return new[]{8,rest?(float)Math.Floor(m):m,rest?(float)Math.Floor(L-8-len[2]):L-8-len[2]};
 }
 void Arrange(){
  var len=isles.Select(i=>LenOf(i.Kind,false)).ToArray();var at=Ats(len,slots.All(s=>s.Size==1&&!s.Gone));
  for(int n=0;n<3;n++){
   var i=isles[n];i.At=at[n];i.Len=len[n];i.Cells.Clear();if(i.Len==0)continue;float p=i.At;
   Action<string,float,Slot> add=(id,l,s)=>{i.Cells.Add(new Cell{Id=id,At=p,Len=l,Slot=s});p+=l;};
   if(i.Kind=="focus"){add("#pomo",V?78:96,null);if(ToolCount>0){p+=4;for(int j=0;j<ToolCount;j++)add(shortcuts[j],ToolStep,null);}}
   else if(i.Kind=="system"){var ind=Indicators();if(ind.Count>0)p+=6;foreach(var k in ind)add(k,26,null);add("#clock",V?61:58,null);}
   else{p+=6;add("",Step,null);foreach(var s in slots)add(s.Key,s.Size*Step,s);}
  }
 }
 Rectangle Px(RectangleF r){return Rectangle.FromLTRB((int)Math.Floor(r.Left*S),(int)Math.Floor(r.Top*S),(int)Math.Ceiling(r.Right*S),(int)Math.Ceiling(r.Bottom*S));}
 RectangleF Zone(Isle i){return R(i.At,2,i.Len,W-4);}
 float TargetApps(out float len){var l=isles.Select(i=>LenOf(i.Kind,true)).ToArray();int n=Array.FindIndex(isles,i=>i.Kind=="apps");len=l[n];return Ats(l,true)[n];}
 public Rectangle Middle{get{float len,at=TargetApps(out len);return Px(R(at,2,len,W-4));}}
 // Where it will rest when the transition ends; the preview panel opens based on this. Screen coordinate, along the edge axis.
 public int IconCenter(string key){float len,at=TargetApps(out len);int i=Live.ToList().FindIndex(x=>x.Key==key);return Origin+(int)((at+6+(Math.Max(0,i)+1.5f)*Step)*S);}
 public const int None=int.MinValue; // screen coordinates can be negative, so -1 cannot mean "none"
 public int CellCenter(string id){foreach(var i in isles)foreach(var c in i.Cells)if(c.Id==id)return Origin+(int)((c.At+c.Len/2)*S);return None;}
 // Based on what is on screen at that moment: users click what they see. "" = Start, "#..." = fixed buttons.
 string Hit(int px){
  float m=px/S;foreach(var i in isles)foreach(var c in i.Cells)if(m>=c.At&&m<c.At+c.Len)return c.Slot!=null&&c.Slot.Gone?null:c.Id;
  return null;
 }
 static bool IsApp(string h){return !String.IsNullOrEmpty(h)&&h[0]!='#';}
 public string ItemAt(Point screen){if(!Bounds.Contains(screen))return null;string k=Hit(Main(screen.X-Left,screen.Y-Top));return IsApp(k)?k:null;}
 AppItem Find(string key){return view.Find(x=>x.Key==key);}

 void SyncSlots(bool snap){
  var want=view.Skip(offset).Take(capacity).ToList();var keys=new HashSet<string>(want.Select(i=>i.Key));
  var old=slots.ToDictionary(s=>s.Key);var next=new List<Slot>();
  foreach(var i in want){
   Slot s;if(!old.TryGetValue(i.Key,out s))s=new Slot{Key=i.Key,Size=snap?1:0};
   if(s.Item==null||s.Item.Icon!=i.Icon||s.Src==null){s.Free();s.Src=new Bitmap(i.Icon);int d=Math.Max(8,(int)Math.Round(icon*S));s.Rest=new Bitmap(d,d,PixelFormat.Format32bppPArgb);using(var g=Graphics.FromImage(s.Rest)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(s.Src,new Rectangle(0,0,d,d));}s.Tone=Tone(s.Rest);}
   s.Item=i;s.Gone=false;next.Add(s);
  }
  // The icon of a closed app shrinks in place and stays behind its previous neighbour.
  for(int n=0;n<slots.Count;n++){var s=slots[n];if(keys.Contains(s.Key))continue;if(snap||s.Size<.02f){s.Free();continue;}
   s.Gone=true;int at=0;for(int k=n-1;k>=0;k--){int p=next.IndexOf(slots[k]);if(p>=0){at=p+1;break;}}next.Insert(at,s);}
  slots=next;
 }
 // Icon that blends into the background: 1 = almost white, -1 = almost black, 0 = fine.
 public static int Tone(Bitmap b){
  double sum=0;int n=0;for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){var c=b.GetPixel(x,y);if(c.A<128)continue;sum+=(.2126*c.R+.7152*c.G+.0722*c.B)/255;n++;}
  return n==0?0:sum/n>.88?1:sum/n<.14?-1:0;
 }
 // The button whose panel is open stays highlighted.
 string OpenCell{get{var c=Sheet.Current;return c==null||c.Home!=this||c.Kind=="settings"?"-":Sheet.Cell(c.Kind);}}
 string Stamp(string kind){
  string look=Look.Stamp+"|"+OpenCell+"|"+LenOf("focus",true)+"|"+LenOf("system",true)+"|";
  if(kind=="focus")return look+Pomodoro.Stamp+Modules.ToolsStamp;
  if(kind=="system")return look+DateTime.Now.ToString("HH:mm dd")+Modules.SystemStamp;
  return look+App.Active+":"+offset+":"+view.Count+":"+String.Join(",",slots.Select(s=>s.Key+s.Gone+(s.Gone?"":String.Join("+",Model.Windows(s.Item,Monitor.H).Select(v=>v.H))+"b"+BadgeOf(s))));
 }
 public void UpdateDock(){UpdateDock(false);}
 void UpdateDock(bool snap){
  view=Prefs.Shown("apps")?Model.For(Monitor.H):new List<AppItem>();
  capacity=Math.Max(0,(int)((L-92-LenOf("focus",true)-LenOf("system",true))/Step));
  int o=Math.Max(0,Math.Min(offset,view.Count-capacity));snap|=o!=offset||!filled||!Look.Motion||!Visible;offset=o;filled=true;
  SyncSlots(snap);Settle(snap);int parts=0;
  for(int n=0;n<3;n++){string s=Stamp(isles[n].Kind);if(s!=isles[n].Stamp){isles[n].Stamp=s;parts|=1<<n;}}
  if(parts!=0)Render(parts);Animate();
 }
 void Forget(){foreach(var i in isles)i.Stamp="";}
 int BadgeOf(Slot s){return Badges.For(s.Item,Model.Windows(s.Item,Monitor.H));}

 // ---- Motion ----
 float FocusTarget(Slot s){return !s.Gone&&s.Item.Wins.Any(w=>w.H==App.Active&&(!Model.Set.MonitorOnly||w.Mon==Monitor.H))?1:0;}
 bool Moving(){if(fade<1)return true;foreach(var s in slots)if(s.Size!=(s.Gone?0:1)||s.Grow!=GrowTarget(s)||s.Focus!=FocusTarget(s))return true;return false;}
 float GrowTarget(Slot s){return Look.Motion&&!dragging&&!s.Gone&&hoverKey==s.Key?1:0;}
 void Settle(bool all){
  if(all)foreach(var s in slots){s.Size=s.Gone?0:1;s.Grow=GrowTarget(s);s.Focus=FocusTarget(s);}
  for(int i=slots.Count-1;i>=0;i--)if(slots[i].Gone&&slots[i].Size==0){slots[i].Free();slots.RemoveAt(i);}
  Arrange();
  if(Sheet.Current!=null&&slots.All(s=>s.Size==1&&!s.Gone))Sheet.Current.Follow(this);
 }
 int AppsPart{get{return 1<<Array.FindIndex(isles,i=>i.Kind=="apps");}}
 void Animate(){
  if(!Visible||!IsHandleCreated||!Moving())return;
  if(!Look.Motion){fade=1;Settle(true);Render(7);return;}
  if(pacer==null)pacer=new Pacer(Monitor.Device,Handle);
  if(!pacer.Running){clock.Restart();pacer.Start();}
 }
 // Frame-independent easing: takes the same time at 60, 144 or 200 Hz.
 static float Ease(float v,float t,double dt,double tau){v+=(t-v)*(float)(1-Math.Exp(-dt/tau));return Math.Abs(t-v)<.012f?t:v;}
 void FrameTick(){
  if(IsDisposed||pacer==null)return;long t0=Stopwatch.GetTimestamp();
  double dt=Math.Min(50,clock.Elapsed.TotalMilliseconds)*Prefs.Speed;clock.Restart();bool fading=fade<1;
  if(fading)fade=Ease(fade,1,dt,45);
  foreach(var s in slots){s.Size=Ease(s.Size,s.Gone?0:1,dt,55);s.Grow=Ease(s.Grow,GrowTarget(s),dt,36);s.Focus=Ease(s.Focus,FocusTarget(s),dt,42);}
  Settle(false);Render(fading?7:AppsPart);
  if(!Moving()||!Visible)pacer.Stop();
  if(OnFrame!=null)OnFrame(this,(Stopwatch.GetTimestamp()-t0)*1000.0/Stopwatch.Frequency);
  pacer.Done();
 }
 protected override void WndProc(ref Message m){if(m.Msg==Pacer.Frame){FrameTick();return;}base.WndProc(ref m);}
 // Short fade-in at startup and when returning from full screen.
 public void Appear(){
  fade=Look.Motion?.05f:1;Show();if(Bounds!=intended)Native.SetWindowPos(Handle,IntPtr.Zero,intended.X,intended.Y,intended.Width,intended.Height,0x414);SetPanes(false);UpdateDock(true);Render(7);Native.SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);Animate();
 }
 public void Vanish(){fade=1;if(pacer!=null)pacer.Stop();Hide();SetPanes(false);}
 int PartOf(string h){if(h!=null)for(int n=0;n<3;n++)foreach(var c in isles[n].Cells)if(c.Id==h)return 1<<n;return 0;}
 readonly Timer previewDelay=new Timer();
 int previewWait;
 void TrackPreview(string key){
  previewDelay.Stop();hoverDone=key??"";hoverSince=DateTime.UtcNow;
  if(key==null)return;
  previewWait=Previews.Current==null?300:105;
  previewDelay.Interval=previewWait+5;previewDelay.Start();
 }
 public void SetHover(string key){
  if(key==hoverKey)return;
  int p=PartOf(hoverKey)|PartOf(key);hoverKey=key;
  TrackPreview(IsApp(key)?key:null);
  if(p!=0)Render(p);Animate();
 }
 public void HoverTick(){
  var p=Pointer.Pos();string key=App.Menu!=null||dragging||!Visible||Pointer.Over(p)!=Handle?null:ItemAt(p);
  if(key==null||key!=hoverDone){TrackPreview(key);return;}
  if((DateTime.UtcNow-hoverSince).TotalMilliseconds<previewWait||press!=null)return;
  hoverSince=DateTime.MaxValue.AddYears(-1);var it=Find(key);if(it!=null)Previews.Open(this,it);
 }

 // ---- Glass ----
 public List<Rectangle> PaneBounds{get{return panes==null?new List<Rectangle>():panes.Where(p=>p.Visible).Select(p=>Native.Frame(p.Handle)).ToList();}}
 void SetPanes(bool show){
  if(!Look.Blur||!show){if(panes!=null){foreach(var p in panes){if(Look.Blur)p.Hide();else p.Dispose();}if(!Look.Blur)panes=null;}return;}
  if(panes==null){panes=new Pane[3];for(int i=0;i<3;i++)panes[i]=new Pane();}
  for(int i=0;i<3;i++){if(isles[i].Len==0){panes[i].Hide();continue;}var r=Px(RectangleF.Inflate(Zone(isles[i]),-2,-2));r.Offset(Location);if(!panes[i].Visible){panes[i].Bounds=r;panes[i].Show();}
   Native.SetWindowPos(panes[i].Handle,Handle,r.Left,r.Top,r.Width,r.Height,0x10);}
 }
 public void LookChanged(){if(panes!=null){foreach(var p in panes)p.Dispose();panes=null;}Forget();if(Visible)UpdateDock(true);}

 // ---- Drawing ----
 public Bitmap Draw(){Arrange();var b=new Bitmap(Width,Height,PixelFormat.Format32bppPArgb);using(var g=Graphics.FromImage(b))for(int n=0;n<3;n++)DrawIsle(g,isles[n]);return b;}
 public void Render(int parts){
  if(IsDisposed||!IsHandleCreated||!filled)return;
  if(surface==null){surface=new Surface(Size);parts=7;}
  Arrange();var dirty=Rectangle.Empty;
  // If the neighbouring island's old position overlaps the changed band, it is redrawn too.
  var now=isles.Select(i=>i.Len==0?Rectangle.Empty:Rectangle.Inflate(Px(Zone(i)),4,4)).ToArray();
  for(int j=0;j<3;j++)if(now[j]!=isles[j].Last)parts|=1<<j;
  var bands=new Rectangle[3];for(int n=0;n<3;n++)bands[n]=isles[n].Last.IsEmpty?now[n]:now[n].IsEmpty?isles[n].Last:Rectangle.Union(isles[n].Last,now[n]);
  for(int pass=0;pass<2;pass++)for(int a=0;a<3;a++)for(int b=0;b<3;b++)if(a!=b&&(parts>>a&1)!=0&&(parts>>b&1)==0&&bands[a].IntersectsWith(bands[b]))parts|=1<<b;
  var full=new Rectangle(0,0,Width,Height);
  for(int n=0;n<3;n++)if((parts>>n&1)!=0){bands[n].Intersect(full);if(bands[n].IsEmpty)continue;surface.G.SetClip(bands[n],CombineMode.Replace);surface.G.Clear(Color.Transparent);}
  for(int n=0;n<3;n++)if((parts>>n&1)!=0){
   if(!bands[n].IsEmpty){surface.G.SetClip(bands[n],CombineMode.Replace);DrawIsle(surface.G,isles[n]);dirty=dirty.IsEmpty?bands[n]:Rectangle.Union(dirty,bands[n]);}
   isles[n].Last=now[n];
  }
  surface.G.ResetClip();if(dirty.IsEmpty)return;
  // May be refused temporarily while the screen is locked or asleep; the next draw corrects it.
  if(!surface.Push(Handle,Location,dirty,(byte)(255*fade))){Forget();Env.Log("render skipped "+Marshal.GetLastWin32Error());}
  if(Visible&&Look.Blur)SetPanes(fade>=1);
 }
 static void Label(Graphics g,string t,PointF c,Font f,Color col){using(var b=new SolidBrush(col))g.DrawString(t,f,b,new RectangleF(c.X-40,c.Y-13,80,26),center);}
 void DrawIsle(Graphics g,Isle i){
  if(i.Len==0)return;var state=g.Save();g.ScaleTransform(S,S);
  g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  var z=Zone(i);int a=Look.Alpha;
  using(var fill=new SolidBrush(Color.FromArgb(a,Look.Back)))using(var edge=new Pen(Color.FromArgb(Math.Min(255,a+20),Look.Edge),1))
   using(var p=Round(new RectangleF(z.X+.5f,z.Y+.5f,z.Width-1,z.Height-1),corner)){g.FillPath(fill,p);g.DrawPath(edge,p);}
  if(i.Kind=="focus"&&ToolCount>0)using(var pen=new Pen(Look.Edge)){float t=i.At+(V?78:96);g.DrawLine(pen,C(t,11),C(t,37));}
  if(i.Kind=="apps")DrawApps(g,i);
  else foreach(var c in i.Cells){
   bool tool=i.Kind=="focus"&&c.Id!="#pomo",note=c.Id=="#capture",over=c.Id==hoverKey,open=c.Id==OpenCell;
   if(tool){
    // In a layered window, a transparent edge does not receive clicks. The tool row extends to the screen edge.
    using(var b=new SolidBrush(Color.FromArgb(1,Look.Back)))g.FillRectangle(b,R(c.At,0,c.Len,W));
    if(note||over||open){
     var hit=R(c.At+2,5,c.Len-4,W-10);Color tone=note?Look.Mint:Look.Accent;
     Ui.Fill(g,hit,10,Look.Mix(Look.Back,tone,over?.32:open?.23:.12));
     if(over||open)Ui.Outline(g,hit,10,Color.FromArgb(180,tone),1.2f);
    }
   }else if((over||open)&&c.Id!="#pomo")using(var b=new SolidBrush(open?Look.Active:Look.Hover))using(var p=Round(R(c.At+1,6,c.Len-2,W-12),12))g.FillPath(b,p);
   if(open)using(var b=new SolidBrush(Look.Accent))g.FillRectangle(b,R(c.At+c.Len/2-7,V?(c.Id=="#clock"?2.5f:5):40,14,c.Id=="#clock"?2:3));
   if(c.Id=="#pomo")DrawPomodoro(g,c.At);
   else if(c.Id=="#clock"){
    var now=DateTime.Now;var mid=C(c.At+c.Len/2,24);
    Ui.CenterInk(g,now.ToString("HH:mm"),f14,Look.Text,mid.X,mid.Y-8);
    Ui.CenterInk(g,now.ToString("dd.MM"),f12,Look.Mint,mid.X,mid.Y+9);
   }
   else{string glyph;bool dim;Modules.Glyph(c.Id,out glyph,out dim);var centerPt=C(c.At+c.Len/2,24);
    Color ink=dim?Look.Sub:c.Id=="#capture"||c.Id=="#network"?Look.Mint:c.Id=="#clips"||c.Id=="#bluetooth"?Look.Lilac:c.Id=="#battery"&&Sys.Power.Plugged?Look.Mint:c.Id=="#battery"&&Sys.Power.Percent<=20?Color.DarkOrange:Look.Text;
    Ui.CenterInk(g,glyph,tool&&ToolStep>=36?toolFont:icons16,over?Look.Text:ink,centerPt.X,centerPt.Y);}
  }
  g.Restore(state);
 }
 void DrawPomodoro(Graphics g,float at){
  var o=V?new PointF(10,at+12):new PointF(at+10,10);var col=Pomodoro.OnBreak?Look.Lilac:Look.Mint;
  // The ring shows the time left: a full ring is a session that has not started yet.
  using(var pen=new Pen(Look.Track,2.4f))g.DrawEllipse(pen,o.X,o.Y,28,28);using(var pen=new Pen(col,2.4f){StartCap=LineCap.Round,EndCap=LineCap.Round}){float sweep=(float)(360*Pomodoro.Left);if(sweep>359)g.DrawEllipse(pen,o.X,o.Y,28,28);else if(sweep>1)g.DrawArc(pen,o.X,o.Y,28,28,270-sweep+360,sweep);}
  Ui.Transport(g,Pomodoro.Running,col,o.X+14,o.Y+14,11);
  Ui.CenterInk(g,Pomodoro.Remaining,f13,Look.Text,V?24:at+66,V?at+56:24);
 }
 void DrawApps(Graphics g,Isle isle){
  var start=isle.Cells[0];float c=start.At+Step/2f;
  if(hoverKey=="")using(var b=new SolidBrush(Look.Hover))using(var p=Round(R(c-Step/2+2,5,Step-4,W-10),16))g.FillPath(b,p);
  var o=C(c,24);using(var b=new SolidBrush(Look.Contrast_?Look.Text:Look.Light?Color.FromArgb(0,103,192):Color.FromArgb(86,186,255)))for(int k=0;k<4;k++)g.FillRectangle(b,o.X-11+12*(k%2),o.Y-11+12*(k/2),10,10);
  int from=slots.FindIndex(s=>s.Key==press),to=slots.FindIndex(s=>s.Key==dragTo);
  for(int i=0;i<slots.Count;i++){
   var cell=isle.Cells[i+1];var s=slots[i];float h=cell.Len;c=cell.At+h/2;if(s.Size<.05f)continue;o=C(c,24);
   var wins=s.Gone?new List<Win>():Model.Windows(s.Item,Monitor.H);
   float hover=dragging?(s.Key==dragTo?1:0):Look.Motion?s.Grow:(s.Key==hoverKey?1:0);
   var tile=R(c-h/2+2,5,Math.Max(1,h-4),W-10);

   if(s.Focus>0)Ui.Fill(g,tile,9,Color.FromArgb((int)(255*s.Focus),Look.Active));
   if(hover>0){
    Ui.Fill(g,tile,9,Color.FromArgb((int)(hover*(Look.Light?34:44)),Look.Accent));
    Ui.Outline(g,tile,9,Color.FromArgb((int)(hover*85),Look.Accent),1);
   }
   // The icon slot does not move; only the image grows.
   float d=icon*s.Size*(1+.115f*s.Grow),alpha=s.Size*(wins.Count==0&&!s.Gone?.42f:1);var box=new RectangleF(o.X-d/2,o.Y-d/2,d,d);bool still=s.Grow==0&&s.Size==1;
   if(s.Tone==(Look.Light?1:-1))using(var b=new SolidBrush(Color.FromArgb((int)(255*alpha),Look.Light?Color.FromArgb(48,60,84):Color.FromArgb(222,229,239))))using(var p=Round(RectangleF.Inflate(box,2,2),12))g.FillPath(b,p);
   var img=still?s.Rest:s.Src;g.InterpolationMode=still?InterpolationMode.Bilinear:InterpolationMode.HighQualityBilinear;
   if(alpha>=.99f)g.DrawImage(img,box);
   else using(var ia=new ImageAttributes()){ia.SetColorMatrix(new ColorMatrix{Matrix33=alpha});g.DrawImage(img,new[]{box.Location,new PointF(box.Right,box.Top),new PointF(box.Left,box.Bottom)},new RectangleF(0,0,img.Width,img.Height),GraphicsUnit.Pixel,ia);}
   if(wins.Count>1&&s.Size>.8f)DrawWindowCount(g,wins.Count,o);
   int badge=s.Gone?0:BadgeOf(s);if(badge!=0&&s.Size>.6f)DrawBadge(g,badge,o);
   if(dragging&&i==to&&from>=0&&from!=to)using(var pen=new Pen(Look.Mint,2)){float at=to>from?c+Step/2-1:c-Step/2+1;g.DrawLine(pen,C(at,8),C(at,W-8));}
  }
  using(var b=new SolidBrush(Look.Sub)){
   float t=start.At+Step-4,e=isle.At+isle.Len;
   if(offset>0)g.FillPolygon(b,new[]{C(t+4,20),C(t+4,28),C(t,24)});
   if(offset+ShownCount<view.Count)g.FillPolygon(b,new[]{C(e-7,20),C(e-7,28),C(e-3,24)});
  }
 }
 // Lower left for window count. Upper right stays reserved for notifications.
 internal static void DrawWindowCount(Graphics g,int count,PointF o){
  string text=count.ToString();
  float w=15+Math.Max(0,text.Length-1)*5;
  var r=new RectangleF(o.X-19,o.Y+4,w,15);
  Ui.Fill(g,RectangleF.Inflate(r,1.25f,1.25f),9,Look.Back);
  Ui.Fill(g,r,7.5f,Look.Fill);
  Ui.CenterInk(g,text,fBadge,Look.OnFill,r.X+w/2,r.Y+7.5f);
 }
 static void DrawBadge(Graphics g,int n,PointF o){
  using(var red=new SolidBrush(Color.FromArgb(200,30,50))){
   if(n==Badges.Dot){g.FillEllipse(red,o.X+9,o.Y-17,9,9);return;}
   string t=n>99?"99+":n.ToString();float w=t.Length==1?14:t.Length==2?18:23;var r=new RectangleF(o.X+19-w,o.Y-19,w,14);
   using(var p=Round(r,14))g.FillPath(red,p);r.Offset(0,.5f);r.Inflate(4,4);g.DrawString(t,fBadge,Brushes.White,r,center);
  }
 }

 // ---- Mouse ----
 protected override void OnMouseMove(MouseEventArgs e){
  int at=Main(e.X,e.Y);string h=Hit(at);
  if(press!=null&&!dragging&&Math.Abs(at-pressAt)>8*S){dragging=true;Previews.Hide_();tip.Hide(this);}
  if(dragging){if(!IsApp(h)){var l=Live.ToList();if(l.Count==0)return;float len,first=TargetApps(out len);h=at/S<first+6+Step*1.5f?l[0].Key:at/S>first+len-Step/2?l[l.Count-1].Key:dragTo;}if(h!=dragTo){dragTo=h;Render(AppsPart);Animate();}return;}
  string s="";var it=IsApp(h)?Find(h):null;
  if(h=="#pomo")s=Pomodoro.Hint;else if(h=="#clock")s=DateTime.Now.ToString("D")+" · Calendar and notifications";else if(h=="")s="Start";
  else if(h!=null&&h[0]=='#')s=Modules.Hint(h);else if(it!=null&&Model.Windows(it,Monitor.H).Count==0)s=it.Name;
  if(tip.GetToolTip(this)!=s)tip.SetToolTip(this,s);
  SetHover(h);
 }
 protected override void OnMouseLeave(EventArgs e){if(!dragging)SetHover(null);}
 protected override void OnMouseWheel(MouseEventArgs e){
  string h=Hit(Main(e.X,e.Y));if(h=="#volume"){Modules.VolumeStep(Math.Sign(e.Delta));App.UpdateAll();tip.SetToolTip(this,Modules.Hint(h));return;}
  int o=offset;offset=Math.Max(0,Math.Min(offset-Math.Sign(e.Delta),Math.Max(0,view.Count-capacity)));if(o==offset)return;Previews.Hide_();UpdateDock(true);
 }
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture&&dragging){EndPress();Render(AppsPart);Animate();}base.OnMouseCaptureChanged(e);}
 void EndPress(){dragging=false;press=dragTo=null;}
 protected override void OnMouseDown(MouseEventArgs e){
  int at=Main(e.X,e.Y);string h=Hit(at);var it=IsApp(h)?Find(h):null;if(h==null)return;
  if(e.Button==MouseButtons.Right&&h=="#capture"){Previews.Hide_();Modules.Open(this,"notes");return;}
  if(e.Button==MouseButtons.Right){Previews.Hide_();App.ShowMenu(this,it,Origin+at);return;}
  if(e.Button==MouseButtons.Middle){if(it!=null)Model.Launch(it);else if(h=="#volume"){Modules.ToggleMute();App.UpdateAll();}return;}
  if(e.Button!=MouseButtons.Left)return;
  if(h=="#pomo"){Pomodoro.Toggle();App.UpdateAll();}
  else if(h=="")App.Key(91,false);
  else if(h[0]=='#'){Previews.Hide_();Modules.Click(this,h);}
  else if(it!=null){press=h;pressAt=at;}
 }
 // The pressed icon is matched by identity, not position, so the wrong app does not open if the island changes size meanwhile.
 protected override void OnMouseUp(MouseEventArgs e){
  if(e.Button!=MouseButtons.Left||press==null)return;
  string from=press,to=dragTo;bool drag=dragging;EndPress();
  if(drag){if(to!=null&&to!=from)Model.Move(from,to);Forget();App.UpdateAll();return;}
  var it=Find(from);if(it!=null&&Math.Abs(Main(e.X,e.Y)-pressAt)<=8*S)Click_(it);
 }
 protected override void OnDragEnter(DragEventArgs e){OnDragOver(e);}
 protected override void OnDragOver(DragEventArgs e){e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?Shelf.In(e.AllowedEffect):DragDropEffects.None;if(e.Effect!=DragDropEffects.None)SetHover("#shelf");}
 protected override void OnDragLeave(EventArgs e){SetHover(null);base.OnDragLeave(e);}
 protected override void OnDragDrop(DragEventArgs e){SetHover(null);Modules.DropFiles(this,e.Data.GetData(DataFormats.FileDrop) as string[]);}
 public void Click_(AppItem i){
  previewDelay.Stop();hoverDone=ItemAt(Pointer.Pos())==i.Key?i.Key:"";hoverSince=DateTime.MaxValue;
  var v=Model.Windows(i,Monitor.H);
  if(v.Count!=1)Model.CancelSwitch();if(v.Count==0){Previews.Hide_();if(i.Wins.Count>0)Model.Activate(i.Wins[0].H,false);else Model.Launch(i);}
  else if(v.Count==1){Previews.Hide_();Model.Activate(v[0].H,true);}
  else Previews.Open(this,i);
 }
 protected override void Dispose(bool d){
  if(d){previewDelay.Dispose();if(pacer!=null)pacer.Dispose();tip.Dispose();if(panes!=null)foreach(var p in panes)p.Dispose();panes=null;foreach(var s in slots)s.Free();slots.Clear();if(surface!=null)surface.Dispose();surface=null;}
  base.Dispose(d);
 }
}
