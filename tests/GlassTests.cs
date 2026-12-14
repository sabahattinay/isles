using System;
using System.Linq;
using System.Windows.Forms;
static partial class Tests {
 static void GlassTests(){
  ClearModel();ClearOpt();
  var s=Model.Set;
  s.Glass="solid";s.Opt["opacity"]="85";s.Opt["glass.force"]="1";
  Look.SysTransparency=false;Look.Apply(s,false,false);
  Ok("G91","solid overrides stale opacity",Look.Alpha==255&&!Look.Blur);
  Look.SetGlass(s,"clear");Look.Apply(s,false,false);
  Ok("G91","explicit clear without Windows effects",Look.Alpha<255&&!Look.Blur,Look.Percent.ToString());
  Look.SetGlass(s,"auto");Look.Apply(s,false,false);
  Ok("G91","auto resumes Windows",Look.Alpha==255&&!s.Opt.ContainsKey("glass.force"));
  Look.SetGlass(s,"solid");Look.Refresh(s);
  var d=OneDock();SettingsSheet.Page_(0);Modules.Open(d,"settings");Pump(300);
  Func<Choice> preset=()=>AllOf(Sheet.Current).OfType<Choice>().First(x=>x.AccessibleName=="Glass");
  Func<Num> slider=()=>AllOf(Sheet.Current).OfType<Num>().First(x=>x.AccessibleName=="Opacity, %");
  preset().SelectedIndex=4;Pump(500);
  Ok("G91","clear islands keep settings opaque",Look.Percent<100&&slider().Value==Look.Percent&&Sheet.Current.Opacity==1);
  slider().Value=89;Pump(500);
  Ok("G91","manual opacity is custom",preset().Text=="Custom"&&slider().Value==89&&Settings.Load(Env.FileIn("settings.txt")).Glass=="custom");
  preset().SelectedIndex=1;Pump(500);
  Ok("G91","solid resets slider and panel",Look.Alpha==255&&slider().Value==100&&Sheet.Current.Opacity==1&&!s.Opt.ContainsKey("opacity"));
  Shot(Sheet.Current,"solid91.png");
  slider().Value=85;Pump(500);
  using(var menu=App.BuildMenu(App.Docks[0],null)){
   var set=menu.Items.OfType<ToolStripMenuItem>().First(i=>i.Text=="Settings");
   var glass=set.DropDownItems.OfType<ToolStripMenuItem>().First(i=>i.Text=="Glass");
   glass.DropDownItems.OfType<ToolStripMenuItem>().First(i=>i.Text=="Solid").PerformClick();
  }
  Pump(400);Ok("G91","context menu also resets opacity",Look.Alpha==255&&!s.Opt.ContainsKey("opacity")&&preset().Text=="Solid"&&slider().Value==100);
  Sheet.CloseAll();ClearOpt();
  Sys.Stop();Sys.Audio=new FakeAudio();Sys.ReadAudio();
  Sys.Wifi=Link.Connected;Sys.Bluetooth=Link.Connected;Sys.Power=Sys.FromRaw(1,0,100,0);
  Look.SetGlass(s,"custom",72);
  foreach(var theme in new[]{"midnight","paper","orbit"}){
   Look.Choose(s,theme);Look.Refresh(s);d=OneDock();
   foreach(var kind in kinds7.Concat(new[]{"search","capture"})){
    Modules.Open(d,kind);Pump(35);
    Ok("G94",theme+" "+kind+" opaque over glass",Sheet.Current.Opacity==1&&Sheet.Current.BackColor.A==255&&Look.Alpha<255);
    if(theme=="midnight"&&(kind=="system"||kind=="calendar"))Shot(Sheet.Current,kind+"94.png");
    Sheet.CloseAll();
   }
  }
  s.Motion="on";Look.Refresh(s);Modules.Open(d,"system");
  Ok("G94","panel settles opaque after animation",Wait(()=>!Sheet.Current.Moving)&&Sheet.Current.Opacity==1);
  Sheet.CloseAll();Sys.Stop();ClearOpt();
 }
}
