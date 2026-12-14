using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
static partial class Tests {
 static void QuickTests(){
 Ok("09","hidden icons EN and TR",TrayFlyout.Matches("SystemTray.NormalButton","SystemTrayIcon","Show Hidden Icons")&&TrayFlyout.Matches("SystemTray.NormalButton","SystemTrayIcon","Gizli simgeleri göster"));
 Ok("09","expanded tray button",TrayFlyout.Matches("SystemTray.NormalButton","SystemTrayIcon","Show Hidden Icons Hide"));
 Ok("09","never invoke microphone or app icons",!TrayFlyout.Matches("SystemTray.AccentButton","SystemTrayIcon","Microphone")&&!TrayFlyout.Matches("SystemTray.NormalButton","NotifyItemIcon","Show Hidden Icons"));
 ClearModel();ClearOpt();Model.Set.Motion="off";Model.Set.Glass="clear";Prefs.Put("glass.force","1");Prefs.Put("size","90");Look.Refresh(Model.Set);
 Sys.Power=Sys.FromRaw(0,0,82,15120);Sys.Wifi=Link.Connected;Sys.Bluetooth=Link.Connected;Sys.Audio=new FakeAudio();Sys.ReadAudio();
 App.Live=true;var d=OneDock();Model.Merge(new[]{Fake("One",1,d.Monitor.H),Fake("Two",1,d.Monitor.H)});d.UpdateDock();
 using(var b=d.Draw())b.Save(Path.Combine(Path.GetDirectoryName(Self),"dock.png"));
 Action<string,uint> tap=(id,msg)=>{var pt=LP(d.Width/2,d.CellCenter(id)-d.Top);SendMessageW(d.Handle,msg,(IntPtr)1,pt);Pump(130);};
 tap("#capture",0x201);
 var s=Sheet.Current;var box=AllOf(s).OfType<NoteTextBox>().First();
 Ok("08","direct capture",s is CaptureSheet&&s.Bounds.Right<=d.Left&&s.ActiveControl==box);
 box.Text="İstanbul gezisi\r\nKaraköy";Sheet.CloseAll();
 tap("#capture",0x204);Ok("08","right click notes and autosave",Sheet.Current is NotesSheet&&((NotesSheet)Sheet.Current).Text_.Contains("Karaköy"));Sheet.CloseAll();
 string longLine="Yarın sabah toplantıdan önce son haftanın test sonuçlarını kontrol et ve raporu güncelle.";
 tap("#capture",0x201);AllOf(Sheet.Current).OfType<NoteTextBox>().First().Text=longLine;Sheet.CloseAll();
 tap("#capture",0x204);var note=(NotesSheet)Sheet.Current;
 Ok("082","long single-line note wraps without changing file",note.Box.Note==longLine&&note.Text_==longLine&&Notes.Read(note.Open)==longLine);
 note.Box.AppendText("!");Sheet.CloseAll();tap("#capture",0x204);
 Ok("082","edit and reopen",((NotesSheet)Sheet.Current).Text_==longLine+"!");Sheet.CloseAll();
 Model.Set.Motion="on";Look.Refresh(Model.Set);tap("#capture",0x201);int prev=d.CellCenter("#capture");
 Model.Merge(Enumerable.Range(0,8).Select(i=>Fake("App"+i,1,d.Monitor.H)));d.UpdateDock();Pump(850);
 int anchor=d.CellCenter("#capture");Ok("082","panel tracks animated dock",anchor!=prev&&Math.Abs(Sheet.Current.Top+Sheet.Current.Height/2-anchor)<=1);
 Sheet.CloseAll();Model.Set.Motion="off";Look.Refresh(Model.Set);
 tap("#search",0x201);s=Sheet.Current;var field=AllOf(s).OfType<Field>().First();var results=AllOf(s).OfType<Rows>().First();Ok("082","no partial search row",results.ClientSize.Height%results.ItemHeight==0);field.Box.Text="karaköy";Pump(240);var rows=AllOf(s).OfType<Rows>().First();
 Ok("08","note search and calculation",rows.Items.Count==1&&SearchSheet.Calc("25*4")=="100"&&SearchSheet.Calc("3/0")==null);
 field.Box.Text="claude";Pump(240);
 var claude=new AppItem{Name="Claude",Packaged=true,Path="Claude_test!Claude",Key="app:claude_test!claude"};
 var known=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
 ((SearchSheet)s).AddApps(new[]{claude,claude},known);field.Box.Text="claude ";Pump(240);
 Ok("083","packaged app found once and selected",rows.Items.Count==1&&Convert.ToString(rows.SelectedItem)=="Claude");
 Sheet.CloseAll();foreach(string id in new[]{"#shelf","#clips","#clock"}){tap(id,0x201);Ok("08",id,Sheet.Current!=null&&d.Monitor.Bounds.Contains(Sheet.Current.Bounds));Sheet.CloseAll();}
 using(var menu=App.BuildMenu(d,null))Ok("08","secondary tools",menu.Items.OfType<ToolStripMenuItem>().Any(x=>x.Text=="Tools"&&x.DropDownItems.Count>=7));
 foreach(int dpi in new[]{96,144,192})foreach(var b in new[]{new Rectangle(0,0,1280,720),new Rectangle(-1440,-800,1440,2560)}){
  var mon=new Mon{H=new IntPtr(951),Bounds=b,Work=b,Dpi=dpi,Id="Test",Device="none"};
  App.SyncMonitors(new System.Collections.Generic.List<Mon>{mon});d=App.Docks[0];d.UpdateDock();
  using(var image=d.Draw()){
   var starts=new System.Collections.Generic.List<int>();var ends=new System.Collections.Generic.List<int>();
   bool last=false;
   for(int y=0;y<image.Height;y++){
    bool ink=image.GetPixel(image.Width/2,y).A>128;
    if(ink&&!last)starts.Add(y);
    if(!ink&&last)ends.Add(y);
    last=ink;
   }
   bool centered=starts.Count==3&&ends.Count==3&&Math.Abs(starts[0]+ends[2]-image.Height)<=Math.Ceiling(d.S)+1;
   bool spaced=centered&&Math.Abs(starts[1]-ends[0]-10*d.S)<=2&&Math.Abs(starts[2]-ends[1]-10*d.S)<=2;
   Ok("G95","right dock centered and spaced "+b.Size+" "+dpi,spaced,String.Join(",",starts)+" / "+String.Join(",",ends));
   if(b.Height==2560&&dpi==96)image.Save(Path.Combine(Path.GetDirectoryName(Self),"center95.png"));
  }
  int[] cells=new[]{"#pomo","#capture","#clips","#shelf","#search","","#clock"}.Select(d.CellCenter).Where(x=>x!=IsleDock.None).ToArray();
  Ok("08",b.Size+" "+dpi,cells.Length==7&&cells.SequenceEqual(cells.OrderBy(x=>x))&&cells.First()>b.Top&&cells.Last()<b.Bottom&&d.ShownCount>=1&&b.Contains(d.Bounds),String.Join(",",cells));
 }
 App.Live=false;
 }
}
