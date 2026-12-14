using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Visual parts shared by all panels. Colours come from Look, sizes from the panel's display scale.
static class Glyph {
 public const string Add="",Close="",More="",Delete="",Undo="",Check="",Down="",Up="",Right="",Left="",Search="",Page="",Pin="",Unpin="",Play="\uF5B0",Pause="\uF8AE",Reset="",Skip="",
  Clock="",Note="",Settings="",Calendar="",Bell="",Wifi="",Wired="",Bluetooth="",Volume="",Mute="",Output="",Copy="",Clipboard="",Folder="",Open="",Shelf="",Spaces="",Tasks="",Bullets="",
  Palette="",Islands="",Display="",Keyboard="",Save="",Power="",Quick="",Window="",Exit="\uE7E8",Image="";
}
// Font names. If one is not installed, the next local font is used; nothing is downloaded.
static class Faces {
 [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern int AddFontResourceExW(string path,uint flags,IntPtr reserved);
 static readonly System.Drawing.Text.PrivateFontCollection local=new System.Drawing.Text.PrivateFontCollection();
 static FontFamily regular;
 static readonly string family=LoadFamily();
 public static Font Make(string name,float size,FontStyle style,GraphicsUnit unit){
  if(regular!=null&&name==family)return new Font(regular,size,style,unit);
  return new Font(name,size,style,unit);
 }
 public static Font Make(string name,float size,GraphicsUnit unit){return Make(name,size,FontStyle.Regular,unit);}
 static string LoadFamily(){
  string id=Environment.GetEnvironmentVariable("ISLES_FONT");
  if(id!="Manrope"&&id!="PlusJakartaSans"&&id!="Inter")return "Segoe UI";
  string name=id=="PlusJakartaSans"?"Plus Jakarta Sans":id;
  string file=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fonts",id+".ttf");
  try{
   if(System.IO.File.Exists(file)&&AddFontResourceExW(file,16,IntPtr.Zero)>0){
    local.AddFontFile(file);regular=local.Families.FirstOrDefault(f=>f.Name==name);
    if(regular!=null)return name;
   }
  }catch(ArgumentException){}catch(System.IO.IOException){}catch(ExternalException){}
  return "Segoe UI";
 }
 static bool Has(string n){using(var f=new Font(n,12,GraphicsUnit.Pixel))return f.Name.Equals(n,StringComparison.OrdinalIgnoreCase);}
 static readonly Dictionary<string,string> found=new Dictionary<string,string>();
 static string Pick(params string[] names){string r;if(found.TryGetValue(names[0],out r))return r;return found[names[0]]=names.FirstOrDefault(Has)??"Segoe UI";}
 public static string Body{get{return family;}}
 public static string Strong{get{return Pick("Segoe UI Variable Text Semibold","Segoe UI Semibold");}}
 public static string Display{get{return family;}}
 public static string Icon{get{return Pick("Segoe Fluent Icons","Segoe MDL2 Assets");}}
 // The note title and timer digits vary by theme.
 public static string NoteTitle{get{return Display;}}
 public static string Digits{get{return Look.Design=="orbit"?Pick("Bahnschrift SemiBold","Segoe UI Semibold"):Display;}}
}

static class Ui {
 public static void Smooth(Graphics g){g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;}
 public static void Fill(Graphics g,RectangleF r,float radius,Color c){if(r.Width<=0||r.Height<=0)return;using(var b=new SolidBrush(c))using(var p=IsleDock.Round(r,radius*2))g.FillPath(b,p);}
 public static void Outline(Graphics g,RectangleF r,float radius,Color c,float w){r.Inflate(-w/2,-w/2);if(r.Width<=0||r.Height<=0)return;using(var q=new Pen(c,w))using(var p=IsleDock.Round(r,radius*2))g.DrawPath(q,p);}
 public const TextFormatFlags One=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
 // No ellipsis flag when measuring; with it, Windows reports the text as shorter than it is.
 public static int Wide(Graphics g,string t,Font f){var x=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding;return (g==null?TextRenderer.MeasureText(t,f,Size.Empty,x):TextRenderer.MeasureText(g,t,f,Size.Empty,x)).Width;}
 public static void Say(Graphics g,string t,Font f,Color c,Rectangle r,TextFormatFlags x=TextFormatFlags.Left|TextFormatFlags.NoPadding){
  // The shape smoothing setting thins text, so text is drawn with Windows' own font smoothing.
  var h=g.TextRenderingHint;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;TextRenderer.DrawText(g,t,f,r,c,One|x|TextFormatFlags.PreserveGraphicsTranslateTransform);g.TextRenderingHint=h;
 }
 // Description for an empty box. Windows' own hint is too faint to read in the dark theme.
 public static void Cue(TextBox b,string t){if(b.TextLength>0||t=="")return;using(var g=Graphics.FromHwnd(b.Handle))TextRenderer.DrawText(g,t,b.Font,new Rectangle(1,0,b.Width-1,b.Height),Look.Sub,b.BackColor,TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);}
 static readonly StringFormat mid=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap|StringFormatFlags.NoClip};
 public static void Transport(Graphics g,bool pause,Color color,float x,float y,float size){
  using(var b=new SolidBrush(color)){
   float h=size*.5f;
   if(pause){g.FillRectangle(b,x-h*.8f,y-h,h*.5f,size);g.FillRectangle(b,x+h*.3f,y-h,h*.5f,size);}
   else g.FillPolygon(b,new[]{new PointF(x-h*.65f,y-h),new PointF(x+h*1.05f,y),new PointF(x-h*.65f,y+h)});
  }
 }
 public static void CenterInk(Graphics g,string s,Font f,Color color,float x,float y){
  using(var path=new GraphicsPath())using(var matrix=new Matrix())using(var b=new SolidBrush(color)){
   path.AddString(s,f.FontFamily,(int)f.Style,f.Size,PointF.Empty,StringFormat.GenericTypographic);
   if(path.PointCount==0)return;var r=path.GetBounds();matrix.Translate(x-r.Left-r.Width/2,y-r.Top-r.Height/2);path.Transform(matrix);g.FillPath(b,path);
  }
 }
 public static void Icon(Graphics g,string s,Font f,Color c,RectangleF r){
  if(s==Glyph.Play||s==Glyph.Pause){Transport(g,s==Glyph.Pause,c,r.X+r.Width/2,r.Y+r.Height/2,f.Size*.8f);return;}using(var b=new SolidBrush(c))g.DrawString(s,f,b,r,mid);}
 // Each digit is drawn in a cell of the same width, so the timer does not jitter as seconds change.
 static float Cell(Graphics g,Font f){return g.MeasureString("0",f,999,StringFormat.GenericTypographic).Width;}
 public static float DigitWidth(Graphics g,string t,Font f){float w=Cell(g,f),n=0;foreach(char c in t)n+=c==':'?w*.5f:w;return n;}
 public static void Digits(Graphics g,string t,Font f,Color col,float x,float cy){
  float w=Cell(g,f),h=f.GetHeight(g);using(var b=new SolidBrush(col))foreach(char c in t){float q=c==':'?w*.5f:w;g.DrawString(c.ToString(),f,b,new RectangleF(x-w,cy-h/2-(c==':'?h*.05f:0),q+2*w,h),mid);x+=q;}
 }
 public static Color Under(Control c){return c.Parent==null?Look.Back:c.Parent.BackColor;}
 // Keyboard focus is visible only while navigating with the keyboard.
 public static void Focus(Graphics g,Rectangle r,float radius,float k){Outline(g,r,radius,Look.Text,2*k);}
 [DllImport("user32.dll",EntryPoint="SendMessageW")] public static extern IntPtr Send(IntPtr h,int m,IntPtr w,IntPtr l);
}

// Label: drawn with the same smoothing as other text.
class Words:Label {
 public Words(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);UseMnemonic=false;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(BackColor.A<255?Ui.Under(this):BackColor);var a=TextAlign;var x=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
  x|=a==ContentAlignment.MiddleRight?TextFormatFlags.Right:a==ContentAlignment.MiddleCenter?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left;if(a!=ContentAlignment.TopLeft)x|=TextFormatFlags.VerticalCenter;x|=AutoEllipsis||Height<Font.Height*2?TextFormatFlags.SingleLine:TextFormatFlags.WordBreak;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Look.Mark,x);
 }
}
class Flat_:Panel{public Flat_(){DoubleBuffered=true;BackColor=Look.Back;}}

enum Shape{Quiet,Main,Icon,Round,RoundMain,Tile,Row}
class Btn:Button {
 public string Glyph_="",Detail="";public Shape Style_;public bool On,IconOnly;public float K=1;public Font Icons,Small;public Color Bg=Color.Empty;bool over,down;Color Base_{get{return Bg.IsEmpty?Ui.Under(this):Bg;}}
 public Btn(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);UseMnemonic=false;Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){over=false;base.OnMouseLeave(e);Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){down=e.Button==MouseButtons.Left;base.OnMouseDown(e);Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){down=false;base.OnMouseUp(e);if(!IsDisposed)Invalidate();}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space){down=true;Invalidate();}base.OnKeyDown(e);}
 protected override void OnKeyUp(KeyEventArgs e){down=false;base.OnKeyUp(e);if(!IsDisposed)Invalidate();}
 protected override void OnPaintBackground(PaintEventArgs e){}
 // Tests only: hover and pressed appearance without a mouse.
 public void Pose(bool o,bool d){over=o;down=d;Invalidate();}
 bool Strong{get{return Style_==Shape.Main||Style_==Shape.RoundMain;}}
 bool Bare{get{return Style_==Shape.Icon||Style_==Shape.Row;}}
 protected Color Ground{get{
  if(!Enabled)return Strong?Look.Track:Bare?(Base_):Look.Card;
  if(Strong)return down?Look.Mix(Look.Fill,Color.Black,.18):over?Look.Mix(Look.Fill,Look.Light?Color.Black:Color.White,.1):Look.Fill;
  if(down)return Look.Mix(Look.Active,Look.Text,.06);if(On&&Style_!=Shape.Tile)return Look.Active;if(over)return Look.Hover;return Bare?(Base_):Look.Card;}}
 protected Color Ink{get{return !Enabled?Look.Mark:Strong?Look.OnFill:Look.Text;}}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Base_);Ui.Smooth(g);var r=ClientRectangle;bool round=Style_==Shape.Round||Style_==Shape.RoundMain;float rad=round?Height/2f:Math.Min(Height/2f,10*K);
  Ui.Fill(g,r,rad,Ground);if(!Bare&&!Strong)Ui.Outline(g,r,rad,Look.Edge,Math.Max(1,K));
  if(Focused&&ShowFocusCues)Ui.Focus(g,r,rad,K);Face(g);
 }
 protected virtual void Face(Graphics g){
  int p=(int)(12*K);var r=ClientRectangle;
  if(Style_==Shape.Tile){
   Ui.Icon(g,Glyph_,Icons,Enabled&&On?Look.Accent:Enabled?Look.Sub:Look.Mark,new RectangleF(0,0,44*K,Height));int x=(int)(44*K);
   Ui.Say(g,Text,Font,Ink,new Rectangle(x,(int)(Height/2-19*K),r.Width-x-p/2,(int)(19*K)));Ui.Say(g,Detail,Small,Enabled?Look.Sub:Look.Mark,new Rectangle(x,Height/2,r.Width-x-p/2,(int)(18*K)));return;
  }
  if(IconOnly||Style_==Shape.Icon||Style_==Shape.Round||Style_==Shape.RoundMain){Ui.Icon(g,Glyph_,Icons,Ink,r);return;}
  if(Glyph_!=""){
   int tw=Ui.Wide(g,Text,Font),iw=(int)(16*K),gap=(int)(7*K);int x=Style_==Shape.Row?p:Math.Max(p/2,(Width-tw-iw-gap)/2);
   Ui.Icon(g,Glyph_,Icons,Ink,new RectangleF(x,0,iw,Height));Ui.Say(g,Text,Font,Ink,new Rectangle(x+iw+gap,0,Width-x-iw-gap-p/3,Height));return;
  }
  Ui.Say(g,Text,Font,Ink,Rectangle.Inflate(r,-p/3,0),TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
 }
}

class Toggle:CheckBox {
 public float K=1;bool over;
 public Toggle(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);UseMnemonic=false;AutoSize=false;Cursor=Cursors.Hand;}
 protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){over=false;base.OnMouseLeave(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);float w=38*K,h=20*K,x=Width-w-3*K,y=(Height-h)/2;var r=new RectangleF(x,y,w,h);
  Ui.Fill(g,r,h/2,!Enabled?Look.Card:Checked?Look.Fill:over?Look.Hover:Look.Card);if(!Checked||!Enabled)Ui.Outline(g,r,h/2,Look.Mark,1.4f*K);
  float d=(Checked?14:12)*K;using(var b=new SolidBrush(!Enabled?Look.Mark:Checked?Look.OnFill:Look.Sub))g.FillEllipse(b,Checked?x+w-d-3*K:x+4*K,y+(h-d)/2,d,d);
  Ui.Say(g,Text,Font,Enabled?Look.Text:Look.Mark,new Rectangle(0,0,(int)(x-8*K),Height));if(Focused&&ShowFocusCues)Ui.Outline(g,RectangleF.Inflate(r,3*K,3*K),h/2+3*K,Look.Text,2*K);
 }
}

// Horizontal slider: mouse, arrows, Page Up/Down, Home/End.
class Slider:Control {
 public int Min,Max=100,Step=1;public float K=1;int v;bool over;public event Action Changed;
 public Slider(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);TabStop=true;AccessibleRole=AccessibleRole.Slider;Cursor=Cursors.Hand;}
 public int Value{get{return v;}set{int n=Math.Max(Min,Math.Min(Max,value));if(n==v)return;v=n;Invalidate();if(Changed!=null)Changed();}}
 public void Set(int n){v=Math.Max(Min,Math.Min(Max,n));Invalidate();}
 float Knob{get{return 9*K;}}
 float At{get{return Knob+(Width-2*Knob)*(Max==Min?0:(v-Min)/(float)(Max-Min));}}
 void Pull(int x){double n=(x-Knob)/Math.Max(1,Width-2*Knob)*(Max-Min);Value=Min+(int)Math.Round(n/Step)*Step;}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Capture=true;Pull(e.X);}base.OnMouseDown(e);}
 protected override void OnMouseMove(MouseEventArgs e){if(Capture&&e.Button==MouseButtons.Left)Pull(e.X);base.OnMouseMove(e);}
 protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();}protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||k==Keys.Up||k==Keys.Down||base.IsInputKey(k);}
 public void Press(Keys k){OnKeyDown(new KeyEventArgs(k));}
 protected override void OnKeyDown(KeyEventArgs e){
  int big=Math.Max(Step,(Max-Min)/10);var k=e.KeyCode;if(k==Keys.Left||k==Keys.Down)Value-=Step;else if(k==Keys.Right||k==Keys.Up)Value+=Step;else if(k==Keys.PageDown)Value-=big;else if(k==Keys.PageUp)Value+=big;else if(k==Keys.Home)Value=Min;else if(k==Keys.End)Value=Max;else{base.OnKeyDown(e);return;}e.Handled=true;
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);float y=Height/2f,h=4*K,x=At;Ui.Fill(g,new RectangleF(Knob,y-h/2,Width-2*Knob,h),h/2,Look.Track);if(Enabled)Ui.Fill(g,new RectangleF(Knob,y-h/2,x-Knob,h),h/2,Look.Accent);
  float r=(over||Capture?8:7)*K;using(var b=new SolidBrush(Enabled?Look.Accent:Look.Mark))g.FillEllipse(b,x-r,y-r,2*r,2*r);using(var b=new SolidBrush(Look.Back))g.FillEllipse(b,x-r*.42f,y-r*.42f,r*.84f,r*.84f);
  if(Focused&&ShowFocusCues)Ui.Focus(g,ClientRectangle,6*K,K);
 }
 class Acc:ControlAccessibleObject{Slider s;public Acc(Slider o):base(o){s=o;}public override string Value{get{return s.Value.ToString();}set{int n;if(int.TryParse(value,out n))s.Value=n;}}}
 protected override AccessibleObject CreateAccessibilityInstance(){return new Acc(this);}
}

class Hinted:TextBox{public string Hint="";protected override void WndProc(ref Message m){base.WndProc(ref m);if(m.Msg==0xF)Ui.Cue(this,Hint);}}
// Single-line box with a rounded background. The actual text box stays inside, where screen readers can see it.
class Field:Flat_ {
 public readonly TextBox Box;public readonly float K;readonly Font icons;readonly string glyph;
 public Field(float k,Font f,string icon,Font ic,string hint){
  K=k;glyph=icon;icons=ic;Box=new Hinted{Hint=hint,BorderStyle=BorderStyle.None,BackColor=Look.Card,ForeColor=Look.Text,Font=f};Controls.Add(Box);Cursor=Cursors.IBeam;MouseDown+=(s,e)=>Box.Focus();
  Box.GotFocus+=(s,e)=>Invalidate();Box.LostFocus+=(s,e)=>Invalidate();
 }
 protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);if(Box==null)return;int x=(int)((glyph==""?8:34)*K);Box.SetBounds(x,(Height-Box.PreferredHeight)/2+1,Math.Max(4,Width-x-(int)(8*K)),Box.PreferredHeight);}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);Ui.Fill(g,ClientRectangle,9*K,Look.Card);Ui.Outline(g,ClientRectangle,9*K,Box.Focused?Look.Accent:Look.Edge,(Box.Focused?1.6f:1)*K);if(glyph!="")Ui.Icon(g,glyph,icons,Look.Sub,new RectangleF(8*K,0,20*K,Height));
 }
}

// Name, slider and an editable exact value on one line.
class Num:Flat_ {
 public readonly Slider Bar;readonly Field f;readonly Font font;public readonly int Min,Max;int v;bool own;public event Action Changed;
 public Num(float k,string name,int now,int min,int max,int step,Font body,Font icons){
  font=body;Min=min;Max=max;AccessibleName=name;v=Math.Max(min,Math.Min(max,now));Bar=new Slider{K=k,Min=min,Max=max,Step=step,AccessibleName=name};Bar.Set(v);f=new Field(k,body,"",icons,"");f.Box.AccessibleName=name+", value";f.Box.TextAlign=HorizontalAlignment.Center;f.Box.MaxLength=4;f.Box.Text=v.ToString();Controls.Add(Bar);Controls.Add(f);
  Bar.Changed+=()=>{if(!own)Value=Bar.Value;};f.Box.LostFocus+=(s,e)=>Read();f.Box.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){Read();e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){Read();Value=v+(e.KeyCode==Keys.Up?step:-step);e.SuppressKeyPress=true;}};
 }
 // Invalid text reverts to the old value; out-of-range values are moved to the limit.
 void Read(){int n;if(int.TryParse(f.Box.Text.Trim(),out n))Value=n;f.Box.Text=v.ToString();}
 public string Typed{get{return f.Box.Text;}set{f.Box.Text=value;Read();}}
 public int Value{get{return v;}set{int n=Math.Max(Min,Math.Min(Max,value));own=true;Bar.Set(n);own=false;f.Box.Text=n.ToString();if(n==v)return;v=n;if(Changed!=null)Changed();}}
 protected override void OnLayout(LayoutEventArgs e){base.OnLayout(e);if(f==null)return;float k=Bar.K;int w=(int)(54*k),s=(int)(Width*.46);f.SetBounds(Width-w,(int)(2*k),w,Height-(int)(4*k));Bar.SetBounds(s,0,Width-w-s-(int)(8*k),Height);}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);Ui.Say(e.Graphics,AccessibleName,font,Look.Text,new Rectangle(0,0,(int)(Width*.46)-4,Height));}
}

// Dropdown: opens a themed menu; the up and down arrows change the value without opening it.
class Choice:Btn {
 public string[] Items=new string[0];int at=-1;public event Action Changed;
 public Choice(){AccessibleRole=AccessibleRole.ComboBox;}
 public int SelectedIndex{get{return at;}set{if(value==at||value<0||value>=Items.Length)return;at=value;Text=Items[at];Invalidate();if(Changed!=null)Changed();}}
 public void Set(string[] t,int n){Items=t;at=Math.Max(0,Math.Min(t.Length-1,n));Text=t.Length==0?"":t[at];}
 protected override bool IsInputKey(Keys k){return k==Keys.Up||k==Keys.Down||base.IsInputKey(k);}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.F4||e.Alt&&e.KeyCode==Keys.Down){Drop();e.Handled=true;}else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){SelectedIndex=at+(e.KeyCode==Keys.Down?1:-1);e.Handled=true;}else base.OnKeyDown(e);}
 protected override void OnClick(EventArgs e){base.OnClick(e);Drop();}
 public Menu_ Drop(){
  var m=new Menu_(K);for(int i=0;i<Items.Length;i++){int n=i;m.Items.Add(new ToolStripMenuItem(Items[i].Replace("&","&&"),null,(s,a)=>SelectedIndex=n){Checked=i==at});}
  m.Later();m.Ready();m.MinimumSize=new Size(Width,0);m.Show(this,new Point(0,Height+(int)(4*K)));return m;
 }
 protected override void Face(Graphics g){int p=(int)(12*K);Ui.Say(g,Text,Font,Ink,new Rectangle(p,0,Width-p-(int)(30*K),Height));Ui.Icon(g,Glyph.Down,Icons,Enabled?Look.Sub:Look.Mark,new RectangleF(Width-28*K,0,22*K,Height));}
 class Acc:ButtonBaseAccessibleObject{Choice c;public Acc(Choice o):base(o){c=o;}public override string Value{get{return c.Text;}set{}}}
 protected override AccessibleObject CreateAccessibilityInstance(){return new Acc(this);}
}

// Thin scroll bar. It has no timer; it is drawn when the content it is attached to changes.
class Bar:Control {
 public Func<int[]> State=()=>new[]{0,1,1};public Action<int> Go=n=>{};public float K=1;bool over;int grab=-1;int[] last=new int[3]; // position, visible, total
 public Bar(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);SetStyle(ControlStyles.Selectable,false);TabStop=false;AccessibleRole=AccessibleRole.ScrollBar;AccessibleName="Scroll";}
 public bool Needed{get{var s=State();return s[2]>s[1];}}
 public void Sync(){var s=State();if(s.SequenceEqual(last))return;last=s;bool n=s[2]>s[1];if(n!=shown){shown=n;Visible=n;}Invalidate();}
 bool shown=true;
 RectangleF Thumb{get{var s=State();float h=Math.Min(Height,Math.Max(24*K,Height*s[1]/(float)Math.Max(1,s[2]))),t=(Height-h)*s[0]/Math.Max(1,s[2]-s[1]);return new RectangleF(0,Math.Max(0,Math.Min(Height-h,t)),Width,h);}}
 protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();}protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();}
 void Pull(int y){var s=State();var t=Thumb;Go((int)Math.Round((y-grab)/Math.Max(1,Height-t.Height)*(s[2]-s[1])));Sync();}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;var t=Thumb;grab=t.Contains(1,e.Y)?e.Y-(int)t.Top:(int)t.Height/2;Capture=true;Pull(e.Y);}
 protected override void OnMouseMove(MouseEventArgs e){if(grab>=0&&Capture)Pull(e.Y);}
 protected override void OnMouseUp(MouseEventArgs e){grab=-1;Capture=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);if(!Needed)return;var t=Thumb;float w=(over||grab>=0?6:4)*K;Ui.Fill(g,new RectangleF(Width-w,t.Top,w,t.Height),w/2,over||grab>=0?Look.Sub:Look.Mark);}
}

// Row list: the keyboard and screen reader support of the Windows list box, with custom drawing and a thin scroll bar.
class Rows:ListBox {
 public Action<Graphics,Rectangle,int> Paint_;public Func<int,string> Name_=i=>"";public string Empty="";public float K=1;public readonly Bar Scroll=new Bar();int hot=-1,top=-1,seen=-1;
 public Rows(int h){DrawMode=DrawMode.OwnerDrawFixed;ItemHeight=h;BackColor=Look.Back;ForeColor=Look.Text;BorderStyle=BorderStyle.None;IntegralHeight=false;Scroll.State=()=>new[]{IsHandleCreated?TopIndex:0,Math.Max(1,ClientSize.Height/ItemHeight),Items.Count};Scroll.Go=n=>TopIndex=Math.Max(0,n);}
 protected override CreateParams CreateParams{get{var c=base.CreateParams;c.Style&=~0x200000;return c;}}
 protected override void OnDrawItem(DrawItemEventArgs e){
  if(e.Index<0||e.Index>=Items.Count||e.Bounds.Height<1||e.Bounds.Width<1)return;bool on=(e.State&DrawItemState.Selected)!=0;var b=e.Bounds;
  using(var buf=BufferedGraphicsManager.Current.Allocate(e.Graphics,b)){
   var g=buf.Graphics;g.Clear(BackColor);Ui.Smooth(g);var r=new RectangleF(b.X,b.Y+1,b.Width,b.Height-2);
   if(on||e.Index==hot)Ui.Fill(g,r,9*K,on?Look.Active:Look.Hover);
   if(on&&Focused&&ShowFocusCues)Ui.Focus(g,Rectangle.Round(r),9*K,K);Paint_(g,b,e.Index);buf.Render(e.Graphics);
  }
 }
 void Hot(int i){if(i==hot)return;int o=hot;hot=i;foreach(int n in new[]{o,i})if(n>=0&&n<Items.Count)Invalidate(GetItemRectangle(n));}
 protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);int i=IndexFromPoint(e.Location);Hot(i>=0&&i<Items.Count&&GetItemRectangle(i).Contains(e.Location)?i:-1);}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);Hot(-1);}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x20A){int n=Math.Max(1,Math.Min(3,SystemInformation.MouseWheelScrollLines));TopIndex=Math.Max(0,TopIndex-Math.Sign((short)((long)m.WParam>>16))*n);Scroll.Sync();return;}
  base.WndProc(ref m);
  if(m.Msg==0xF){if(top!=TopIndex||seen!=Items.Count){top=TopIndex;seen=Items.Count;Scroll.Sync();}if(Items.Count==0&&Empty!="")using(var g=Graphics.FromHwnd(Handle))Nothing(g);}
 }
 void Nothing(Graphics g){
  var r=Rectangle.Inflate(ClientRectangle,-(int)(10*K),-(int)(8*K));
  if(r.Width<1||r.Height<1)return;
  const TextFormatFlags flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
  int height=TextRenderer.MeasureText(g,Empty,Font,new Size(r.Width,0),flags).Height;
  if(r.Height>height+80*K&&r.Width>90*K){
   Ui.Smooth(g);float x=ClientSize.Width/2f,y=(ClientSize.Height-height-68*K)/2f;
   string icon=AccessibleName=="Results"?Glyph.Search:AccessibleName=="Copied items"?Glyph.Clipboard:AccessibleName=="Files on the shelf"?Glyph.Shelf:AccessibleName=="Saved workspaces"?Glyph.Spaces:Glyph.Note;
   var tile=new RectangleF(x-24*K,y+4*K,48*K,48*K);
   Ui.Fill(g,tile,15*K,Look.Mix(Look.Back,Look.Mint,.12));
   Ui.Outline(g,tile,15*K,Look.Mix(Look.Back,Look.Mint,.32),K);
   using(var f=Faces.Make(Faces.Icon,24*K,GraphicsUnit.Pixel))Ui.CenterInk(g,icon,f,Look.Mint,x,y+28*K);
   using(var brush=new SolidBrush(Look.Lilac)){
    g.FillEllipse(brush,x-36*K,y+15*K,4*K,4*K);g.FillEllipse(brush,x+30*K,y+38*K,5*K,5*K);
   }
   r.Y=(int)(y+64*K);r.Height=height+(int)(6*K);
  }
  TextRenderer.DrawText(g,Empty,Font,r,Look.Sub,BackColor,flags);
 }
 // select -2: no row is selected.
 public void Fill(int n,int select){int t=IsHandleCreated?TopIndex:0;BeginUpdate();Items.Clear();for(int i=0;i<n;i++)Items.Add(Name_(i));EndUpdate();if(n>0){if(select>-2)SelectedIndex=Math.Max(0,Math.Min(select,n-1));if(IsHandleCreated&&t>0)TopIndex=Math.Min(t,n-1);}Invalidate();Scroll.Sync();}
 public void Line(Graphics g,string t,Rectangle r,Color c,Font f){Ui.Say(g,t,f??Font,c,r);}
}

// Top tabs: those that do not fit scroll with the wheel, arrows and selection.
class Tabs:Control {
 public string[] Items=new string[0];public float K=1;public Font Icons;public bool Pills,Even;int at,off,hot=-1;public event Action<int> Picked;
 public Tabs(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);TabStop=true;AccessibleRole=AccessibleRole.PageTabList;Cursor=Cursors.Hand;}
 public int SelectedIndex{get{return at;}}public bool Overflow{get{var e=Edges();return e[Items.Length]>Width;}}
 public void Set(string[] t,int n){Items=t;at=n;Seen();}
 int[] Edges(){var e=new int[Items.Length+1];for(int i=0;i<Items.Length;i++){if(Even){e[i+1]=(i+1)*Width/Items.Length;continue;}e[i+1]=e[i]+Math.Min((int)(180*K),Ui.Wide(null,Items[i],Font)+(int)((Icons!=null?50:24)*K));}return e;}
 void Seen(){var e=Edges();int max=Math.Max(0,e[Items.Length]-Width);if(at>=0&&at<Items.Length){if(e[at]-off<0)off=e[at];else if(e[at+1]-off>Width)off=e[at+1]-Width;}off=Math.Max(0,Math.Min(off,max));Invalidate();}
 public Rectangle Box(int i){var e=Edges();return new Rectangle(e[i]-off,0,e[i+1]-e[i],Height);}
 int Hit(int x){var e=Edges();for(int i=0;i<Items.Length;i++)if(x+off>=e[i]&&x+off<e[i+1])return i;return -1;}
 public void Pick(int i){if(i<0||i>=Items.Length||i==at)return;at=i;Seen();if(Picked!=null)Picked(i);}
 protected override void OnResize(EventArgs e){base.OnResize(e);Seen();}
 protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();Pick(Hit(e.X));}}
 protected override void OnMouseMove(MouseEventArgs e){int h=Hit(e.X);if(h!=hot){hot=h;Invalidate();}}
 protected override void OnMouseLeave(EventArgs e){hot=-1;Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){var w=Edges();off=Math.Max(0,Math.Min(off-Math.Sign(e.Delta)*(int)(90*K),Math.Max(0,w[Items.Length]-Width)));Invalidate();var h=e as HandledMouseEventArgs;if(h!=null)h.Handled=true;}
 protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||base.IsInputKey(k);}
 public void Press(Keys k){OnKeyDown(new KeyEventArgs(k));}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Left)Pick(at-1);else if(e.KeyCode==Keys.Right)Pick(at+1);else if(e.KeyCode==Keys.Home)Pick(0);else if(e.KeyCode==Keys.End)Pick(Items.Length-1);else{base.OnKeyDown(e);return;}e.Handled=true;}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);if(!Pills)using(var p=new Pen(Look.Edge,Math.Max(1,K)))g.DrawLine(p,0,Height-1.5f*K,Width,Height-1.5f*K);
  for(int i=0;i<Items.Length;i++){
   var r=Box(i);if(r.Right<0||r.Left>Width)continue;bool on=i==at;var q=new RectangleF(r.X+1,r.Y+(Pills?1:3*K),r.Width-2,r.Height-(Pills?2:8*K));if(Pills&&on||i==hot)Ui.Fill(g,q,9*K,on&&Pills?Look.Active:Look.Hover);
   var ink=on?Look.Text:Look.Sub;int x=r.X+(int)(10*K);
   if(Even)Ui.Say(g,Items[i],Font,ink,r,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
   else{if(Icons!=null){Ui.Icon(g,Glyph.Page,Icons,on?Look.Accent:ink,new RectangleF(x,0,16*K,Height-2*K));x+=(int)(24*K);}Ui.Say(g,Items[i],Font,ink,new Rectangle(x,0,r.Right-x-(int)(6*K),(int)(Height-2*K)));}
   if(!Pills&&on)Ui.Fill(g,new RectangleF(r.X+2,Height-3*K,r.Width-4,3*K),1.5f*K,Look.Accent);if(on&&Focused&&ShowFocusCues)Ui.Focus(g,Rectangle.Round(q),9*K,K);
  }
 }
 class Part:AccessibleObject{
  Tabs t;int i;public Part(Tabs o,int n){t=o;i=n;}public override string Name{get{return i<t.Items.Length?t.Items[i]:"";}set{}}public override AccessibleRole Role{get{return AccessibleRole.PageTab;}}public override AccessibleObject Parent{get{return t.AccessibilityObject;}}
  public override AccessibleStates State{get{return AccessibleStates.Selectable|(i==t.at?AccessibleStates.Selected:0);}}public override Rectangle Bounds{get{return t.RectangleToScreen(t.Box(i));}}public override string DefaultAction{get{return "Select";}}public override void DoDefaultAction(){t.Pick(i);}
 }
 class Acc:ControlAccessibleObject{Tabs t;public Acc(Tabs o):base(o){t=o;}public override int GetChildCount(){return t.Items.Length;}public override AccessibleObject GetChild(int i){return i>=0&&i<t.Items.Length?new Part(t,i):null;}public override AccessibleObject GetSelected(){return GetChild(t.at);}}
 protected override AccessibleObject CreateAccessibilityInstance(){return new Acc(this);}
}

// Themed tooltip.
class Tip:ToolTip {
 readonly Font font;
 public Tip(float k,bool dock=false){
  InitialDelay=350;ReshowDelay=80;OwnerDraw=true;font=dock?Faces.Make(Faces.Strong,Math.Max(13,14*k),GraphicsUnit.Pixel):Faces.Make(Faces.Body,12*k,GraphicsUnit.Pixel);
  Popup+=(s,e)=>{var z=TextRenderer.MeasureText(GetToolTip(e.AssociatedControl),font,new Size((int)(320*k),0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);e.ToolTipSize=new Size(z.Width+(int)((dock?24:14)*k),z.Height+(int)((dock?16:10)*k));};
  Draw+=(s,e)=>{using(var b=new SolidBrush(Look.Card))e.Graphics.FillRectangle(b,e.Bounds);using(var p=new Pen(dock?Look.Accent:Look.Edge))e.Graphics.DrawRectangle(p,0,0,e.Bounds.Width-1,e.Bounds.Height-1);TextRenderer.DrawText(e.Graphics,e.ToolTipText,font,Rectangle.Inflate(e.Bounds,-(int)((dock?12:7)*k),-(int)((dock?8:5)*k)),Look.Text,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);};
 }
 protected override void Dispose(bool d){base.Dispose(d);if(d)font.Dispose();}
}

// ---- Menus ----
class MenuPaint:ToolStripProfessionalRenderer {
 class T:ProfessionalColorTable{public override Color ToolStripDropDownBackground{get{return Look.Back;}}public override Color MenuBorder{get{return Look.Back;}}public override Color ImageMarginGradientBegin{get{return Look.Back;}}public override Color ImageMarginGradientMiddle{get{return Look.Back;}}public override Color ImageMarginGradientEnd{get{return Look.Back;}}}
 readonly float k;readonly Font icons;public MenuPaint(float K,Font i):base(new T()){RoundedEdges=false;k=K;icons=i;}
 protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
  var g=e.Graphics;Ui.Smooth(g);if(e.Item.Selected&&e.Item.Enabled||e.Item.Pressed)Ui.Fill(g,new RectangleF(5*k,1,e.Item.Width-10*k,e.Item.Height-2),7*k,Look.Hover);
  var t=e.Item as ToolStripMenuItem;string s=e.Item.Tag as string;if(t!=null&&t.Checked)Ui.Icon(g,Glyph.Check,icons,Look.Accent,new RectangleF(10*k,0,20*k,e.Item.Height));else if(s!=null)Ui.Icon(g,s,icons,e.Item.Enabled?Look.Text:Look.Mark,new RectangleF(10*k,0,20*k,e.Item.Height));
 }
 protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){Ui.Say(e.Graphics,e.Text.Replace("&&","&"),e.TextFont,e.Item.Enabled?Look.Text:Look.Sub,new Rectangle(e.TextRectangle.X,0,Math.Max(e.TextRectangle.Width,e.Item.Width-e.TextRectangle.X-(int)(12*k)),e.Item.Height-(int)(2*k)));}
 protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){Ui.Smooth(e.Graphics);Ui.Icon(e.Graphics,Glyph.Right,icons,Look.Sub,e.ArrowRectangle);}
 protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){}
 protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){using(var p=new Pen(Look.Edge))e.Graphics.DrawLine(p,12*k,e.Item.Height/2,e.Item.Width-12*k,e.Item.Height/2);}
 protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
 protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){}
}
class Menu_:ContextMenuStrip {
 readonly Font font,icons;readonly float k;Fade fade;Mon mon;
 public Menu_(float K){k=K;font=Faces.Make(Faces.Body,14*k,GraphicsUnit.Pixel);icons=new Font(Faces.Icon,14*k,GraphicsUnit.Pixel);Dress(this);}
 void Dress(ToolStripDropDown d){
  d.Renderer=new MenuPaint(k,icons);d.Font=font;d.ForeColor=Look.Text;d.BackColor=Look.Back;d.ImageScalingSize=new Size((int)(18*k),(int)(18*k));
  d.HandleCreated+=(s,e)=>{int round=2,edge=Look.Edge.R|Look.Edge.G<<8|Look.Edge.B<<16;Native.DwmSetWindowAttribute(d.Handle,33,ref round,4);Native.DwmSetWindowAttribute(d.Handle,34,ref edge,4);};
 }
 public ToolStripMenuItem Put(string icon,string text,Action a){var i=new ToolStripMenuItem(text,null,(s,e)=>a()){Tag=icon};Items.Add(i);return i;}
 // After items are added and before showing: spacing and submenus.
 public void Ready(){Space(this);}
 void Space(ToolStripDropDown d){foreach(ToolStripItem i in d.Items){var m=i as ToolStripMenuItem;if(m==null)continue;m.Padding=new Padding((int)(4*k),(int)(5*k),(int)(4*k),(int)(5*k));if(m.HasDropDownItems){Dress(m.DropDown);Space(m.DropDown);}}}
 // Disposes itself when closed.
 public void Later(){Closed+=(s,a)=>{var c=App.Docks.Count>0&&App.Docks[0].IsHandleCreated?(Control)App.Docks[0]:null;if(c!=null)c.BeginInvoke(new Action(Dispose));};}
 public void Animate(Mon m){if(!Look.Motion)return;mon=m;Opacity=.02;}
 protected override void OnOpened(EventArgs e){base.OnOpened(e);if(mon!=null&&fade==null)fade=new Fade(mon.Device,Handle,130,t=>Opacity=Math.Max(.02,t));}
 protected override void WndProc(ref Message m){if(m.Msg==Pacer.Frame){if(fade!=null&&!fade.Step()){fade.Dispose();fade=null;mon=null;}return;}base.WndProc(ref m);}
 protected override void Dispose(bool d){base.Dispose(d);if(d){if(fade!=null)fade.Dispose();fade=null;font.Dispose();icons.Dispose();}}
}

// Short one-time transition. Advances with the display's own refresh and releases its thread when done. Closing does not wait.
class Fade:IDisposable {
 readonly Pacer pacer;readonly Stopwatch w=Stopwatch.StartNew();readonly double ms;readonly Action<double> set;bool gone;
 public static int Live,Steps; // tests only
 public Fade(string device,IntPtr h,double length,Action<double> a){ms=length/Prefs.Speed;set=a;pacer=new Pacer(device,h);pacer.Start();Live++;}
 public bool Step(){double t=Math.Min(1,w.Elapsed.TotalMilliseconds/ms);Steps++;set(1-Math.Pow(1-t,3));pacer.Done();return t<1;}
 public void Dispose(){if(gone)return;gone=true;Live--;pacer.Dispose();}
}

// Transparent window under the panel: soft corners, thin border and shadow. Lets clicks through and takes no focus.
class Shade:Form {
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x080800A8;return cp;}}
 public Shade(){FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;}
 Surface s;int M;public bool Drawn{get{return s!=null;}}
 public void Draw(Size body,float radius,float k){
  M=(int)(18*k);Free();s=new Surface(new Size(body.Width+2*M,body.Height+2*M));var g=s.G;g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.Half;
  var r=new RectangleF(M,M,body.Width,body.Height);
  // The middle part under the body is not painted in the shadow layers; the body covers it anyway.
  int q=(int)Math.Ceiling(radius+5*k);if(body.Width>2*q&&body.Height>2*q)g.ExcludeClip(new Rectangle(M+q,M+q,body.Width-2*q,body.Height-2*q));
  for(int i=M;i>0;i--){double t=1-i/(double)M;Ui.Fill(g,new RectangleF(r.X-i,r.Y-i+4*k,r.Width+2*i,r.Height+2*i-4*k),radius+i,Color.FromArgb((int)Math.Round(1+t*t*(Look.Light?4:8)/k),0,0,0));}
  g.ResetClip();
  Ui.Fill(g,r,radius,Look.Back);Ui.Outline(g,r,radius,Look.Edge,Math.Max(1,k));
 }
 public void Push(Point body,double alpha){if(s!=null)s.Push(Handle,new Point(body.X-M,body.Y-M),new Rectangle(Point.Empty,s.Size),(byte)Math.Max(0,Math.Min(255,255*alpha)));}
 public void Free(){if(s!=null)s.Dispose();s=null;}
 protected override void Dispose(bool d){if(d)Free();base.Dispose(d);}
}

// Shared shell for panels, notices and previews: corners, shadow, opening transition.
class Skin:IDisposable {
 readonly Form host;readonly bool fadeHost;readonly float k,radius;Shade shade;Fade fade;Rectangle home;Size cut;
 public Skin(Form h,float K,float r,bool f){host=h;k=K;radius=r*K;fadeHost=f;}
 public Rectangle Home{get{return home;}}public bool Moving{get{return fade!=null;}}
 public void Place(Rectangle r){home=r;Stop();host.Bounds=r;if(host.IsHandleCreated&&host.Visible)Draw(1);}
 void Stop(){if(fade==null)return;fade.Dispose();fade=null;if(fadeHost)host.Opacity=1;}
 // Corners: the window is clipped within one pixel of the shadow image below it; the soft edge comes from the shadow image.
 void Draw(double t){
  if(cut!=home.Size){cut=home.Size;var old=host.Region;using(var p=IsleDock.Round(new RectangleF(1,1,home.Width-2,home.Height-2),radius*2-2))host.Region=new Region(p);if(old!=null)old.Dispose();}
  if(shade==null)shade=new Shade();shade.Draw(home.Size,radius,k);shade.Push(host.Location,t);if(t>=1)shade.Free();
 }
 public void Under(){if(shade!=null&&shade.Visible)Native.SetWindowPos(shade.Handle,host.Handle,0,0,0,0,0x13);}
 // Just before and just after the window is shown.
 public void Before(bool move,Size slide){bool go=move&&Look.Motion;if(fadeHost)host.Opacity=go?.02:1;if(go)host.Location=new Point(home.X+slide.Width,home.Y+slide.Height);Draw(go?0:1);shade.Show();}
 public void After(Mon m,bool move,Size slide){
  // Keep one display's Windows window size limit from cutting off a panel on a taller second display.
  if(host.Size!=home.Size)Native.SetWindowPos(host.Handle,IntPtr.Zero,host.Left,host.Top,home.Width,home.Height,0x414);
  Under();if(!move||!Look.Motion)return;
  fade=new Fade(m.Device,host.Handle,150,t=>{host.Location=new Point(home.X+(int)Math.Round(slide.Width*(1-t)),home.Y+(int)Math.Round(slide.Height*(1-t)));if(fadeHost)host.Opacity=Math.Max(.02,t);shade.Push(host.Location,t);});
 }
 public bool Frame(ref Message m){if(m.Msg!=Pacer.Frame)return false;if(fade!=null&&!fade.Step()){fade.Dispose();fade=null;shade.Free();}return true;}
 public void Dispose(){if(fade!=null)fade.Dispose();fade=null;if(shade!=null)shade.Dispose();shade=null;}
}
