using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

// Adalardaki sabit düğmeler ile modüller arasındaki bağ. Kapalı modülün hiçbir zamanlayıcısı ya da penceresi yoktur.
static partial class Modules {
 // Yalnız gerçekten bulunan donanımın göstergesi çıkar.
 public static List<string> Indicators{get{
  var a=new List<string>();
  if(Sys.HasAudio&&Prefs.On("ind.volume",true))a.Add("#volume");
  if((Sys.Wifi!=Link.None||Sys.Wired)&&Prefs.On("ind.network",true))a.Add("#network");
  if(Sys.Bluetooth!=Link.None&&Prefs.On("ind.bluetooth",true))a.Add("#bluetooth");
  if(Sys.Power.Present&&Prefs.On("ind.battery",true))a.Add("#battery");
  if(App.Live&&Prefs.On("ind.tray",true))a.Add("#tray");
  return a;}}
 public static string SystemStamp{get{return String.Join("",Indicators.Select(i=>{string g;bool d;Glyph(i,out g,out d);return g+d;}));}}
 public static void Glyph(string id,out string g,out bool dim){
  dim=false;g="";
  if(id=="#volume"){dim=Sys.Muted;g=Sys.Muted?"":Sys.Volume<=0?"":Sys.Volume<.34f?"":Sys.Volume<.67f?"":"";}
  else if(id=="#network"){if(Sys.Wifi==Link.Connected)g="";else if(Sys.Wired)g="";else{g="";dim=true;}}
  else if(id=="#bluetooth"){g="";dim=Sys.Bluetooth!=Link.Connected;}
  else if(id=="#battery"){int n=Math.Max(0,Math.Min(10,(int)Math.Round(Sys.Power.Percent/10.0)));g=Sys.Power.Charging||Sys.Power.Plugged?(n==10?"":((char)(0xE85A+n)).ToString()):n==10?"":((char)(0xE850+n)).ToString();}
  else if(id=="#tray")g="";
  else if(id=="#capture")g=global::Glyph.Note;
  else if(id=="#clips")g=global::Glyph.Clipboard;
  else if(id=="#shelf")g=global::Glyph.Shelf;
  else if(id=="#search")g=global::Glyph.Search;
 }
 public static string NetworkText{get{return Sys.Wifi==Link.Connected?"Wi-Fi: connected":Sys.Wired?"Wired network: connected"+(Sys.Wifi==Link.Off?" · Wi-Fi: off":""):Sys.Wifi==Link.Off?"Wi-Fi: off":Sys.Wifi==Link.Disconnected?"Wi-Fi: not connected":Sys.Wifi==Link.None?"No Wi-Fi adapter":"Wi-Fi: state not available";}}
 public static string BluetoothText{get{return Sys.Bluetooth==Link.Connected?"Bluetooth: on":Sys.Bluetooth==Link.Off?"Bluetooth: off":Sys.Bluetooth==Link.None?"No Bluetooth adapter":"Bluetooth: state not available";}}
 public static string BatteryText{get{var p=Sys.Power;return !p.Present?"No battery":"Battery: "+p.Percent+"%"+(p.Charging?" · charging":p.Plugged?" · plugged in":p.Minutes>0?" · about "+p.Minutes/60+" h "+p.Minutes%60+" min left":"");}}
 public static string VolumeText{get{return !Sys.HasAudio?"No sound output":"Volume: "+(int)Math.Round(Sys.Volume*100)+"%"+(Sys.Muted?" · muted":"");}}
 public static string Hint(string id){
  if(id=="#capture")return "New note · Right-click for all notes";
  if(id=="#clips")return "Clipboard history";
  if(id=="#shelf")return "File shelf · Drop files here";
  if(id=="#search")return "Search apps, notes and files";
  return id=="#volume"?VolumeText+" · Scroll to change, middle-click to mute":id=="#network"?NetworkText:id=="#bluetooth"?BluetoothText:id=="#battery"?BatteryText:id=="#tray"?"Show hidden icons":ToolsHint;
 }
 public static void VolumeStep(int d){Sys.Step(d);}
 public static void ToggleMute(){Sys.ToggleMute();}
 public static Func<string,bool> OpenUri=u=>{try{using(Process.Start(new ProcessStartInfo(u){UseShellExecute=true})){}return true;}catch(Exception e){Env.Log("uri failed "+e.GetType().Name);Notice.Show("Windows could not open this page",u);return false;}};
 public static void Click(IsleDock d,string id){
  if(id=="#clock")Sheet.Toggle(d,"calendar",()=>Create(d,"calendar"));
  else if(id=="#tray")TrayFlyout.Show(d);
  else if(id=="#capture"||id=="#clips"||id=="#search"||id=="#shelf")Open(d,id.Substring(1));
  else Sheet.Toggle(d,"system",()=>Create(d,"system"));
 }
}
