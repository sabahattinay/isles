using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// Base for small windows that do not steal focus.
class Popup:Form {
 protected Skin Shell;protected void Dress(float k,float radius,bool fade){Shell=new Skin(this,k,radius,fade);}
 protected void Pop(Mon m,Size slide){Shell.Before(true,slide);((Control)this).Show();Shell.After(m,true,slide);}
 protected override void WndProc(ref Message m){if(Shell!=null&&Shell.Frame(ref m))return;base.WndProc(ref m);}
 protected override void Dispose(bool d){if(d&&Shell!=null)Shell.Dispose();base.Dispose(d);if(d&&Region!=null)Region.Dispose();}
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000088;return cp;}}
 public Popup(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;DoubleBuffered=true;BackColor=Look.Back;}
 protected static void Text_(Graphics g,string t,Font f,Color c,Rectangle r,TextFormatFlags x){var h=g.TextRenderingHint;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.SystemDefault;TextRenderer.DrawText(g,t,f,r,c,x|TextFormatFlags.NoPrefix);g.TextRenderingHint=h;}
 // Shared placement for menus and previews: to the left of the island, inside the monitor.
 public static Rectangle Near(Size s,IsleDock d,int along){
  var a=d.Monitor.Bounds;int gap=(int)(12*d.S);if(s.Height<=a.Height-2*gap)a.Inflate(0,-gap);if(s.Width<=a.Width-2*gap&&d.Side!=Edge.Right&&d.Side!=Edge.Left)a.Inflate(-gap,0);
  if(d.Side==Edge.Right)return Place(s,a,d.Left-gap,along);
  if(d.Side==Edge.Left)return Place(s,a,d.Right+gap+Math.Min(s.Width,a.Width),along);
  int y=d.Side==Edge.Top?d.Bottom+gap:d.Top-gap-Math.Min(s.Height,a.Height);return Place(s,a,along+Math.Min(s.Width,a.Width)/2,y+Math.Min(s.Height,a.Height)/2);
 }
 public static Rectangle Place(Size s,Rectangle area,int dockLeft,int centerY){
  int wd=Math.Min(s.Width,area.Width),ht=Math.Min(s.Height,area.Height);
  int x=Math.Max(area.Left,Math.Min(dockLeft-wd,area.Right-wd)),y=Math.Max(area.Top,Math.Min(centerY-ht/2,area.Bottom-ht));
  return new Rectangle(x,y,wd,ht);
 }
}

class Notice:Popup {
 static Notice current;public static string LastTitle="";
 string title,body;Font big,small,icons;int P(float v){return (int)Math.Round(v*k);}
 Timer timer=new Timer{Interval=8000};
 readonly float k;readonly Mon mon;
 Notice(string t,string b){
  title=t;body=b;mon=App.Docks.Count>0?App.Docks[0].Monitor:Native.Monitors()[0];var m=mon;AccessibleName=t;AccessibleDescription=b;AccessibleRole=AccessibleRole.Alert;
  k=Math.Max(1,m.Dpi/96f);big=new Font(Faces.Strong,15*k,GraphicsUnit.Pixel);small=Faces.Make(Faces.Body,13*k,GraphicsUnit.Pixel);icons=new Font(Faces.Icon,18*k,GraphicsUnit.Pixel);Dress(k,16,true);
  int textH=TextRenderer.MeasureText(b,small,new Size(P(312),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding).Height;
  Shell.Place(Place(new Size(P(380),P(60)+textH),m.Bounds,m.Bounds.Right-P(112),m.Bounds.Bottom-P(140)));
  timer.Tick+=(s,e)=>Close();timer.Start();MouseDown+=(s,e)=>Close();
 }
 protected override void OnPaint(PaintEventArgs e){
  Ui.Smooth(e.Graphics);Ui.Icon(e.Graphics,Glyph.Bell,icons,Look.Accent,new RectangleF(P(16),P(14),P(24),P(24)));
  Text_(e.Graphics,title,big,Look.Text,new Rectangle(P(52),P(14),P(312),P(24)),TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
  Text_(e.Graphics,body,small,Look.Sub,new Rectangle(P(52),P(42),P(312),Height-P(50)),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
 }
 protected override void Dispose(bool d){if(d){timer.Dispose();big.Dispose();small.Dispose();icons.Dispose();if(current==this)current=null;}base.Dispose(d);}
 public static void Show(string t,string b,Action click=null,int ms=8000){LastTitle=t;Hide_();current=new Notice(t,b);current.timer.Interval=ms;if(click!=null)current.MouseDown+=(s,e)=>click();current.Pop(current.mon,new Size(0,-(int)(8*current.k)));}
 public static void Hide_(){if(current!=null){var c=current;current=null;c.Close();c.Dispose();}}
 public static void Block(string t,string b){Show(t,b);if(Env.Test!="")current.timer.Interval=300;Application.Run(current);}
}

// Live preview that opens to the left: one card per window.
class Previews:Popup {
 public static Previews Current;public static int LiveThumbs;
 public readonly string Key;public readonly IsleDock Home;
 List<Win> wins;IntPtr[] thumbs;bool compact;int cw,ch,offset,visible,hot=-1;bool hotX;DateTime left=DateTime.MaxValue;
 Bitmap icon;Font font,glyphs;readonly Tip tip;
 readonly int Pad,Bar;readonly float k;int P(float v){return (int)Math.Round(v*k);}
 Previews(IsleDock d,AppItem i,List<Win> w){Home=d;k=d.S;Pad=P(10);Bar=P(34);tip=new Tip(k){InitialDelay=600};glyphs=new Font(Faces.Icon,10*k,GraphicsUnit.Pixel);Dress(k,18,false);Key=i.Key;wins=w.ToList();icon=new Bitmap(i.Icon);font=Faces.Make(Faces.Body,13*k,GraphicsUnit.Pixel);Arrange();}
 public int Cards{get{return wins.Count;}}
 public bool HasThumb(int i){return thumbs[i]!=IntPtr.Zero;}
 public Rectangle Card(int i){return new Rectangle(Pad,Pad+(i-offset)*(ch+Pad),cw,ch);}
 public Rectangle CloseBox(int i){var r=Card(i);return new Rectangle(r.Right-Bar,r.Top,Bar,Bar);}
 void Arrange(){
  var area=Home.Monitor.Bounds;
  cw=P(248);ch=P(172);visible=wins.Count;compact=false;
  if(Pad+wins.Count*(ch+Pad)>area.Height-P(16)){compact=true;ch=Bar;visible=Math.Min(wins.Count,(area.Height-P(16)-Pad)/(ch+Pad));}
  offset=Math.Max(0,Math.Min(offset,wins.Count-visible));
  Shell.Place(Near(new Size(cw+2*Pad,Pad+visible*(ch+Pad)),Home,Home.IconCenter(Key)));
  Release();thumbs=new IntPtr[wins.Count];
  if(!compact&&IsHandleCreated)Register();
  Invalidate();
 }
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);if(!compact)Register();}
 void Register(){
  for(int i=0;i<wins.Count;i++){
   if(wins[i].Iconic||thumbs[i]!=IntPtr.Zero)continue;
   IntPtr id;Size s;if(Native.DwmRegisterThumbnail(Handle,wins[i].H,out id)!=0)continue;
   if(Native.DwmQueryThumbnailSourceSize(id,out s)!=0||s.Width<1||s.Height<1){Native.DwmUnregisterThumbnail(id);continue;}
   var c=Card(i);var box=Rectangle.FromLTRB(c.Left+P(6),c.Top+Bar,c.Right-P(6),c.Bottom-P(6));
   double k=Math.Min(1,Math.Min(box.Width/(double)s.Width,box.Height/(double)s.Height));int w=Math.Max(1,(int)(s.Width*k)),h=Math.Max(1,(int)(s.Height*k));
   int x=box.Left+(box.Width-w)/2,y=box.Top+(box.Height-h)/2;
   var p=new Native.THUMB{flags=1|4|8|16,dest=new Native.RECT{L=x,T=y,R=x+w,B=y+h},opacity=255,visible=true,clientOnly=false};
   if(Native.DwmUpdateThumbnailProperties(id,ref p)!=0){Native.DwmUnregisterThumbnail(id);continue;}
   thumbs[i]=id;LiveThumbs++;
  }
 }
 void Release(){if(thumbs!=null)for(int i=0;i<thumbs.Length;i++)if(thumbs[i]!=IntPtr.Zero){Native.DwmUnregisterThumbnail(thumbs[i]);thumbs[i]=IntPtr.Zero;LiveThumbs--;}}
 protected override void Dispose(bool d){Release();if(d){icon.Dispose();font.Dispose();glyphs.Dispose();tip.Dispose();}if(Current==this)Current=null;base.Dispose(d);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  for(int i=offset;i<offset+visible&&i<wins.Count;i++){
   var r=Card(i);bool act=wins[i].H==App.Active;
   Ui.Smooth(g);Ui.Fill(g,r,P(11),i==hot?Look.Hover:act?Look.Active:Look.Card);if(act)Ui.Outline(g,r,P(11),Look.Accent,1.4f*k);
   g.DrawImage(icon,new Rectangle(r.Left+P(10),r.Top+P(9),P(16),P(16)));
   Text_(g,wins[i].Title,font,Look.Text,new Rectangle(r.Left+P(33),r.Top,r.Width-P(33)-Bar,Bar),TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   var x=CloseBox(i);if(i==hot&&hotX)Ui.Fill(g,Rectangle.Inflate(x,-P(4),-P(4)),P(7),Look.Active);Ui.Icon(g,Glyph.Close,glyphs,i==hot?Look.Text:Look.Sub,x);
   if(!compact&&!HasThumb(i)){
    g.DrawImage(icon,new Rectangle(r.Left+r.Width/2-P(24),r.Top+Bar+P(18),P(48),P(48)));
    Text_(g,wins[i].Iconic?"Minimized":"No preview",font,Look.Sub,new Rectangle(r.Left,r.Bottom-P(42),r.Width,P(24)),TextFormatFlags.HorizontalCenter);
   }
  }
 }
 int At(Point p){for(int i=offset;i<offset+visible&&i<wins.Count;i++)if(Card(i).Contains(p))return i;return -1;}
 protected override void OnMouseMove(MouseEventArgs e){int i=At(e.Location);bool x=i>=0&&CloseBox(i).Contains(e.Location);if(i!=hot||x!=hotX){hot=i;hotX=x;tip.SetToolTip(this,x?"Close window":i>=0?wins[i].Title:"");Invalidate();}}
 protected override void OnMouseLeave(EventArgs e){hot=-1;Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){offset=Math.Max(0,Math.Min(offset-Math.Sign(e.Delta),wins.Count-visible));Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){
  int i=At(e.Location);if(i<0)return;
  if(e.Button==MouseButtons.Middle||CloseBox(i).Contains(e.Location)){Model.Close(wins[i].H);return;}
  if(e.Button!=MouseButtons.Left)return;
  var h=wins[i].H;Hide_();Model.Activate(h,false);
 }
 public static void Open(IsleDock d,AppItem i){
  var w=Model.Windows(i,d.Monitor.H);if(w.Count==0){Hide_();return;}
  if(Current!=null&&Current.Key==i.Key&&Current.Home==d)return;
  Hide_();var c=Current=new Previews(d,i,w);int n=c.P(8);c.Pop(d.Monitor,d.Side==Edge.Right?new Size(n,0):d.Side==Edge.Left?new Size(-n,0):d.Side==Edge.Top?new Size(0,-n):new Size(0,n));
 }
 public static void Hide_(){if(Current!=null){var c=Current;Current=null;c.Close();c.Dispose();}}
 // Called from the main timer: content changes and closing when the mouse moves away.
 public static void Refresh_(bool pointer){
  var c=Current;if(c==null)return;
  var it=Model.Items.Find(i=>i.Key==c.Key);var w=it==null?new List<Win>():Model.Windows(it,c.Home.Monitor.H);
  if(w.Count==0||c.Home.IsDisposed||!c.Home.Visible){Hide_();return;}
  if(!w.Select(x=>x.H+":"+x.Iconic).SequenceEqual(c.wins.Select(x=>x.H+":"+x.Iconic))){c.wins=w.ToList();c.hot=-1;c.Arrange();}
  else if(!w.Select(x=>x.Title).SequenceEqual(c.wins.Select(x=>x.Title))){c.wins=w.ToList();c.Invalidate();}
  if(!pointer)return;
  var p=Pointer.Pos();
  if(Rectangle.Inflate(c.Bounds,10,10).Contains(p)||c.Home.ItemAt(p)==c.Key)c.left=DateTime.MaxValue;
  else if(c.left==DateTime.MaxValue)c.left=DateTime.UtcNow;
  else if((DateTime.UtcNow-c.left).TotalMilliseconds>180)Hide_();
 }
}
