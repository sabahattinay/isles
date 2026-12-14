using System;
using System.Linq;
using System.Windows.Forms;

// Productivity tools. None of them reads a file until its panel is opened; the clipboard is listened to only when enabled.
static partial class Modules {
 public static bool Tools{get{return Prefs.On("tools",true);}}
 public static string ToolsStamp{get{return Clips.On?"c":"";}}
 public static string ToolsHint{get{return "Tools"+(Clips.On?" · Clipboard history is on":"");}}
 public static Sheet Create(IsleDock d,string kind){
  if(kind=="capture")return new CaptureSheet(d);
  if(kind=="search")return new SearchSheet(d);
  return kind=="pomodoro"?new PomodoroSheet(d):kind=="clips"?new ClipSheet(d):kind=="notes"?new NotesSheet(d):kind=="shelf"?new ShelfSheet(d):kind=="settings"?new SettingsSheet(d):kind=="system"?new SystemSheet(d):kind=="calendar"?new CalendarSheet(d):(Sheet)new SpacesSheet(d);
 }
 public static void Open(IsleDock d,string kind){
Sheet.Toggle(d,kind,()=>Create(d,kind));
 }
 public static ToolStripMenuItem TopMenu(){
  var top=new ToolStripMenuItem("Keep a window on top"){Tag=global::Glyph.Pin};
  foreach(var i in Model.Items)foreach(var w in i.Wins.Where(x=>!x.Iconic)){var h=w.H;string t=w.Title.Length>50?w.Title.Substring(0,50)+"…":w.Title;top.DropDownItems.Add(new ToolStripMenuItem(t.Replace("&","&&"),null,(s,a)=>Tops.Toggle(h)){Checked=Tops.Has(h)});if(top.DropDownItems.Count>=30)break;}
  if(Tops.Count>0){top.DropDownItems.Add(new ToolStripSeparator());top.DropDownItems.Add("Undo all",null,(s,a)=>Tops.ReleaseAll());}
  top.Enabled=top.DropDownItems.Count>0;return top;
 }
 public static ContextMenuStrip ToolsMenu(IsleDock d){
  var m=new Menu_(d.S);Action<string,string,string> add=(g,t,k)=>m.Put(g,t,()=>Open(d,k));
  add(global::Glyph.Search,"Search","search");add(global::Glyph.Note,"New note","capture");add(global::Glyph.Clock,"Pomodoro and statistics…","pomodoro");add(global::Glyph.Clipboard,"Clipboard history"+(Clips.On?"":" (off)")+"…","clips");add(global::Glyph.Note,"Quick notes…","notes");add(global::Glyph.Shelf,"File shelf…","shelf");add(global::Glyph.Spaces,"Workspaces…","spaces");
  m.Items.Add(new ToolStripSeparator());m.Items.Add(TopMenu());return m;
 }

 public static void DropFiles(IsleDock d,string[] files){if(files==null)return;Shelf.Add(files);var s=Sheet.Current as ShelfSheet;if(s!=null&&s.Home==d)s.Fill();else{Sheet.CloseAll();Open(d,"shelf");}}
}
