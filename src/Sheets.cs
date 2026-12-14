using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// Panel that opens next to the island and accepts keyboard input. One panel at a time; released completely when closed.
// The header is fixed and the content scrolls on small screens. Sizes are in units at 100% scale and multiplied once with P().
class Sheet:Form {
 public static Sheet Current;public static bool Quiet;public string Kind="";
 public IsleDock Home{get;private set;}protected readonly float K;protected bool KeepOpen=false;protected readonly int W;
 protected readonly Font Body,Bold,Small,Glyphs;protected const int Head=60,Pad=20;protected int InL,InT; /* left and top inset of the content, for a fixed menu */protected readonly Flat_ Page;
 readonly Flat_ clip;readonly Bar bar;readonly Tip tip;readonly Skin skin;readonly string title,icon;int y,headLeft;
 readonly List<Font> fonts=new List<Font>();
 protected int P(float v){return (int)Math.Round(v*K);}
 protected Font F(string name,float px,bool bold=false){var f=Faces.Make(name,px*K,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);fonts.Add(f);return f;}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}}
 protected override bool ShowWithoutActivation{get{return Env.Test!=""||Quiet;}} // in tests and while the theme is refreshed, the user's focus is not taken
 protected Sheet(IsleDock d,string title,int w,string icon=""){
  Home=d;W=w;K=Math.Max(1,d.Monitor.Dpi/96f);this.title=title;this.icon=Look.Design=="midnight"?"":icon;Text="Isles "+title;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;KeyPreview=true;DoubleBuffered=true;
  BackColor=Look.Back;ForeColor=Look.Text;Body=F(Faces.Body,14);Bold=F(Faces.Strong,14);Small=F(Faces.Body,13);Glyphs=F(Faces.Icon,15);Font=Body;tip=new Tip(K);skin=new Skin(this,K,18,true);
  ClientSize=new Size(P(w),P(200));headLeft=w-Pad+6;
  clip=new Flat_();Page=new Flat_();bar=new Bar{K=K,Visible=false};clip.Controls.Add(Page);Controls.Add(clip);Controls.Add(bar);bar.BringToFront();
  bar.State=()=>new[]{-Page.Top,clip.Height,Page.Height};bar.Go=ScrollTo;MouseWheel+=Wheel;Page.MouseWheel+=Wheel;clip.MouseWheel+=Wheel;
  HeadBtn(Glyph.Close,"Close",Close);
 }
 // On a small screen or at high scale, a wide panel narrows to the space left next to the island.
 protected static int Fit(IsleDock d,int w){float k=Math.Max(1,d.Monitor.Dpi/96f);bool v=d.Side==Edge.Right||d.Side==Edge.Left;return Math.Min(w,(int)((d.Monitor.Bounds.Width-(v?d.Width:0)-36*d.S)/k));}
 // ---- Layout helpers ----
 protected int Y{get{return y;}set{y=value;}}
 protected T Put<T>(T c,float x,float yy,float w,float h,Control to=null) where T:Control{c.SetBounds(P(x),P(yy),P(w),P(h));(to??Page).Controls.Add(c);c.Enter+=Reveal;return c;}
 protected T Add<T>(T c,float x,float w,float h,int gap=8) where T:Control{Put(c,x,0,w,h);c.Top=y;y+=P(h+gap);return c;}
 protected void Hint_(Control c,string t){tip.SetToolTip(c,t);}
 protected Btn Make(Shape kind,string glyph,string text,Action a){
  var b=new Btn{Style_=kind,Glyph_=glyph,Text=text,AccessibleName=text,K=K,Icons=Glyphs,Small=Small,Font=kind==Shape.Tile?Bold:Body};if(kind==Shape.Icon||kind==Shape.Round||kind==Shape.RoundMain)Hint_(b,text);b.Click+=(s,e)=>a();return b;
 }
 protected Btn Flat(string t,Action a,string glyph=""){return Make(Shape.Quiet,glyph,t,a);}
 // Header buttons are placed from right to left.
 protected Btn HeadBtn(string glyph,string name,Action a,bool strong=false){
  var b=Make(strong?Shape.Main:Shape.Icon,glyph,name,a);int s=strong?36:34;headLeft-=s;b.SetBounds(P(headLeft),P((Head-s)/2f),P(s),P(s));headLeft-=strong?8:4;b.Enter+=Reveal;Controls.Add(b);if(strong){b.IconOnly=true;Hint_(b,name);}return b;
 }
 // Irreversible action: the first click asks, the second click does it.
 protected Btn Confirm(string t,string ask,Action a,string glyph=""){Btn b=null;b=Flat(t,()=>{if(b.Text!=ask){b.Text=b.AccessibleName=ask;return;}b.Text=b.AccessibleName=t;a();},glyph);b.LostFocus+=(s,e)=>b.Text=b.AccessibleName=t;return b;}
 protected void Row(params Btn[] b){Row(Pad,W-2*Pad,b);}
 protected void Row(int x,int w,params Btn[] b){int n=b.Length;float bw=(w-(n-1)*8)/(float)n;for(int i=0;i<n;i++){Put(b[i],x+i*(bw+8),0,bw,36);b[i].Top=y;}y+=P(44);}
 protected Label Line(string t,bool sub=false,int x=Pad,int w=0,int h=20,int gap=4){return Add(new Words{Text=t,AutoSize=false,UseMnemonic=false,ForeColor=sub?Look.Sub:Look.Text,Font=sub?Small:Body,TextAlign=ContentAlignment.MiddleLeft,Padding=Padding.Empty,AutoEllipsis=h<=24},x-3,(w==0?W-x-Pad:w)+6,h,gap);}
 protected Label Section(string t,int x=Pad,int w=0){var l=Line(t,false,x,w,22,6);l.Font=Bold;return l;}
 protected void Finish(){Finish(0);}
 // want: requested total height (in 100% units); 0 means as tall as the content.
 protected void Finish(int want){
  int content=y+P(12),room=Home.Monitor.Bounds.Height-P(24),head=P(Head+InT),l=P(InL),h=Math.Min(want>0?P(want):head+content,room),e=P(2);
  clip.SetBounds(l+e,head,P(W)-l-2*e,h-head-2*e);Page.SetBounds(-e,Math.Min(0,Page.Top),P(W)-l,want==0&&h==head+content?clip.Height:Math.Max(content,clip.Height));
  bar.SetBounds(P(W-13),head+P(4),P(8),Math.Max(P(20),h-head-P(20)));ScrollTo(-Page.Top);bar.Sync();PlaceNow(new Size(P(W),h));
 }
 // Space left for content in fixed-height panels; at least min on a small screen.
 protected int Room(int want,int min){return Math.Max(min,Math.Min(want,(int)((Home.Monitor.Bounds.Height-P(24))/K)))-Head;}
 protected void ScrollTo(int to){Page.Top=-Math.Max(0,Math.Min(to,Page.Height-clip.Height));bar.Sync();}
 protected int Scrolled{get{return -Page.Top;}}
 void Wheel(object s,MouseEventArgs e){if(Page.Height<=clip.Height)return;ScrollTo(-Page.Top-Math.Sign(e.Delta)*P(60));}
 // The item reached by keyboard is scrolled into view.
 void Reveal(object s,EventArgs e){var c=(Control)s;if(Page.Height<=clip.Height||!Page.Contains(c))return;var r=Page.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));if(r.Top+Page.Top<0)ScrollTo(r.Top-P(8));else if(r.Bottom+Page.Top>clip.Height)ScrollTo(r.Bottom-clip.Height+P(8));}
 public bool Scrolls{get{return Page.Height>clip.Height;}}public Rectangle View{get{return clip.Bounds;}}
 // ---- Placement and opening ----
 public int Along=IsleDock.None;Size size;
 void PlaceNow(Size z){size=z;PlaceNow();}
 public void PlaceNow(){if(size.IsEmpty)size=Size;skin.Place(Popup.Near(size,Home,Along!=IsleDock.None?Along:Home.Side==Edge.Right||Home.Side==Edge.Left?Home.Top+Home.Height/2:Home.Left+Home.Width/2));}
 Size Slide{get{int n=P(8);return Home.Side==Edge.Right?new Size(n,0):Home.Side==Edge.Left?new Size(-n,0):Home.Side==Edge.Top?new Size(0,-n):new Size(0,n);}}
 void Open(bool activate){skin.Before(!Quiet,Slide);Show();skin.After(Home.Monitor,!Quiet,Slide);if(activate&&Env.Test=="")Activate();}
 public bool Moving{get{return skin.Moving;}}
 protected override void OnActivated(EventArgs e){base.OnActivated(e);skin.Under();}
 protected override void WndProc(ref Message m){if(skin!=null&&skin.Frame(ref m))return;base.WndProc(ref m);}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);var g=e.Graphics;Ui.Smooth(g);int x=P(Pad);if(icon!=""){Ui.Icon(g,icon,Glyphs,Look.Sub,new RectangleF(x,0,P(20),P(Head)));x+=P(30);}
  using(var f=Faces.Make(Faces.Display,19*K,FontStyle.Bold,GraphicsUnit.Pixel))Ui.Say(g,title,f,Look.Text,new Rectangle(x,0,P(headLeft)-x,P(Head)));
  if(Look.Design=="midnight")using(var p=new Pen(Look.Edge))g.DrawLine(p,0,P(Head)-1,Width,P(Head)-1);
 }
 protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Escape){Close();return true;}return base.ProcessCmdKey(ref m,k);}
 protected override void OnDeactivate(EventArgs e){base.OnDeactivate(e);if(!KeepOpen&&IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(()=>{if(!KeepOpen&&!IsDisposed&&Form.ActiveForm!=this)Close();}));}
 int CellAnchor(){
  int pos=Home.CellCenter(Cell(Kind));return pos==IsleDock.None?Home.CellCenter("#clock"):pos;
 }
 public void Follow(IsleDock dock){
  if(Home!=dock||!Visible||IsDisposed||Disposing||String.IsNullOrEmpty(Kind))return;
  int next=CellAnchor();if(Along==next)return;Along=next;PlaceNow();
 }
 public void Rehome(IsleDock d){if(Math.Abs(Math.Max(1,d.Monitor.Dpi/96f)-K)>.01||Home.Monitor.Bounds.Size!=d.Monitor.Bounds.Size){Home=d;BeginInvoke(new Action(Rebuild));return;}Home=d;Along=CellAnchor();PlaceNow();}
 public virtual void Tick(){}
 protected override void Dispose(bool d){if(Current==this)Current=null;if(d){skin.Dispose();tip.Dispose();}base.Dispose(d);if(d){foreach(var f in fonts)f.Dispose();fonts.Clear();if(Region!=null)Region.Dispose();}}
 public static string Cell(string kind){return kind=="calendar"?"#clock":kind=="system"?"#volume":kind=="notes"?"#capture":kind=="pomodoro"?"#pomo":"#"+kind;}
 public static void Toggle(IsleDock d,string kind,Func<Sheet> make){
  if(Current!=null){bool same=Current.Kind==kind&&Current.Home==d;CloseAll();if(same)return;}
  Start(d,kind,make,true);
 }
 static void Start(IsleDock d,string kind,Func<Sheet> make,bool activate){
  Previews.Hide_();var s=make();s.Kind=kind;Current=s;s.Along=s.CellAnchor();s.PlaceNow();s.Open(activate);App.UpdateAll();
 }
 public static void CloseAll(){if(Current!=null){var c=Current;Current=null;c.Close();c.Dispose();App.UpdateAll();}}
 protected override void OnFormClosed(FormClosedEventArgs e){if(Current==this)Current=null;base.OnFormClosed(e);App.UpdateAll();}
 // ---- When the theme changes, the panel is rebuilt in the same place with the new look ----
 public virtual object Keep(){return null;}
 public virtual void Restore(object o){}
 public static void Rebuild(){
  var c=Current;if(c==null)return;string kind=c.Kind;var d=c.Home;bool had=c.ContainsFocus;object o=c.Keep();int at=c.Scrolled;CloseAll();if(d.IsDisposed)return;
  Quiet=true;try{Start(d,kind,()=>Modules.Create(d,kind),had);if(Current!=null){Current.Restore(o);Current.ScrollTo(at);}}finally{Quiet=false;}
 }
}

// Keep the hardware name and driver description on separate lines.
class OutputChoice:Choice {
 public Font Strong;
 public string[] Lines(){
  int split=Text.IndexOf(" (",StringComparison.Ordinal);
  if(split<=0||!Text.EndsWith(")"))return new[]{Text};
  return new[]{Text.Substring(0,split),Text.Substring(split+2,Text.Length-split-3)};
 }
 public int TextWidth{get{return Width-(int)Math.Ceiling(46*K);}}
 protected override void Face(Graphics g){
  int x=(int)Math.Round(13*K);var lines=Lines();
  if(lines.Length==2){
   Ui.Say(g,lines[0],Strong,Ink,new Rectangle(x,0,TextWidth,Height/2+(int)(6*K)));
   Ui.Say(g,lines[1],Small,Look.Sub,new Rectangle(x,Height/2-(int)(5*K),TextWidth,Height/2));
  }else{
   var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis;
   var size=TextRenderer.MeasureText(g,Text,Font,new Size(TextWidth,0),flags);
   int top=Math.Max(0,(Height-size.Height)/2);
   g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
   TextRenderer.DrawText(g,Text,Font,new Rectangle(x,top,TextWidth,Height-top),Ink,flags);
  }
  Ui.Icon(g,Glyph.Down,Icons,Enabled?Look.Sub:Look.Mark,new RectangleF(Width-30*K,0,20*K,Height));
 }
}
class SystemSheet:Sheet {
 const int WD=384;Slider level;Label volume;Btn mute,net,bt,bat;bool loading;
 public SystemSheet(IsleDock d):base(d,"System",WD,Glyph.Settings){
  Y=P(Look.Design=="midnight"?14:2);
  if(Sys.HasAudio){
   mute=Put(Make(Shape.Icon,Glyph.Volume,"Mute",()=>{Sys.ToggleMute();Fill();}),Pad-6,0,36,36);mute.Top=Y;level=Put(new Slider{K=K,Step=2,AccessibleName="Volume"},Pad+34,0,WD-2*Pad-34-50,36);level.Top=Y;level.Changed+=()=>{if(!loading){Sys.SetVolume(level.Value);Fill();}};
   volume=Put(new Words{TextAlign=ContentAlignment.MiddleRight,UseMnemonic=false,Font=Bold},WD-Pad-50,0,50,36);volume.Top=Y;Y+=P(42);
   var list=Sys.Audio.Devices();if(list.Count>0){
    var c=Add(new OutputChoice{K=K,Icons=Glyphs,Font=Body,Small=Small,Strong=Bold,AccessibleName="Output device"},Pad,WD-2*Pad,56,12);c.TextChanged+=(sender,args)=>{Hint_(c,c.Text);c.AccessibleDescription=c.Text;};c.Set(list.Select(x=>x.Name).ToArray(),list.FindIndex(x=>x.Default));int was=c.SelectedIndex;
    c.Changed+=()=>{if(loading||c.SelectedIndex==was)return;int to=c.SelectedIndex;if(Sys.Audio.SetDefault(list[to].Id)){was=to;Sys.ReadAudio();Fill();}else{loading=true;c.SelectedIndex=was;loading=false;Notice.Show("Output was not changed","Windows did not accept the change. Use Sound settings instead.");Go("ms-settings:sound");}};}
  }else Line("No sound output",true,Pad,0,30,6);
  net=Tile(Glyph.Wifi,"Wi-Fi",()=>Go("ms-settings:network-wifi"));bt=Tile(Glyph.Bluetooth,"Bluetooth",()=>Go("ms-settings:bluetooth"));Pair(net,bt);
  bat=Tile(Glyph.Power,"Battery",()=>Go("ms-settings:powersleep"));var cal=Tile(Glyph.Calendar,"Calendar",()=>{var h=Home;Close();Sheet.Toggle(h,"calendar",()=>new CalendarSheet(h));});cal.Detail=DateTime.Today.ToString("ddd, d MMM",CultureInfo.GetCultureInfo("en-US"));cal.On=true;Pair(bat,cal);
  Y+=P(4);Section("Windows");
  Row(Flat("Quick settings",()=>{Close();App.Key(65,true);},Glyph.Quick),Flat("Notifications",()=>{Close();App.Key(78,true);},Glyph.Bell));
  Row(Flat("Show tray icons",()=>{var h=Home;Close();TrayFlyout.Show(h);},Glyph.Up),Flat("Tray settings",()=>Go("ms-settings:taskbar"),Glyph.Settings));
  Row(Flat("Sound settings",()=>Go("ms-settings:sound"),Glyph.Output));
  Fill();
  int height=0;
  if(d.Side==Edge.Top||d.Side==Edge.Bottom){
   int available=d.Side==Edge.Top?d.Monitor.Bounds.Bottom-d.Bottom:d.Top-d.Monitor.Bounds.Top;
   int free=available-2*(int)(12*d.S);
   if(free<Y+P(Head+12))height=Math.Max(Head+64,(int)(free/K));
  }
  Finish(height);
 }
 Btn Tile(string g,string t,Action a){return Make(Shape.Tile,g,t,a);}
 void Pair(Btn a,Btn b){float w=(WD-2*Pad-10)/2f;Put(a,Pad,0,w,58).Top=Y;Put(b,Pad+w+10,0,w,58).Top=Y;Y+=P(68);}
 void Go(string u){Close();Modules.OpenUri(u);}
 static string PowerLabel(){
  var p=Sys.Power;if(!p.Present)return "No battery";
  string percent=p.Percent+"%";
  if(p.Charging||p.Plugged)return percent+(p.Charging?" · AC +":" · AC");
  if(p.Minutes<=0)return percent;
  return percent+" · "+(p.Minutes/60)+":"+(p.Minutes%60).ToString("00");
 }
 void State(Btn b,string glyph,bool on,string text){if(b.Detail==text&&b.On==on&&b.Glyph_==glyph)return;b.Glyph_=glyph;b.On=on;b.Detail=text;b.AccessibleDescription=b==bat?Modules.BatteryText:text;Hint_(b,b.AccessibleDescription);b.Invalidate();}
 void Fill(){
  loading=true;if(level!=null){int v=(int)Math.Round(Sys.Volume*100);level.Set(v);volume.Text=Sys.Muted?"Muted":v+"%";volume.AccessibleName=Modules.VolumeText;string m=Sys.Muted?"Unmute":"Mute",g;bool dim;Modules.Glyph("#volume",out g,out dim);if(mute.Text!=m||mute.Glyph_!=g){mute.Text=mute.AccessibleName=m;mute.Glyph_=g;Hint_(mute,m);mute.Invalidate();}}
  bool wired=Sys.Wifi!=Link.Connected&&Sys.Wired;State(net,wired?Glyph.Wired:Glyph.Wifi,wired||Sys.Wifi==Link.Connected,wired?"Wired network":Sys.Wifi==Link.Connected?"Connected":Sys.Wifi==Link.Off?"Off":Sys.Wifi==Link.Disconnected?"Not connected":Sys.Wifi==Link.None?"No adapter":"Unavailable");
  State(bt,Glyph.Bluetooth,Sys.Bluetooth==Link.Connected,Sys.Bluetooth==Link.Connected?"On":Sys.Bluetooth==Link.Off?"Off":Sys.Bluetooth==Link.None?"No adapter":"Unavailable");
  string bg=Glyph.Power;bool x;if(Sys.Power.Present)Modules.Glyph("#battery",out bg,out x);State(bat,bg,Sys.Power.Present,PowerLabel());loading=false;
 }
 public override void Tick(){if(level==null||!level.Capture)Fill();}
}

class CalendarSheet:Sheet {
 const int WD=332;DateTime month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);readonly Label head;readonly Grid grid;
 static readonly CultureInfo en=CultureInfo.GetCultureInfo("en-US");static DayOfWeek First{get{return CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;}}
 public static DateTime GridStart(DateTime m,DayOfWeek first){var d=new DateTime(m.Year,m.Month,1);int back=((int)d.DayOfWeek-(int)first+7)%7;return d.AddDays(-back);}
 public static DateTime Shift(DateTime m,int n){long k=m.Year*12L+m.Month-1+n;k=Math.Max(1753*12L,Math.Min(9998*12L+11,k));return new DateTime((int)(k/12),(int)(k%12)+1,1);}
 class Grid:Control{
  public DateTime Month;public Font Strong;public float K;
  public Grid(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);SetStyle(ControlStyles.Selectable,false);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);var s=GridStart(Month,First);int cw=Width/7,ch=Height/7;var mid=TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding;
   for(int i=0;i<7;i++)Ui.Say(g,en.DateTimeFormat.GetShortestDayName((DayOfWeek)(((int)First+i)%7)),Font,Look.Sub,new Rectangle(i*cw,0,cw,ch),mid);
   for(int i=0;i<42;i++){var d=s.AddDays(i);bool t=d==DateTime.Today;var r=new Rectangle(i%7*cw,ch+i/7*ch,cw,ch);if(t){float q=Math.Min(cw,ch)-2*K;Ui.Fill(g,new RectangleF(r.X+(cw-q)/2,r.Y+(ch-q)/2,q,q),q/2,Look.Fill);}
    Ui.Say(g,d.Day.ToString(),t?Strong:Font,t?Look.OnFill:d.Month==Month.Month?Look.Text:Look.Mark,r,mid);}
  }
 }
 public CalendarSheet(IsleDock d):base(d,"Calendar",WD,Glyph.Calendar){
  Y=P(Look.Design=="midnight"?12:0);Line(DateTime.Today.ToString("dddd, d MMMM yyyy",en),true,Pad,0,20,8);
  head=Section("",Pad,WD-2*Pad-80);head.Height=P(32);head.Font=F(Faces.Strong,15);Y-=P(28);
  Put(Make(Shape.Icon,Glyph.Left,"Previous month",()=>Go(-1)),WD-Pad-66,0,32,32).Top=Y;Put(Make(Shape.Icon,Glyph.Right,"Next month",()=>Go(1)),WD-Pad-30,0,32,32).Top=Y;Y+=P(38);
  grid=Add(new Grid{Strong=Bold,K=K,Font=Body},Pad-4,WD-2*Pad+8,7*34,10);
  Row(Flat("Today",()=>{month=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);Fill();}),Flat("Notifications",()=>{Close();App.Key(78,true);},Glyph.Bell));
  Row(Flat("Date and time settings",()=>{Close();Modules.OpenUri("ms-settings:dateandtime");},Glyph.Settings));
  Fill();
  int height=0;
  if(d.Side==Edge.Top||d.Side==Edge.Bottom){
   int available=d.Side==Edge.Top?d.Monitor.Bounds.Bottom-d.Bottom:d.Top-d.Monitor.Bounds.Top;
   int free=available-2*(int)(12*d.S);
   if(free<Y+P(Head+12))height=Math.Max(Head+64,(int)(free/K));
  }
  Finish(height);
 }
 public string Head_{get{return head.Text;}}public string[] Days{get{var s=GridStart(month,First);return Enumerable.Range(0,42).Select(i=>s.AddDays(i).Day.ToString()).ToArray();}}
 public void Go(int n){month=Shift(month,n);Fill();}
 void Fill(){head.Text=month.ToString("MMMM yyyy",en);grid.Month=month;grid.AccessibleName=head.Text;grid.Invalidate();}
 public override object Keep(){return month;}public override void Restore(object o){if(o is DateTime){month=(DateTime)o;Fill();}}
 protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.PageUp||k==Keys.PageDown){Go(k==Keys.PageUp?-1:1);return true;}return base.ProcessCmdKey(ref m,k);}
 protected override void OnMouseWheel(MouseEventArgs e){Go(-Math.Sign(e.Delta));}
}
