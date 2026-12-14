using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

class Clip{
 public string Text;public byte[] Png;public Bitmap Thumb;public Size Size;public bool Pinned;public string Id;
 public long Bytes{get{return Text!=null?Text.Length*2L:Png.Length+Thumb.Width*Thumb.Height*4L;}}
 public string Title{get{if(Text==null)return "Image "+Size.Width+" × "+Size.Height;var t=Text.Length>400?Text.Substring(0,400):Text;return String.Join(" ",t.Split(new[]{'\r','\n','\t',' '},StringSplitOptions.RemoveEmptyEntries));}}
}
// The clipboard itself. Tests use a fake one; the real clipboard is never read in tests.
interface IClipSource{void Listen(bool on);bool Read(out bool allowed,out string text,out Image image);bool Put(Clip c);}

// Local clipboard history. There is no listener or timer until the user turns it on. Unpinned items stay in memory only.
static class Clips {
 public const int MaxText=200000,MaxPixels=16000000;public const long MaxBytes=16*1024*1024;
 public static IClipSource Source=new RealClipboard();public static List<Clip> Items=new List<Clip>();public static string Skipped="";
 public static Action<Action> Work=a=>ThreadPool.QueueUserWorkItem(x=>a());
 static System.Windows.Forms.Timer retry;static int tries;static bool listening,loaded;
 static string File_{get{return Env.FileIn("clips.bin");}}
 public static bool On{get{return Prefs.On("clip.on",false);}}
 public static int Max{get{return Prefs.Num("clip.max",50,10,200);}}
 public static void Apply(){bool on=On&&Prefs.On("tools",true);if(on)Load();if(on==listening)return;listening=on;Source.Listen(on);if(!on)StopRetry();}
 public static void Enable(bool on){Prefs.Put("clip.on",on?"1":"0");Apply();}
 public static void Stop(){if(listening)Source.Listen(false);listening=false;StopRetry();foreach(var c in Items)Free(c);Items.Clear();loaded=false;}
 static void StopRetry(){if(retry!=null)retry.Dispose();retry=null;}
 static void Free(Clip c){if(c.Thumb!=null){c.Thumb.Dispose();c.Thumb=null;}}
 // Markers defined by Windows for password managers and confidential content.
 public static bool Allowed(Func<string,bool> has,Func<string,int> number){
  if(has("ExcludeClipboardContentFromMonitorProcessing")||has("Clipboard Viewer Ignore"))return false;
  return !has("CanIncludeInClipboardHistory")||number("CanIncludeInClipboardHistory")!=0;
 }
 public static void Changed(){
  if(!listening)return;tries=0;if(retry==null){retry=new System.Windows.Forms.Timer{Interval=120};retry.Tick+=(s,e)=>Take();}retry.Stop();retry.Start();
 }
 public static void Take(){
  if(retry!=null)retry.Stop();if(!listening)return;bool ok;string t;Image i;
  if(!Source.Read(out ok,out t,out i)){if(++tries<5&&retry!=null)retry.Start();return;}
  if(!ok){if(i!=null)i.Dispose();return;}
  if(!String.IsNullOrEmpty(t)){if(i!=null)i.Dispose();if(t.Length>MaxText)Skipped="The last copied text was too long to keep.";else Add(new Clip{Text=t,Id=t});return;}
  if(i!=null)TakeImage(i);
 }
 public static void TakeImage(Image i){
  if((long)i.Width*i.Height>MaxPixels){i.Dispose();Skipped="The last copied image was too large to keep.";return;}
  var ui=SynchronizationContext.Current as WindowsFormsSynchronizationContext;
  Work(()=>{Clip c=null;try{c=FromImage(i);}catch(Exception e){Env.Log("image not kept "+e.GetType().Name);}finally{i.Dispose();}if(c==null)return;if(ui!=null)ui.Post(x=>{if(listening)Add(c);else Free(c);Shrink(c.Png.Length);},null);else Add(c);});
 }
 // Do not keep leftovers from encoding a large image in memory while idle.
 static void Shrink(int size){if(size<500000)return;Work(()=>{System.Runtime.GCSettings.LargeObjectHeapCompactionMode=System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;GC.Collect();});}
 static Clip FromImage(Image i){using(var m=new MemoryStream()){i.Save(m,ImageFormat.Png);return ImageClip(i,m.ToArray());}}
 static Clip FromPng(byte[] png){
  using(var m=new MemoryStream(png))using(var i=Image.FromStream(m))return ImageClip(i,png);
 }
 static Clip ImageClip(Image i,byte[] png){
   double k=Math.Min(1,Math.Min(64.0/i.Width,40.0/i.Height));var t=new Bitmap(Math.Max(1,(int)(i.Width*k)),Math.Max(1,(int)(i.Height*k)),PixelFormat.Format32bppPArgb);using(var g=Graphics.FromImage(t)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;g.DrawImage(i,0,0,t.Width,t.Height);}
   using(var h=new SHA256CryptoServiceProvider())return new Clip{Png=png,Thumb=t,Size=i.Size,Id="i"+Convert.ToBase64String(h.ComputeHash(png))};
 }
 public static int Revision{get;private set;}
 public static void Add(Clip c){
  Skipped="";
  if(c.Bytes>MaxBytes){Free(c);Skipped="The last copied item was too large to keep.";return;}
  Revision++;
  var old=Items.Find(x=>(x.Text==null)==(c.Text==null)&&x.Id==c.Id);if(old!=null){if(c!=old)Free(c);Items.Remove(old);Items.Insert(0,old);}else{
   if(c.Bytes+Items.Where(x=>x.Pinned).Sum(x=>x.Bytes)>MaxBytes){
    Free(c);Skipped="Unpin items to make room in clipboard history.";return;
   }
   Items.Insert(0,c);
  }
  Trim();
 }
 // When the limit is exceeded, the oldest unpinned item is dropped.
 public static void Trim(){
  long sum=Items.Sum(c=>c.Bytes);for(int n=Items.Count-1;n>0&&(Items.Count>Max||sum>MaxBytes);n--)if(!Items[n].Pinned){sum-=Items[n].Bytes;Free(Items[n]);Items.RemoveAt(n);}
 }
 public static List<Clip> Search(string q){
  q=(q??"").Trim();if(q=="")return Items.OrderBy(c=>c.Pinned?0:1).ToList();var cmp=CultureInfo.CurrentCulture.CompareInfo;
  return Items.Where(c=>{string t=c.Text??c.Title;return cmp.IndexOf(t,q,CompareOptions.IgnoreCase)>=0||t.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;}).OrderBy(c=>c.Pinned?0:1).ToList();
 }
 public static bool Pin(Clip c){if(!c.Pinned&&Items.Count(x=>x.Pinned)>=50)return false;c.Pinned=!c.Pinned;Save();return true;}
 public static void Remove(Clip c){Items.Remove(c);Free(c);if(c.Pinned)Save();}
 public static void Clear(bool pinned){foreach(var c in Items.Where(x=>pinned||!x.Pinned).ToList()){Items.Remove(c);Free(c);}if(pinned)Save();}
 // Only pinned items are written to disk, encrypted with the Windows user account.
 static void Save(){
  if(Env.ReadOnly)return;var keep=Items.Where(c=>c.Pinned).ToList();
  try{if(keep.Count==0){File.Delete(File_);return;}
   using(var m=new MemoryStream())using(var w=new BinaryWriter(m)){w.Write(1);w.Write(keep.Count);foreach(var c in keep){w.Write(c.Text!=null);if(c.Text!=null)w.Write(c.Text);else{w.Write(c.Png.Length);w.Write(c.Png);}}w.Flush();
    if(!Store.Write(File_,ProtectedData.Protect(m.ToArray(),null,DataProtectionScope.CurrentUser)))Notice.Show("Pinned item was not saved","The Isles data folder could not be written.");}
  }catch(Exception e){Env.Log("clips write failed "+e.GetType().Name);}
 }
 public static void Load(){
  if(loaded)return;loaded=true;
  try{if(!File.Exists(File_))return;using(var m=new MemoryStream(ProtectedData.Unprotect(File.ReadAllBytes(File_),null,DataProtectionScope.CurrentUser)))using(var r=new BinaryReader(m)){if(r.ReadInt32()!=1)return;int n=Math.Min(50,r.ReadInt32());for(int i=0;i<n;i++){Clip c;if(r.ReadBoolean()){string t=r.ReadString();c=new Clip{Text=t,Id=t};}else c=FromPng(r.ReadBytes(r.ReadInt32()));c.Pinned=true;if(!Items.Any(x=>(x.Text==null)==(c.Text==null)&&x.Id==c.Id))Items.Add(c);else Free(c);}}
  }catch(Exception e){Env.Log("clips read failed "+e.GetType().Name);try{if(!Env.ReadOnly)File.Copy(File_,File_+".bad",true);}catch{}}
 }
}

class RealClipboard:IClipSource {
 [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr h);
 [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
 public void Listen(bool on){if(App.ControlHandle==IntPtr.Zero)return;if(on)AddClipboardFormatListener(App.ControlHandle);else RemoveClipboardFormatListener(App.ControlHandle);}
 static int Number(IDataObject d,string f){var m=d.GetData(f) as MemoryStream;if(m==null||m.Length<4)return 0;var b=new byte[4];m.Position=0;m.Read(b,0,4);return BitConverter.ToInt32(b,0);}
 public bool Read(out bool allowed,out string text,out Image image){
  allowed=false;text=null;image=null;
  try{
   var d=Clipboard.GetDataObject();if(d==null)return false;allowed=Clips.Allowed(f=>d.GetDataPresent(f,false),f=>Number(d,f));if(!allowed)return true;
   if(d.GetDataPresent(DataFormats.UnicodeText,false))text=d.GetData(DataFormats.UnicodeText,false) as string;
   if(String.IsNullOrEmpty(text)&&d.GetDataPresent(DataFormats.Bitmap,true)&&!d.GetDataPresent(DataFormats.FileDrop,false))image=d.GetData(DataFormats.Bitmap,true) as Image;
   return true;
  }catch(ExternalException){return false;}catch(Exception e){Env.Log("clipboard read failed "+e.GetType().Name);return true;}
 }
 public bool Put(Clip c){
  try{if(c.Text!=null)Clipboard.SetDataObject(c.Text,true,5,40);else using(var m=new MemoryStream(c.Png))using(var i=new Bitmap(m))Clipboard.SetDataObject(i,true,5,40);return true;}catch(ExternalException){return false;}
 }
}

// Content of the selected item: the first lines of the text or the image itself. The image is opened only while selected.
class ClipView:Control {
 Clip c;Image img;public float K=1;
 public ClipView(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);SetStyle(ControlStyles.Selectable,false);AccessibleName="Preview";}
 public void Set(Clip n){if(n==c)return;c=n;Free();if(c!=null&&c.Png!=null)try{using(var m=new MemoryStream(c.Png))using(var i=Image.FromStream(m)){double k=Math.Min(1,Math.Min(Width/(double)i.Width,Height/(double)i.Height));var b=new Bitmap(Math.Max(1,(int)(i.Width*k)),Math.Max(1,(int)(i.Height*k)),PixelFormat.Format32bppPArgb);using(var g=Graphics.FromImage(b)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;g.DrawImage(i,0,0,b.Width,b.Height);}img=b;}}catch(Exception e){Env.Log("preview failed "+e.GetType().Name);}Invalidate();}
 void Free(){if(img!=null)img.Dispose();img=null;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);Ui.Fill(g,ClientRectangle,10*K,Look.Card);int p=(int)(10*K);var r=Rectangle.Inflate(ClientRectangle,-p,-(int)(8*K));
  if(c==null)Ui.Say(g,"Select an item to see its content",Font,Look.Sub,r,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
  else if(img!=null){double k=Math.Min(1,Math.Min(r.Width/(double)img.Width,r.Height/(double)img.Height));int w=(int)(img.Width*k),h=(int)(img.Height*k);g.DrawImage(img,r.X+(r.Width-w)/2,r.Y+(r.Height-h)/2,w,h);}
  else if(c.Text!=null){g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.SystemDefault;TextRenderer.DrawText(g,c.Text.Length>1500?c.Text.Substring(0,1500):c.Text,Font,r,Look.Text,TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis|TextFormatFlags.TextBoxControl|TextFormatFlags.NoPadding|TextFormatFlags.ExpandTabs);}
 }
 protected override void Dispose(bool d){if(d)Free();base.Dispose(d);}
}

class ClipSheet:Sheet {
 const int WD=424;readonly TextBox find;readonly Rows list;readonly ClipView view;List<Clip> shown=new List<Clip>();readonly Label state;readonly Btn rec,pin,del,copy;int seen=-1;
 public ClipSheet(IsleDock d):base(d,"Clipboard history",WD,Glyph.Clipboard){
  Clips.Load();Y=P(Look.Design=="midnight"?12:0);state=Line("",true,Pad,WD-2*Pad-120,36,0);state.AutoEllipsis=false;Y-=P(36);rec=Put(Flat("",()=>{Clips.Enable(!Clips.On);Fill();}),WD-Pad-108,0,108,34);rec.Top=Y;Y+=P(44);
  var f=Add(new Field(K,Body,Glyph.Search,Glyphs,"Search copied items"),Pad,WD-2*Pad,38,8);find=f.Box;find.AccessibleName="Search";find.TextChanged+=(s,e)=>Fill();
  list=Add(new Rows(P(52)){K=K,Font=Body,AccessibleName="Copied items",Name_=i=>shown[i].Title+(shown[i].Pinned?", pinned":"")},12,WD-24-8,52*5,8);list.Scroll.K=K;Put(list.Scroll,WD-18,0,7,52*5-8).Top=list.Top+P(4);
  list.Paint_=(g,r,i)=>{var c=shown[i];int x=r.Left+P(10);if(c.Thumb!=null){float k=Math.Min(1,Math.Min(P(44)/(float)c.Thumb.Width,P(36)/(float)c.Thumb.Height));float w=c.Thumb.Width*k,h=c.Thumb.Height*k;g.DrawImage(c.Thumb,x+(P(44)-w)/2,r.Top+(r.Height-h)/2,w,h);}else Ui.Icon(g,Glyph.Page,Glyphs,Look.Sub,new RectangleF(x,r.Top,P(44),r.Height));x+=P(54);int w2=r.Right-x-P(c.Pinned?38:10);
   if(c.Pinned)Ui.Icon(g,Glyph.Pin,Glyphs,Look.Accent,new RectangleF(r.Right-P(34),r.Top,P(22),r.Height));list.Line(g,c.Title,new Rectangle(x,r.Top+P(6),w2,P(21)),Look.Text,null);list.Line(g,(c.Pinned?"Pinned, kept after restart · ":"")+(c.Text==null?"Image":c.Text.Length+(c.Text.Length==1?" character":" characters")),new Rectangle(x,r.Top+P(27),w2,P(18)),Look.Sub,Small);};
  list.DoubleClick+=(s,e)=>Copy();list.SelectedIndexChanged+=(s,e)=>Pick();
  view=Add(new ClipView{K=K,Font=Small},Pad,WD-2*Pad,92,10);
  copy=Make(Shape.Main,Glyph.Copy,"Copy",Copy);pin=Flat("Pin",()=>{var c=Sel;if(c!=null&&!Clips.Pin(c))Notice.Show("Too many pinned items","Unpin one of the 50 pinned items first.");Fill();if(c!=null)list.SelectedIndex=shown.IndexOf(c);},Glyph.Pin);del=Flat("Delete",()=>{var c=Sel;if(c!=null)Clips.Remove(c);Fill();},Glyph.Delete);Row(copy,pin,del);
  Row(Flat("Clear unpinned",()=>{Clips.Clear(false);Fill();}),Confirm("Clear all","Clear pinned too?",()=>{Clips.Clear(true);Fill();}));
  Line("Copy, then paste with Ctrl+V where you need it.",true);Fill();Finish();ActiveControl=find;
 }
 Clip Sel{get{int i=list.SelectedIndex;return i>=0&&i<shown.Count&&Clips.Items.Contains(shown[i])?shown[i]:null;}}
 void Copy(){var c=Sel;if(c==null)return;if(Clips.Source.Put(c)){Clips.Add(c);Close();}else Notice.Show("Clipboard is busy","Another app is using the clipboard. Try again.");}
 void Pick(){var c=Sel;view.Set(c);copy.Enabled=pin.Enabled=del.Enabled=c!=null;string t=c!=null&&c.Pinned?"Unpin":"Pin";if(pin.Text!=t){pin.Text=pin.AccessibleName=t;pin.Glyph_=c!=null&&c.Pinned?Glyph.Unpin:Glyph.Pin;pin.Invalidate();}}
 void Fill(){
  int at=list.SelectedIndex;shown=Clips.Search(find.Text);list.Empty=find.Text.Trim()!=""?"Nothing matches this search":Clips.On?"Nothing copied yet":"History is off. Turn it on to keep what you copy.";list.Fill(shown.Count,at);Pick();seen=Clips.Revision;rec.Text=rec.AccessibleName=Clips.On?"Pause":"Turn on";rec.Glyph_=Clips.On?Glyph.Pause:Glyph.Play;rec.Invalidate();
  state.Text=Clips.Skipped!=""?Clips.Skipped:!Clips.On?"Off. Nothing is recorded.":Env.ReadOnly?"On for this preview only. Nothing is saved.":"On. Unpinned items stay in memory only.";
 }
 public override object Keep(){return new object[]{find.Text,list.SelectedIndex,list.TopIndex};}
 public override void Restore(object o){var a=o as object[];if(a==null)return;find.Text=(string)a[0];if((int)a[1]>=0&&(int)a[1]<list.Items.Count){list.SelectedIndex=(int)a[1];list.TopIndex=(int)a[2];}}
 public override void Tick(){if(seen!=Clips.Revision||Clips.Skipped!=""&&state.Text!=Clips.Skipped)Fill();}
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==Keys.Enter&&(find.Focused||list.Focused)){Copy();return true;}if((k==Keys.Down||k==Keys.Up)&&find.Focused&&list.Items.Count>0){list.SelectedIndex=Math.Max(0,Math.Min(list.Items.Count-1,list.SelectedIndex+(k==Keys.Down?1:-1)));return true;}
  return base.ProcessCmdKey(ref m,k);
 }
}
