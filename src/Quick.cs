using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

class CaptureEditor:NoteTextBox {
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);if(m.Msg==0xF&&TextLength==0)Ui.Cue(this,"Start typing…");
 }
}
class CaptureSheet:Sheet {
 readonly NoteTextBox edit; readonly Timer delay=new Timer{Interval=600};
 string file;bool dirty;readonly Status state;
 public CaptureSheet(IsleDock d):base(d,"New note",Fit(d,416),Glyph.Note){
  int h=Room(264,180);
  edit=Put(new CaptureEditor{Multiline=true,AcceptsReturn=true,WordWrap=true,BorderStyle=BorderStyle.None,MaxLength=0,Font=F(Faces.Body,17),BackColor=Look.Back,ForeColor=Look.Text,AccessibleName="New note"},Pad,12,W-2*Pad,h-54);
  HeadBtn(Glyph.Page,"All notes",()=>{var d0=Home;Sheet.CloseAll();Modules.Open(d0,"notes");});
  Put(new Words{Font=Small,ForeColor=Look.Sub,Text="Esc to close",BackColor=Look.Back,TextAlign=ContentAlignment.MiddleLeft},Pad,h-36,118,24);
  state=Put(new Status{K=K,Font=Small,Icons=F(Faces.Icon,13),BackColor=Look.Back},Pad+120,h-36,W-2*Pad-120,24);
  state.Set("",Env.ReadOnly?"Preview only":"Autosave on",Look.Sub);
  Page.Paint+=(s,e)=>{using(var p=new Pen(Look.Edge))e.Graphics.DrawLine(p,P(Pad),P(h-45),P(W-Pad),P(h-45));};
  edit.TextChanged+=(s,e)=>{dirty=true;if(!Env.ReadOnly)state.Set("","Saving…",Look.Sub);delay.Stop();delay.Start();};
  delay.Tick+=(s,e)=>SaveNote();ActiveControl=edit;Finish(h+Head);
 }
 void SaveNote(){
  delay.Stop();if(!dirty)return;string t=edit.Text;
  if(file==null&&String.IsNullOrWhiteSpace(t)){dirty=false;state.Set("",Env.ReadOnly?"Preview only":"Autosave on",Look.Sub);return;}
  if(file==null)file=Notes.NewName();
  NotesSheet.Forget();dirty=!Notes.Write(file,t);if(dirty){Notes.Keep(file,t);state.Set("","Not saved · retrying",Look.Sub);delay.Start();}else if(!Env.ReadOnly)state.Set(Glyph.Check,"Saved",Look.Mint);
 }
 protected override void OnFormClosing(FormClosingEventArgs e){
  SaveNote();if(dirty&&file!=null)Notice.Show("Note kept in memory","Open Quick notes before quitting to retry saving.");
  base.OnFormClosing(e);
 }
 public override object Keep(){SaveNote();return new object[]{file,edit.Text,edit.SelectionStart,edit.SelectionLength};}
 public override void Restore(object state){var a=state as object[];if(a==null)return;file=(string)a[0];edit.Text=(string)a[1];edit.Select((int)a[2],(int)a[3]);}
 protected override void Dispose(bool d){if(d)delay.Dispose();base.Dispose(d);}
}
class SearchSheet:Sheet {
 class Hit {public string Title,Type,Icon,More;public Action Go;}
 readonly List<Hit> index=new List<Hit>();List<Hit> hits=new List<Hit>();
 readonly Rows list;readonly Field field;
 readonly Timer debounce=new Timer{Interval=100};
 public SearchSheet(IsleDock d):base(d,"Search",Fit(d,466),Glyph.Search){
  int room=Room(450,240);
  int rows=Math.Max(1,P(room-68)/P(46));
  field=Put(new Field(K,Body,Glyph.Search,Glyphs,"Apps, notes, files or 25 * 4"),Pad,6,W-2*Pad,40);
  field.Box.AccessibleName="Search";ActiveControl=field;
  list=Put(new Rows(P(46)){K=K,Font=Body,AccessibleName="Results",Empty="No matches",Name_=i=>hits[i].Title},14,56,W-32,room-68);
  list.Height=rows*list.ItemHeight;list.Scroll.K=K;Put(list.Scroll,W-15,58,6,room-72).Height=list.Height-P(4);
  list.Paint_=(g,r,i)=>{if(i>=hits.Count)return;var a=hits[i];Ui.Icon(g,a.Icon,Glyphs,Look.Mint,new RectangleF(r.X+P(8),r.Y,P(28),r.Height));
   list.Line(g,a.Title,new Rectangle(r.X+P(42),r.Y,r.Width-P(132),r.Height),Look.Text,Body);
   list.Line(g,a.Type,new Rectangle(r.Right-P(84),r.Y,P(78),r.Height),Look.Sub,Small);};
  list.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&list.IndexFromPoint(e.Location)>=0)Choose();};
  debounce.Tick+=(s,e)=>Filter();field.Box.TextChanged+=(s,e)=>{debounce.Stop();debounce.Start();};
  AddHit("New note","Action",Glyph.Note,()=>Modules.Open(d,"capture"),"yeni not");
  AddHit("Quick notes","Action",Glyph.Note,()=>Modules.Open(d,"notes"),"notlar");
  AddHit("Pomodoro","Timer",Glyph.Clock,()=>Modules.Open(d,"pomodoro"),"odak");
  AddHit("Clipboard history","Tool",Glyph.Clipboard,()=>Modules.Open(d,"clips"),"pano");
  AddHit("File shelf","Tool",Glyph.Shelf,()=>Modules.Open(d,"shelf"),"dosya rafı");
  AddHit("Workspaces","Tool",Glyph.Spaces,()=>Modules.Open(d,"spaces"));
  AddHit("Settings","Tool",Glyph.Settings,()=>Modules.Open(d,"settings"),"ayarlar");
  foreach(var app in Model.Items.ToArray()){
   string alias=app.Packaged?app.Path.Split('!')[0].Split('_')[0]:Path.GetFileNameWithoutExtension(app.Path);
   AddHit(app.Name,"App",Glyph.Window,()=>OpenApp(app),alias);
  }
  Shelf.Load();foreach(var path in Shelf.Items)AddHit(Path.GetFileName(path),"Shelf",Glyph.Shelf,()=>Launch(path));
  Filter();Finish(Head+68+(int)Math.Ceiling(list.Height/K));
  Shown+=(s,e)=>{field.Box.Focus();IndexFiles();};
 }
 void AddHit(string title,string type,string icon,Action go,string more=""){index.Add(new Hit{Title=title??"",Type=type,Icon=icon,Go=go,More=more});}
 void IndexFiles(){
  var files=Notes.List();
  foreach(var file in files){var t=Notes.Read(file);if(t==null)continue;
   AddHit(Notes.Title(t),"Note",Glyph.Note,()=>{Modules.Open(Home,"notes");var n=Current as NotesSheet;if(n!=null)n.SelectFile(file);},t);}
  Filter();if(Env.Test!="")return;
  System.Threading.ThreadPool.QueueUserWorkItem(_=>{
   var paths=new List<string>();
   try{foreach(var folder in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}){
    string root=Environment.GetFolderPath(folder);if(!String.IsNullOrEmpty(root))Collect(root,paths,0);}
    var apps=InstalledApps();
    if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(()=>{
     if(IsDisposed)return;var known=new HashSet<string>(index.Where(x=>x.Type=="App").Select(x=>x.Title),StringComparer.OrdinalIgnoreCase);
     AddApps(apps,known);
     foreach(var path in paths){string title=Path.GetFileNameWithoutExtension(path);if(known.Add(title))AddHit(title,"App",Glyph.Window,()=>Launch(path));}Filter();
    }));
   }catch(InvalidOperationException){}catch(Exception ex){Env.Log("search "+ex.GetType().Name);}
  });
 }
 static void OpenApp(AppItem app){
  var live=Model.Items.FirstOrDefault(a=>a.Key==app.Key);
  if(live!=null&&live.Wins.Count>0)Model.Activate(live.Wins[0].H,false);
  else Model.Launch(app);
 }
 internal void AddApps(IEnumerable<AppItem> apps,HashSet<string> known){
  foreach(var app in apps)if(known.Add(app.Name))AddHit(app.Name,"App",Glyph.Window,()=>OpenApp(app));
 }
 // Başlat menüsünde .lnk dosyası olmayan Windows uygulamaları. Yalnız arama açıldığında çalışır.
 internal static List<AppItem> InstalledApps(){
  var result=new List<AppItem>();
  dynamic shell=null,folder=null,items=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
   folder=shell.NameSpace("shell:AppsFolder");items=folder.Items();
   int count=items.Count;
   for(int n=0;n<count;n++){
    dynamic item=null;
    try{
     item=items.Item(n);if(item==null)continue;
     string id=item.Path,name=item.Name;
     if(String.IsNullOrWhiteSpace(name)||String.IsNullOrEmpty(id)||!id.Contains("!")||id.Contains("\\"))continue;
     result.Add(new AppItem{Name=name,Path=id,Key="app:"+id.ToLowerInvariant(),Packaged=true});
    }catch(COMException){}finally{if(item!=null)Marshal.ReleaseComObject(item);}
   }
  }catch(Exception e){Env.Log("app search "+e.GetType().Name);}
  finally{
   if(items!=null)Marshal.ReleaseComObject(items);
   if(folder!=null)Marshal.ReleaseComObject(folder);
   if(shell!=null)Marshal.ReleaseComObject(shell);
  }
  return result;
 }
 static void Collect(string dir,List<string> paths,int depth){
  if(depth>5||paths.Count>=1500)return;
  try{paths.AddRange(Directory.GetFiles(dir,"*.lnk"));foreach(var sub in Directory.GetDirectories(dir))if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0)Collect(sub,paths,depth+1);}
  catch(IOException){}catch(UnauthorizedAccessException){}
 }
 static void Launch(string path){try{using(Process.Start(new ProcessStartInfo(path){UseShellExecute=true})){}}
  catch(Exception){Notice.Show("Could not open item","Check that it is still available.");}}
 internal static string Calc(string q){
  var m=Regex.Match(q,@"^\s*(-?\d{1,18}(?:[.,]\d{1,8})?)\s*([+\-*/])\s*(-?\d{1,18}(?:[.,]\d{1,8})?)\s*$");
  if(!m.Success)return null;
  try{decimal a=Decimal.Parse(m.Groups[1].Value.Replace(',','.'),CultureInfo.InvariantCulture),b=Decimal.Parse(m.Groups[3].Value.Replace(',','.'),CultureInfo.InvariantCulture);
   string op=m.Groups[2].Value;return (op=="+"?a+b:op=="-"?a-b:op=="*"?a*b:a/b).ToString("G15",CultureInfo.CurrentCulture);}
  catch(ArithmeticException){return null;}
 }
 static bool Match(string t,string q){return t!=null&&(t.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||CultureInfo.GetCultureInfo("tr-TR").CompareInfo.IndexOf(t,q,CompareOptions.IgnoreCase)>=0);}
 string filtered;
 void Filter(){
  debounce.Stop();string q=field.Box.Text.Trim();var previous=filtered==q&&list.SelectedIndex>=0&&list.SelectedIndex<hits.Count?hits[list.SelectedIndex]:null;filtered=q;
  hits=index.Where(x=>q==""||Match(x.Title,q)||Match(x.More,q)).OrderBy(x=>q==""?0:String.Equals(x.Title,q,StringComparison.OrdinalIgnoreCase)?0:x.Title.StartsWith(q,StringComparison.OrdinalIgnoreCase)?1:Match(x.Title,q)?2:3).ToList();
  string answer=Calc(q);if(answer!=null)hits.Insert(0,new Hit{Title=answer,Icon=Glyph.Quick,Type="Result",Go=null});
  int i=previous!=null&&hits.Count>0&&String.Equals(hits[0].Title,q,StringComparison.OrdinalIgnoreCase)?0:Math.Max(0,hits.IndexOf(previous));list.Fill(hits.Count,i);if(i==0&&hits.Count>0)list.TopIndex=0;
 }
 void Choose(){if(debounce.Enabled)Filter();int i=list.SelectedIndex;if(i<0||i>=hits.Count)return;var go=hits[i].Go;if(go==null)return;CloseAll();go();}
 protected override bool ProcessCmdKey(ref Message m,Keys k){
  if(k==Keys.Enter){Choose();return true;}
  if(k==Keys.Down||k==Keys.Up){if(debounce.Enabled)Filter();if(hits.Count>0)list.SelectedIndex=Math.Max(0,Math.Min(hits.Count-1,list.SelectedIndex+(k==Keys.Down?1:-1)));return true;}
  return base.ProcessCmdKey(ref m,k);
 }
 protected override void Dispose(bool d){if(d)debounce.Dispose();base.Dispose(d);}
}
