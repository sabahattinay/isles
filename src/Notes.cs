using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

// Each note is a separate text file. Deleted notes are moved to the trash folder.
static class Notes {
 public static string Dir{get{return Path.Combine(Env.Data,"notes");}}
 static string Trash{get{return Path.Combine(Dir,"trash");}}
 static readonly Dictionary<string,string> memory=new Dictionary<string,string>(); // preview notes and notes that could not be written to disk
 public static void Forget(){memory.Clear();NotesSheet.Forget();}
 public static List<string> List(){
  var a=new List<string>();try{if(Directory.Exists(Dir))a.AddRange(Directory.GetFiles(Dir,"*.txt").OrderByDescending(f=>File.GetLastWriteTimeUtc(f)).Select(f=>Path.GetFileName(f)));}catch(Exception e){Env.Log("notes list failed "+e.GetType().Name);}
  foreach(var k in memory.Keys)if(!a.Contains(k))a.Insert(0,k);return a;
 }
 public static string Read(string n){string t;if(memory.TryGetValue(n,out t))return t;try{return File.ReadAllText(Path.Combine(Dir,n),Encoding.UTF8);}catch(Exception e){Env.Log("note read failed "+e.GetType().Name);return null;}}
 public static string NewName(){string b=DateTime.Now.ToString("yyyyMMdd-HHmmss"),n=b+".txt";for(int i=2;File.Exists(Path.Combine(Dir,n))||memory.ContainsKey(n);i++)n=b+"-"+i+".txt";return n;}
 public static bool Write(string n,string t){if(Env.ReadOnly){memory[n]=t;return true;}if(!Store.Write(Path.Combine(Dir,n),t))return false;memory.Remove(n);return true;}
 // Is this note only in memory because it could not be written to disk? Writing is retried when it is opened.
 public static bool Waiting(string n){return !Env.ReadOnly&&memory.ContainsKey(n);}
 public static DateTime When(string n){string f=Path.Combine(Dir,n);return !memory.ContainsKey(n)&&File.Exists(f)?File.GetLastWriteTime(f):DateTime.Now;}
 public static void Keep(string n,string t){memory[n]=t;}
 public static bool Delete(string n){
  if(memory.Remove(n)&&!File.Exists(Path.Combine(Dir,n)))return true;if(Env.ReadOnly)return false;
  try{Directory.CreateDirectory(Trash);string to=Path.Combine(Trash,n);if(File.Exists(to))File.Delete(to);File.Move(Path.Combine(Dir,n),to);return true;}catch(Exception e){Env.Log("note delete failed "+e.GetType().Name);return false;}
 }
 public static bool Undelete(string n){try{File.Move(Path.Combine(Trash,n),Path.Combine(Dir,n));return true;}catch{return false;}}
 public static string Title(string text){foreach(var l in (text??"").Split('\n')){var t=l.Trim();if(t!="")return t.Length>60?t.Substring(0,60):t;}return "Empty note";}
}

// Plain text body. Checklist lines are stored in the file as "☐ " / "☑ "; the boxes are drawn only on screen.
// Greyscale smoothing in the note editor only. Windows' global text settings are not touched.
class NoteTextBox:TextBox {
 [DllImport("gdi32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateFontW(int height,int width,int escapement,int orientation,int weight,uint italic,uint underline,uint strike,uint charset,uint output,uint clip,uint quality,uint pitch,string face);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
 IntPtr type;
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);ApplyFont();}
 protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);if(IsHandleCreated)ApplyFont();}
 void ApplyFont(){
  if(Font.Unit!=GraphicsUnit.Pixel)return;
  var next=CreateFontW(-(int)Math.Round(Font.Size),0,0,0,Font.Bold?700:400,0,0,0,1,0,0,4,0,Font.Name);
  if(next==IntPtr.Zero)return;
  Ui.Send(Handle,0x30,next,(IntPtr)1);
  if(type!=IntPtr.Zero)DeleteObject(type);
  type=next;
 }
 protected override void OnHandleDestroyed(EventArgs e){base.OnHandleDestroyed(e);if(type!=IntPtr.Zero){DeleteObject(type);type=IntPtr.Zero;}}
}
class Edit_:NoteTextBox {
 public readonly float K;public readonly Bar Scroll;string text="";
 [DllImport("user32.dll")] static extern bool HideCaret(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowCaret(IntPtr h);
 // Windows draws ☑ wider than ☐, which shifts lines. The box holds a stand-in of the same width; files and the clipboard always get ☑.
 const char Open='☐',Real='☑',Stand='❑',Dot='•';char done=Stand;
 bool Done(char c){return c==done||c==Real;}
 string Raw(string t){return done==Real?t:t.Replace(Stand,Real);}string Seen(string t){return t.Replace(Real,done);}
 public string Note{get{return Raw(Text);}set{done=value.IndexOf(Stand)>=0?Real:Stand;Text=Seen(value);}}
 public string Kept{get{return Raw(SelectedText);}}
 public Edit_(float k){
  K=k;Multiline=true;AcceptsReturn=true;AcceptsTab=true;MaxLength=0;BorderStyle=BorderStyle.None;WordWrap=true;HideSelection=true;Scroll=new Bar{K=k};
  Scroll.State=()=>IsHandleCreated?new[]{First,Math.Max(1,ClientSize.Height/Math.Max(1,Font.Height)),Lines_}:new[]{0,1,1};Scroll.Go=n=>First=n;
 }
 int Lines_{get{return (int)Ui.Send(Handle,0xBA,IntPtr.Zero,IntPtr.Zero);}}
 public int First{get{return IsHandleCreated?(int)Ui.Send(Handle,0xCE,IntPtr.Zero,IntPtr.Zero):0;}set{Ui.Send(Handle,0xB6,IntPtr.Zero,(IntPtr)(value-First));Scroll.Sync();}}
 protected override void OnTextChanged(EventArgs e){text=Text;base.OnTextChanged(e);if(IsHandleCreated&&text.IndexOfAny(new[]{Open,Real,done})>=0)Invalidate(new Rectangle(0,0,(int)(30*K),Height));}
 protected override void WndProc(ref Message m){
  if(m.Msg==0x20A){First=Math.Max(0,First-Math.Sign((short)((long)m.WParam>>16))*3);return;}
  if((m.Msg==0x301||m.Msg==0x300)&&SelectedText.IndexOf(done)>=0&&done!=Real){try{Clipboard.SetText(Kept);if(m.Msg==0x300&&!ReadOnly)SelectedText="";}catch(ExternalException){}return;}
  if(m.Msg==0x302&&!ReadOnly){string t=null;try{t=Clipboard.GetText();}catch(ExternalException){}if(!String.IsNullOrEmpty(t)&&t.IndexOf(Real)>=0){SelectedText=Seen(t.Replace("\r\n","\n").Replace("\n","\r\n"));return;}}
  base.WndProc(ref m);if(m.Msg==0xF){Boxes();Scroll.Sync();if(TextLength==0)Ui.Cue(this,"Start writing…");}
 }
 void Boxes(){
  if(text.IndexOfAny(new[]{Open,Real,done})<0)return;HideCaret(Handle);
  using(var g=Graphics.FromHwnd(Handle))using(var f=new Font(Faces.Icon,11*K,GraphicsUnit.Pixel)){
   Ui.Smooth(g);int n=Lines_,h=Font.Height;
   for(int i=First;i<n;i++){
    int at=(int)Ui.Send(Handle,0xBB,(IntPtr)i,IntPtr.Zero);if(at<0||at>=text.Length)continue;char c=text[at];if(c!=Open&&!Done(c)||at>0&&text[at-1]!='\n'||SelectionLength>0&&Focused&&at>=SelectionStart&&at<SelectionStart+SelectionLength)continue;
    var p=GetPositionFromCharIndex(at);if(p.Y>Height)break;int w=at+1<text.Length?GetPositionFromCharIndex(at+1).X-p.X:(int)(16*K);if(w<4)w=(int)(16*K);float d=Math.Min(w,16*K);var r=new RectangleF(p.X+.5f,p.Y+(h-d)/2,d-1,d-1);
    using(var b=new SolidBrush(BackColor))g.FillRectangle(b,p.X,p.Y,w,h);if(Done(c)){Ui.Fill(g,r,4*K,Look.Light||Look.Design=="orbit"?Look.Fill:Look.Mint);Ui.Icon(g,Glyph.Check,f,Look.Design=="midnight"?Look.Back:Look.OnFill,r);}else Ui.Outline(g,r,4*K,Look.Sub,1.5f*K);
   }
  }
  ShowCaret(Handle);
 }
 string Mark(string l){return l.Length>0&&(l[0]==Open||Done(l[0])||l[0]==Dot)?l.Length>1&&l[1]==' '?l.Substring(0,2):l.Substring(0,1):"";}
 int LineStart(int at){return at<=0?0:text.LastIndexOf('\n',at-1)+1;}
 string LineAt(int s){int e=text.IndexOf('\r',s);if(e<0)e=text.Length;return text.Substring(s,e-s);}
 void Swap(int s,int n,string t){Select(s,n);SelectedText=t;}
 // Adds a list marker to the selected lines; removes it if they all have one already.
 public void List_(bool check){
  int a=LineStart(SelectionStart),z=SelectionStart+SelectionLength,e=text.IndexOf('\r',z);if(e<0)e=text.Length;var l=text.Substring(a,e-a).Split(new[]{"\r\n"},StringSplitOptions.None);
  Func<string,bool> has=x=>{string m=Mark(x);return m!=""&&(m[0]==Dot)!=check;};bool off=l.All(has);string t=String.Join("\r\n",l.Select(x=>off?x.Substring(Mark(x).Length):has(x)?x:(check?Open:Dot)+" "+x.Substring(Mark(x).Length)));
  Swap(a,e-a,t);Select(a+t.Length,0);Focus();
 }
 public bool Tick_(int at){int s=LineStart(at);if(s>=text.Length||text[s]!=Open&&!Done(text[s]))return false;int b=SelectionStart,n=SelectionLength;Swap(s,1,(text[s]==Open?done:Open).ToString());Select(b,n);return true;}
 protected override void OnMouseDown(MouseEventArgs e){
  if(e.Button==MouseButtons.Left&&e.X<20*K&&text!=""){int i=GetCharIndexFromPosition(e.Location),s=LineStart(i);var p=GetPositionFromCharIndex(Math.Min(s,text.Length-1));if(s<text.Length&&e.Y>=p.Y&&e.Y<p.Y+Font.Height&&Tick_(s))return;}base.OnMouseDown(e);
 }
 protected override void OnKeyDown(KeyEventArgs e){
  if(e.KeyCode==Keys.Enter&&e.Control){Tick_(SelectionStart);e.SuppressKeyPress=true;}
  else if(e.KeyCode==Keys.A&&e.Control){SelectAll();e.SuppressKeyPress=true;}
  // On a list line, Enter continues the marker; on an empty list line, it removes it.
  else if(e.KeyCode==Keys.Enter&&SelectionLength==0&&!e.Shift){int s=LineStart(SelectionStart);string l=LineAt(s),m=Mark(l);if(m!=""&&SelectionStart>=s+m.Length){if(l.Trim().Length==m.Trim().Length)Swap(s,l.Length,"");else SelectedText="\r\n"+(m[0]==Dot?Dot:Open)+" ";e.SuppressKeyPress=true;}}
  base.OnKeyDown(e);
 }
}
// Note title: the first line of the file. When several lines are pasted, the rest go to the body.
class TitleBox:NoteTextBox {
 public Action<string> Rest;
 public TitleBox(){BorderStyle=BorderStyle.None;MaxLength=0;}
 protected override void WndProc(ref Message m){if(m.Msg==0x302&&!ReadOnly){string t=null;try{t=Clipboard.GetText();}catch(ExternalException){}if(t!=null&&t.IndexOf('\n')>=0){Insert(t);return;}}base.WndProc(ref m);if(m.Msg==0xF)Ui.Cue(this,"Add a title");}
 public void Insert(string t){t=t.Replace("\r\n","\n");int n=t.IndexOf('\n');SelectedText=n<0?t:t.Substring(0,n);if(n>=0&&Rest!=null)Rest(t.Substring(n+1).Replace("\n","\r\n"));}
}
class Status:Control {
 public string Icon="";public Font Icons;public Color Tint=Look.Sub;public float K=1;
 public Status(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);SetStyle(ControlStyles.Selectable,false);AccessibleRole=AccessibleRole.StatusBar;}
 public void Set(string icon,string text,Color tint){if(Icon==icon&&Text==text)return;Icon=icon;Tint=tint;Text=AccessibleName=text;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(BackColor);Ui.Smooth(g);int w=Ui.Wide(g,Text,Font),x=Math.Max(0,Width-w);if(Icon!="")Ui.Icon(g,Icon,Icons,Tint,new RectangleF(x-21*K,0,16*K,Height));Ui.Say(g,Text,Font,Look.Sub,new Rectangle(x,0,Width-x,Height));}
}

// The three layouts share the same data and editor: Midnight has a list on the left, Paper has tabs on top, Orbit has collapsible rows.
class NotesSheet:Sheet {
 class Spot{public string Note;public int Start,Length,Line,HeadStart,HeadLength;public bool Title,Folded;}static Spot spot;
 static string Look_{get{return Look.Design;}}static int Wide{get{return Look_=="paper"?588:Look_=="orbit"?520:720;}}
 readonly int room;Rows list,above,below;Tabs tabs;TitleBox head;Edit_ box;Label date;Status state;Btn undo,del,check,dots,fold,all;readonly Timer save=new Timer{Interval=600};
 List<string> names,titles,snippets;
 static string Snip(string t){
  if(t==null)return "";
  int i=t.IndexOf('\n')+1;if(i==0)return "";
  string a=t.Substring(i,Math.Min(120,t.Length-i)).TrimStart(' ','\t','\n','\r','☐','☑','•');
  return a.Split('\n')[0].Trim();
 }string open,gone;bool dirty,loading,split,folded;Rectangle card;
 public static void Forget(){spot=null;}
 public NotesSheet(IsleDock d):base(d,"Quick notes",Fit(d,Wide),Glyph.Note){
  KeepOpen=true;room=Room(Look_=="paper"?570:Look_=="orbit"?628:500,Look_=="orbit"?420:340);HeadBtn(Glyph.Add,"New note",New,Look_=="orbit");var back=Look_=="orbit"?Look.Card:Look.Back;
  head=Put(new TitleBox{Font=F(Faces.NoteTitle,Look_=="paper"?29:27,true),BackColor=back,ForeColor=Look.Text,AccessibleName="Note title",Rest=t=>{box.Note=t+(box.Note==""?"":"\r\n"+box.Note);box.Select(0,0);box.Focus();}},0,0,10,10);
  date=Put(new Words{Font=Small,ForeColor=Look.Sub,BackColor=back,UseMnemonic=false},0,0,10,10);
  box=Put(new Edit_(K){Font=F(Faces.Body,17),BackColor=back,ForeColor=Look.Text,AccessibleName="Note text"},0,0,10,10);Page.Controls.Add(box.Scroll);
  del=Put(Make(Shape.Icon,Glyph.Delete,"Delete",Delete),0,0,10,10);undo=Put(Make(Shape.Icon,Glyph.Undo,"Undo delete",()=>{if(gone!=null&&Notes.Undelete(gone)){string n=gone;gone=null;Reload(n);}}),0,0,10,10);
  check=Put(Make(Shape.Icon,Glyph.Tasks,"Checklist",()=>box.List_(true)),0,0,10,10);dots=Put(Make(Shape.Icon,Glyph.Bullets,"Bulleted list",()=>box.List_(false)),0,0,10,10);Hint_(check,"Checklist. Ctrl+Enter ticks the line.");
  del.Bg=undo.Bg=back;
  state=Put(new Status{K=K,Font=Small,Icons=F(Faces.Icon,12),BackColor=back},0,0,10,10);
  if(Look_=="midnight"&&W>=570){
   list=Nav(14,12,206,room-24);
   list.Paint_=(g,r,i)=>{
    bool on=i==list.SelectedIndex;
    int titleY=r.Top+P(snippets[i]==""?19:8);
    Ui.Icon(g,Glyph.Page,Glyphs,on?Look.Accent:Look.Sub,new RectangleF(r.Left+P(10),titleY,P(18),P(22)));
    list.Line(g,titles[i],new Rectangle(r.Left+P(36),titleY,r.Width-P(46),P(22)),Look.Text,Bold);
    list.Line(g,snippets[i],new Rectangle(r.Left+P(36),r.Top+P(31),r.Width-P(46),P(20)),Look.Sub,Small);
   };
   list.SelectedIndexChanged+=(s,e)=>{if(!loading)Go(list.SelectedIndex);};
   Editor(258,22,W-258-26,room-12,true);
  }else if(Look_!="orbit"){
   tabs=Put(new Tabs{K=K,Font=Body,Icons=Glyphs,AccessibleName="Notes"},Pad,0,W-2*Pad-40,42);tabs.Picked+=Go;all=Put(Make(Shape.Icon,Glyph.Down,"All notes",All),W-Pad-34,3,34,34);
   Editor(Pad+4,64,W-2*Pad-8,room-6,true);
  }else{
   above=Fold();below=Fold();fold=Put(Make(Shape.Icon,Glyph.Down,"Show all notes",()=>{folded=true;Orbit();above.Focus();}),0,0,10,10);fold.Bg=back;
  }
  Page.Paint+=Lines;
  foreach(TextBoxBase t in new TextBoxBase[]{head,box})t.TextChanged+=(s,e)=>{if(loading)return;dirty=true;save.Stop();save.Start();Say();if(s==head)Named();};
  head.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Down){e.SuppressKeyPress=true;box.Focus();}};save.Tick+=(s,e)=>Save();
  if(spot!=null)folded=spot.Folded&&Look_=="orbit";Reload(spot==null?null:spot.Note);Y=P(room-12);Finish(Head+room);ActiveControl=spot!=null&&spot.Title||open==null?(Control)head:box;
 }
 Rows Nav(int x,int y,int w,int h){var l=Put(new Rows(P(Look_=="midnight"?62:42)){K=K,Font=Body,AccessibleName="Notes",Name_=i=>titles[i],Empty="No notes yet"},x,y,w,h);l.Scroll.K=K;Put(l.Scroll,x+w+1,y+4,7,h-8);return l;}
 Rows Fold(){
  Rows l=null;l=Nav(14,0,W-28,42);Func<int,int> real=i=>l==below?names.IndexOf(open)+1+i:i;l.Name_=i=>titles[real(i)];
  l.Paint_=(g,r,i)=>{int n=real(i);if(n>=titles.Count)return;using(var b=new SolidBrush(Dot(n)))g.FillEllipse(b,r.Left+P(15),r.Top+r.Height/2f-P(5),P(10),P(10));l.Line(g,titles[n],new Rectangle(r.Left+P(38),r.Top,r.Width-P(80),r.Height),Look.Text,Bold);Ui.Icon(g,Glyph.Right,Glyphs,Look.Sub,new RectangleF(r.Right-P(34),r.Top,P(20),r.Height));using(var p=new Pen(Look.Edge))g.DrawLine(p,r.Left+P(12),r.Bottom-1,r.Right-P(12),r.Bottom-1);};
  Action pick=()=>{int i=l.SelectedIndex;if(i>=0)Go(real(i));};l.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&l.IndexFromPoint(e.Location)>=0)pick();};l.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){pick();e.SuppressKeyPress=true;}};return l;
 }
 Color Dot(int i){return new[]{Look.Accent,Look.Mint,Look.Lilac}[Math.Max(0,i)%3];}
 void Set(Control c,float x,float y,float w,float h){c.SetBounds(P(x),P(y),P(w),P(h));}
 // Shared editor: title, date, body, with tools and save status at the bottom.
 void Editor(float x,float y,float w,float bottom,bool tools){
  float tx=Look_=="orbit"?x+22:x,cut=Look_=="orbit"?112:76;Set(head,tx,y,w-cut-(tx-x),34);head.Top=P(y)+Math.Max(0,(P(34)-head.PreferredHeight)/2);Set(date,tx-3,y+38,w-40,20);
  float r=x+w;if(Look_=="orbit"){Set(fold,r-32,y,34,34);r-=36;}Set(del,r-32,y,34,34);Set(undo,r-68,y,34,34);
  float end=tools?bottom-42:bottom-32;Set(box,x,y+78,w-12,end-y-84);Set(box.Scroll,x+w-7,y+78,7,end-y-84);Set(state,x+w-164,end+6,164,28);
  if(tools&&w>=380){check.Style_=dots.Style_=Shape.Quiet;dots.Text="Bullets";Set(check,x,end+4,110,32);Set(dots,x+118,end+4,98,32);}else if(tools){Set(check,x-6,end+4,34,32);Set(dots,x+30,end+4,34,32);}
 }
 void Orbit(){
  int n=names.Count,i=names.IndexOf(open),foot=room-44;bool was=loading;loading=true;foreach(Control c in new Control[]{head,date,box,state,del,fold})c.Visible=!folded;undo.Visible=!folded&&gone!=null;if(folded)box.Scroll.Visible=false;
  check.Enabled=dots.Enabled=!folded;Set(check,16,foot+6,34,32);Set(dots,52,foot+6,34,32);
  if(folded){card=Rectangle.Empty;below.Visible=below.Scroll.Visible=false;above.Visible=true;Set(above,14,4,W-28,foot-8);Set(above.Scroll,W-12,8,6,foot-16);above.Fill(n,Math.Max(0,i));}
  else{
   int a=Math.Min(Math.Max(0,i),2),b=Math.Min(n-1-i,3);if(foot-(a+b)*42<300){a=Math.Min(a,1);b=Math.Min(b,1);}int top=4+a*42,h=foot-8-top-b*42;card=new Rectangle(14,top,W-28,h);
   above.Visible=a>0;below.Visible=b>0;Set(above,14,4,W-28,Math.Max(1,a*42));Set(above.Scroll,W-12,8,6,Math.Max(1,a*42-8));above.Fill(Math.Max(0,i),-2);if(i>0&&above.IsHandleCreated)above.TopIndex=i-a;
   Set(below,14,top+h+2,W-28,Math.Max(1,b*42));Set(below.Scroll,W-12,top+h+6,6,Math.Max(1,b*42-8));below.Fill(Math.Max(0,n-1-i),-2);if(a==0)above.Scroll.Visible=false;if(b==0)below.Scroll.Visible=false;
   Editor(32,top+12,W-64,top+h-4,false);box.Scroll.Sync();
  }
  loading=was;Page.Invalidate();
 }
 void Lines(object s,PaintEventArgs e){
  var g=e.Graphics;Ui.Smooth(g);using(var p=new Pen(Look.Edge)){
   if(Look_=="midnight"&&W>=570){g.DrawLine(p,P(234),0,P(234),Page.Height);g.DrawLine(p,P(258),check.Top-P(5),P(W-Pad),check.Top-P(5));}
   else if(Look_!="orbit"){g.DrawLine(p,P(Pad+4),check.Top-P(5),P(W-Pad-4),check.Top-P(5));if(Look_=="paper")using(var b=new SolidBrush(Color.FromArgb(250,197,155))){float x=P(W-Pad-30),y=P(40.5f),w=P(16),h=P(22);g.FillPolygon(b,new[]{new PointF(x,y),new PointF(x+w,y),new PointF(x+w,y+h),new PointF(x+w/2,y+h-w*.35f),new PointF(x,y+h)});}}
   else{
    if(!card.IsEmpty){var r=new RectangleF(P(card.X),P(card.Y),P(card.Width),P(card.Height));Ui.Fill(g,r,P(11),Look.Card);var k=g.Save();using(var q=IsleDock.Round(r,P(22)))g.SetClip(q);using(var b=new SolidBrush(Look.Accent))g.FillRectangle(b,r.X,r.Y,P(4),r.Height);g.Restore(k);Ui.Outline(g,r,P(11),Look.Edge,Math.Max(1,K));
     using(var b=new SolidBrush(Dot(names.IndexOf(open))))g.FillEllipse(b,P(card.X+18),P(card.Y+12)+P(17)-P(5),P(10),P(10));}
    g.DrawLine(p,P(14),check.Top-P(6),P(W-14),check.Top-P(6));
   }
  }
 }
 // ---- Data ----
 static void Split(string t,out string head,out string rest,out bool brk){
  int n=t.IndexOf('\n');string first=(n<0?t:t.Substring(0,n)).TrimEnd('\r');if(first.Length>120){head="";rest=t;brk=false;return;}head=first;rest=n<0?"":t.Substring(n+1);brk=n>=0;
 }
 public static string Join(string head,string rest,bool brk){return !brk&&head==""?rest:!brk&&rest==""?head:head+"\r\n"+rest;}
 public static string Round(string t){string a,b;bool c;Split(t,out a,out b,out c);return Join(a,b,c);}
 public string Text_{get{return Join(head.Text,box.Note,split);}set{string a,b;Split(value,out a,out b,out split);head.Text=a;box.Note=b;}}
 public int Count{get{return names.Count;}}public string Open{get{return open;}}public Edit_ Box{get{return box;}}public string SaveState{get{return state.Text;}}public bool HasCard{get{return !card.IsEmpty;}}public int Listed{get{return list!=null?list.Items.Count:tabs!=null?tabs.Items.Length:above.Items.Count+(folded?0:below.Items.Count+(open==null?0:1));}}
 public void SelectFile(string n){Go(names.IndexOf(n));}
 public void Go(int i){if(i<0||i>=names.Count)return;folded=false;string n=names[i];if(n==open){if(Look_=="orbit")Orbit();return;}Save();Reload(n);}
 void All(){var m=new Menu_(K);for(int i=0;i<names.Count;i++){int n=i;m.Items.Add(new ToolStripMenuItem(titles[i].Replace("&","&&"),null,(s,a)=>Go(n)){Checked=names[i]==open,Tag=Glyph.Page});}if(names.Count==0)m.Items.Add("No notes yet").Enabled=false;m.Later();m.Ready();m.Show(all,new Point(all.Width-m.PreferredSize.Width,all.Height+P(4)));}
 public void New(){if(!Save())return;open=null;folded=false;Nav_();Show_("");date.Text="New note";head.Focus();}
 void Show_(string t){
  loading=true;string a,b;string raw=t.Replace("\r\n","\n").Replace("\n","\r\n");
  Split(raw,out a,out b,out split);
  // Move a first line that does not fit the title into the body without splitting it. The saved text does not change.
  if(a.Length>0&&Ui.Wide(null,a,head.Font)>head.ClientSize.Width-P(8)){
   a="";b=raw;split=false;
  }
  head.Text=a;head.Select(0,0);box.Note=b;box.SelectionStart=0;
  loading=false;dirty=false;State();
 }
 void Say(){state.Set("","Saving…",Look.Sub);}
 void State(){state.Set(Env.ReadOnly?"":Glyph.Check,Env.ReadOnly?"Preview only":open==null?"Saves automatically":"Saved",Look.Mint);undo.Visible=gone!=null&&!folded;del.Enabled=open!=null;}
 static string When(string n){var d=Notes.When(n);var en=System.Globalization.CultureInfo.GetCultureInfo("en-US");return (d.Date==DateTime.Today?"Today":d.Date==DateTime.Today.AddDays(-1)?"Yesterday":d.ToString(d.Year==DateTime.Today.Year?"d MMMM":"d MMMM yyyy",en))+", "+d.ToString("HH:mm",en);}
 void Nav_(){bool was=loading;loading=true;int i=names.IndexOf(open);if(list!=null){list.Fill(names.Count,i<0?-2:i);}else if(tabs!=null)tabs.Set(titles.ToArray(),i);else Orbit();loading=was;}
 // The name in the list also changes while typing.
 void Named(){int i=names.IndexOf(open);if(i<0)return;string raw=Text_;titles[i]=Notes.Title(raw);snippets[i]=Snip(raw);if(list!=null)list.Invalidate();else if(tabs!=null)tabs.Set(titles.ToArray(),i);}
 void Reload(string pick){
  names=Notes.List();titles=new List<string>();snippets=new List<string>();foreach(string n in names){string raw=Notes.Read(n);titles.Add(Notes.Title(raw));snippets.Add(Snip(raw));}open=pick!=null&&names.Contains(pick)?pick:names.FirstOrDefault();
  Nav_();string t=open==null?"":Notes.Read(open);head.ReadOnly=box.ReadOnly=t==null;Show_(t??"This note could not be read.");date.Text=open==null?"New note":When(open);if(open!=null&&Notes.Waiting(open)){dirty=true;save.Start();Say();}
 }
 // If writing fails, the text stays in the box and is retried.
 public bool Save(){
  save.Stop();if(!dirty)return true;bool fresh=open==null;string t=Text_;if(fresh&&t.Trim()==""){dirty=false;State();return true;}if(fresh)open=Notes.NewName();
  if(!Notes.Write(open,t)){state.Set("","Not saved, trying again",Look.Accent);if(fresh)open=null;if(!IsDisposed)save.Start();return false;}
  dirty=false;if(fresh){names.Insert(0,open);titles.Insert(0,Notes.Title(t));snippets.Insert(0,Snip(t));int a=box.SelectionStart,n=box.SelectionLength,f=box.First;Nav_();box.Select(a,n);if(box.IsHandleCreated)box.First=f;}
  Named();date.Text=When(open);State();return true;
 }
 void Delete(){save.Stop();if(open==null){Show_("");return;}if(dirty)Save();if(Notes.Delete(open)){gone=Env.ReadOnly?null:open;Reload(null);}else Notice.Show("Note was not deleted","The data folder could not be written.");}
 protected override void OnLoad(EventArgs e){
  base.OnLoad(e);if(spot==null||spot.Note!=open)return;var h=box.Handle;head.Select(Math.Min(spot.HeadStart,head.TextLength),spot.HeadLength);box.Select(Math.Min(spot.Start,box.TextLength),spot.Length);box.First=spot.Line;if(Look_=="orbit")Orbit();
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(!Save()){save.Stop();Env.Log("note could not be saved on close");if(open==null)open=Notes.NewName();Notes.Keep(open,Text_);Notice.Show("Note is not saved yet","The data folder could not be written. The text is kept until Isles closes; open Quick notes to try again.");}
  bool t=ActiveControl==head;spot=new Spot{Note=open,Title=t,Start=box.SelectionStart,Length=box.SelectionLength,HeadStart=head.SelectionStart,HeadLength=head.SelectionLength,Line=box.First,Folded=folded};base.OnFormClosing(e);
 }
 protected override void Dispose(bool d){if(d)save.Dispose();base.Dispose(d);}
}

// File shelf: only paths are kept; the files are not touched.
static class Shelf {
 public const int Max=100;public static List<string> Items;
 static string File_{get{return Env.FileIn("shelf.txt");}}
 public static void Load(){if(Items!=null)return;Items=new List<string>();try{if(File.Exists(File_))Items.AddRange(File.ReadAllLines(File_,Encoding.UTF8).Where(l=>l!="").Distinct(StringComparer.OrdinalIgnoreCase).Take(Max));}catch(Exception e){Env.Log("shelf read failed "+e.GetType().Name);}}
 static void Save(){Store.Write(File_,String.Join("\r\n",Items));}
 public static int Add(IEnumerable<string> paths){Load();int n=0;foreach(var p in paths){if(String.IsNullOrEmpty(p)||p.IndexOfAny(new[]{'\r','\n'})>=0||Items.Count>=Max||Items.Contains(p,StringComparer.OrdinalIgnoreCase))continue;Items.Insert(0,p);n++;}if(n>0)Save();return n;}
 public static void Remove(string p){Items.Remove(p);Save();}
 public static void Clear(){Load();Items.Clear();Save();}
 public static bool Network(string p){return p.StartsWith("\\\\");}
 // Network paths are not probed: a server that is down would block the interface.
 public static bool Missing(string p){return !Network(p)&&!File.Exists(p)&&!Directory.Exists(p);}
 // Dragging out allows only copy and shortcut; since nothing is moved, the source stays in place.
 public const DragDropEffects Out=DragDropEffects.Copy|DragDropEffects.Link;
 public static DragDropEffects In(DragDropEffects allowed){return (allowed&DragDropEffects.Link)!=0?DragDropEffects.Link:(allowed&DragDropEffects.Copy)!=0?DragDropEffects.Copy:DragDropEffects.None;}
}

class ShelfSheet:Sheet {
 const int WD=400;Btn openFile,showFile,removeFile,emptyShelf;Rows list;List<string> shown=new List<string>();List<Bitmap> icons=new List<Bitmap>();List<bool> missing=new List<bool>();Point down;bool armed;Label state;
 public ShelfSheet(IsleDock d):base(d,"File shelf",WD,Glyph.Shelf){
  KeepOpen=true;Shelf.Load();AllowDrop=true;Y=P(Look.Design=="midnight"?12:0);state=Line("",true);
  list=Add(new Rows(P(52)){K=K,Font=Body,AccessibleName="Files on the shelf",SelectionMode=SelectionMode.MultiExtended,Name_=i=>Label_(i),Empty="Drop files here or on the dock."},12,WD-24-8,52*6,10);list.Scroll.K=K;Put(list.Scroll,WD-18,0,7,52*6-8).Top=list.Top+P(4);
  list.Paint_=(g,r,i)=>{if(icons[i]!=null)g.DrawImage(icons[i],new Rectangle(r.Left+P(10),r.Top+P(12),P(28),P(28)));else Ui.Icon(g,Glyph.Page,Glyphs,Look.Sub,new RectangleF(r.Left+P(10),r.Top,P(28),r.Height));string f="";try{f=Path.GetDirectoryName(shown[i].TrimEnd('\\'));}catch(ArgumentException){}int x=r.Left+P(50);list.Line(g,Path.GetFileName(shown[i].TrimEnd('\\')),new Rectangle(x,r.Top+P(6),r.Right-x-P(8),P(20)),missing[i]?Look.Sub:Look.Text,Bold);list.Line(g,missing[i]?"Missing, moved or deleted":f,new Rectangle(x,r.Top+P(26),r.Right-x-P(8),P(18)),Look.Sub,Small);};
  list.MouseDown+=(s,e)=>{armed=e.Button==MouseButtons.Left&&list.IndexFromPoint(e.Location)>=0;down=e.Location;};
  list.MouseMove+=(s,e)=>{if(!armed||e.Button!=MouseButtons.Left||Math.Abs(e.X-down.X)+Math.Abs(e.Y-down.Y)<P(6))return;armed=false;var p=Picked.Where(x=>!Shelf.Missing(x)).ToArray();if(p.Length>0)list.DoDragDrop(new DataObject(DataFormats.FileDrop,p),Shelf.Out);};
  list.DoubleClick+=(s,e)=>Open();list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter)Open();};
  Row(openFile=Make(Shape.Main,Glyph.Open,"Open",Open),showFile=Flat("Show in folder",()=>{var p=Picked.FirstOrDefault();if(p!=null&&!Shelf.Missing(p))try{using(Process.Start("explorer.exe","/select,\""+p+"\"")){}}catch(Exception e){Env.Log("folder open failed "+e.GetType().Name);}},Glyph.Folder));
  Row(removeFile=Flat("Remove from shelf",()=>{foreach(var p in Picked)Shelf.Remove(p);Fill();}),emptyShelf=Flat("Empty shelf",()=>{Shelf.Clear();Fill();},Glyph.Delete));
  list.SelectedIndexChanged+=(s,e)=>SyncActions();
  Line("Removing here never deletes the file.",true);Fill();Finish();
 }
 void SyncActions(){
  if(IsDisposed||Disposing)return;
  var selected=list.SelectedIndices.Cast<int>().Where(i=>i>=0&&i<shown.Count).ToList();
  openFile.Enabled=selected.Take(5).Any(i=>!missing[i]);
  showFile.Enabled=selected.Count==1&&!missing[selected[0]];
  removeFile.Enabled=selected.Count>0;emptyShelf.Enabled=shown.Count>0;
 }
 string Label_(int i){return Path.GetFileName(shown[i].TrimEnd('\\'))+(missing[i]?" (missing)":"");}
 public List<string> Picked{get{return list.SelectedIndices.Cast<int>().Select(i=>shown[i]).ToList();}}
 void Open(){foreach(var p in Picked.Take(5)){if(Shelf.Missing(p)){Notice.Show("File not found","It was moved or deleted after it was put on the shelf.");continue;}try{using(Process.Start(new ProcessStartInfo(p){UseShellExecute=true})){}}catch(Exception e){Notice.Show("File could not be opened",e.Message);}}}
 public void Fill(){
  foreach(var b in icons)if(b!=null)b.Dispose();shown=Shelf.Items.ToList();missing=shown.Select(Shelf.Missing).ToList();icons=shown.Select((p,i)=>missing[i]||Shelf.Network(p)?null:Native.ShellIcon(p)).ToList();
  list.Fill(shown.Count,-1);SyncActions();state.Text=shown.Count==0?"The shelf is empty":shown.Count+" of "+Shelf.Max+(Env.ReadOnly?" · preview, not saved":"");
 }
 public override object Keep(){return list.SelectedIndices.Cast<int>().ToArray();}public override void Restore(object o){var a=o as int[];if(a==null)return;list.ClearSelected();foreach(int i in a)if(i<list.Items.Count)list.SetSelected(i,true);}
 protected override void OnDragEnter(DragEventArgs e){OnDragOver(e);}
 protected override void OnDragOver(DragEventArgs e){e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?Shelf.In(e.AllowedEffect):DragDropEffects.None;}
 protected override void OnDragDrop(DragEventArgs e){var f=e.Data.GetData(DataFormats.FileDrop) as string[];if(f!=null){Shelf.Add(f);Fill();}}
 protected override void Dispose(bool d){base.Dispose(d);if(d){foreach(var b in icons)if(b!=null)b.Dispose();icons.Clear();}}
}
