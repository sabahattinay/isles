using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
static partial class Tests {
 static void TextTests(){
  ClearModel();ClearOpt();Sys.Stop();App.Live=false;
  var au=new FakeAudio{DeviceName="BenQ EW270Q (5- HD Audio Driver for Display Audio)",V=.48f};
  Sys.Audio=au;Sys.ReadAudio();Sys.Wifi=Link.Connected;Sys.Bluetooth=Link.Connected;Sys.Power=Sys.FromRaw(1,0,100,0);
  Console.WriteLine("FONT "+Faces.Body);
  foreach(string theme in new[]{"midnight","paper","orbit"})foreach(int dpi in new[]{96,120,144,192}){
   Look.Choose(Model.Set,theme);Look.Refresh(Model.Set);var d=OneDock(dpi);
   Modules.Open(d,"system");var panel=Sheet.Current;
   var c=AllOf(panel).OfType<Choice>().First();
      if(theme=="midnight"||dpi==96)Shot(panel,theme+dpi+"final96.png");
   var device=(OutputChoice)c;
   var lines=device.Lines();
   bool fits=lines.Length==2&&Ui.Wide(null,lines[0],device.Strong)<=device.TextWidth&&Ui.Wide(null,lines[1],device.Small)<=device.TextWidth&&device.AccessibleDescription==au.DeviceName;
   foreach(var tile in AllOf(panel).OfType<Btn>().Where(x=>x.Style_==Shape.Tile))
    fits&=Ui.Wide(null,tile.Detail,tile.Small)<=tile.Width-(int)(50*tile.K);
   foreach(var btn in AllOf(panel).OfType<Btn>().Where(x=>x.GetType()==typeof(Btn)&&x.Style_==Shape.Quiet))
    fits&=Ui.Wide(null,btn.Text,btn.Font)+Math.Ceiling(39*btn.K)<=btn.Width;
   Ok("T96","full name and status "+theme+" "+dpi,fits);
   Ok("T96",theme+" "+dpi,Cut(panel)==""&&c.Text==au.DeviceName,Cut(panel));
   Sheet.CloseAll();
  }
  int total=0;string errors="";App.shift=0;
  foreach(string theme in new[]{"midnight","paper","orbit"}){
   Look.Choose(Model.Set,theme);Look.Refresh(Model.Set);
   foreach(var b in new[]{new Rectangle(-4480,991,1920,1080),new Rectangle(-1366,-768,1366,768),new Rectangle(0,0,1440,2560),new Rectangle(3000,-1500,1280,720)})
   foreach(int dpi in new[]{96,120,144,192})foreach(string edge in new[]{"right","left","top","bottom"}){
    Model.Set.Opt["edge"]=edge;
    App.SyncMonitors(new System.Collections.Generic.List<Mon>{new Mon{H=new IntPtr(900),Bounds=b,Work=b,Dpi=dpi,Id="L",Device="none"}});
    var dock=App.Docks[0];Modules.Open(dock,"system");var s=Sheet.Current;total++;
    if(!b.Contains(s.Bounds)||s.Bounds.IntersectsWith(dock.Bounds)||Cut(s)!="")errors+=theme+" "+edge+" "+b.Size+" "+dpi+" "+s.Bounds+" "+Cut(s)+"; ";
    Sheet.CloseAll();
   }
  }
  Ok("T96",total+" System layouts with real-length audio name",errors=="",errors);
  Sys.Stop();ClearOpt();
 }
}
