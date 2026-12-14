using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

// Local files and the log; the shared part is in Bars.
static class Env {
 public static string Test{get{return Bars.Test;}}
 public static string Data{get{return Bars.Data;}set{Bars.Data=value;}}
 // Preview: reads settings, writes no persistent setting, and uses a separate log.
 public static bool ReadOnly{get{return Bars.ReadOnly;}set{Bars.ReadOnly=value;}}
 public static string Name(string s){return Bars.Name(s);}
 public static string FileIn(string n){return Bars.FileIn(n);}
 public static void Log(string s){Bars.Log(s);}
}

class Pin{public string Key="",Name="",Path="",Args="";public bool Packaged;}

class Settings {
 const string Head="isles-settings 1";
 public List<Pin> Pins=new List<Pin>();
 public List<string> Order=new List<string>();
 public bool MonitorOnly,Blur=true;
 public Dictionary<string,string> Opt=new Dictionary<string,string>();
 public string Theme="dark",Glass="auto",Motion="auto";
 static readonly string[] themes={"dark","light","auto"},glasses={"auto","solid","subtle","medium","clear","custom"},motions={"auto","on","off"};
 static string Clean(string s){return (s??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');}
 public static Settings Load(string file){
  var s=new Settings();
  try{
   if(!File.Exists(file))return s;
   var lines=File.ReadAllLines(file,Encoding.UTF8);
   if(lines.Length==0||lines[0]!=Head){if(!Env.ReadOnly)File.Copy(file,file+".bad",true);return s;}
   return Parse(lines.Skip(1));
  }catch(Exception e){Env.Log("settings read failed "+e.GetType().Name);}
  return s;
 }
 public static Settings Parse(IEnumerable<string> lines){
  var s=new Settings();
   foreach(var l in lines){
    var p=l.Split('\t');
    if(p[0]=="monitorOnly"&&p.Length==2)s.MonitorOnly=p[1]=="1";
    else if(p[0]=="blur"&&p.Length==2)s.Blur=p[1]!="0";
    else if(p[0]=="theme"&&p.Length==2&&themes.Contains(p[1]))s.Theme=p[1];
    else if(p[0]=="glass"&&p.Length==2&&glasses.Contains(p[1]))s.Glass=p[1];
    else if(p[0]=="motion"&&p.Length==2&&motions.Contains(p[1]))s.Motion=p[1];
    else if(p[0]=="opt"&&p.Length==3&&p[1]!="")s.Opt[p[1]]=p[2];
    else if(p[0]=="order"&&p.Length==2&&p[1]!=""&&!s.Order.Contains(p[1]))s.Order.Add(p[1]);
    else if(p[0]=="pin"&&p.Length==6&&p[1]!=""&&!s.Pins.Any(x=>x.Key==p[1]))s.Pins.Add(new Pin{Key=p[1],Name=p[2],Path=p[3],Args=p[4],Packaged=p[5]=="1"});
   }
  return s;
 }
 // Only closed and unpinned history is pruned; open apps keep their order even above the limit.
 public void Prune(ICollection<string> open){
  int extra=Order.Count-200;if(extra<=0)return;
  var keep=new HashSet<string>(open);foreach(var p in Pins)keep.Add(p.Key);
  Order.RemoveAll(k=>extra>0&&!keep.Contains(k)&&extra-->0);
 }
 public void Save(string file){
  if(Env.ReadOnly)return;
  try{
   var o=new List<string>{Head,"monitorOnly\t"+(MonitorOnly?"1":"0"),"theme\t"+Theme,"glass\t"+Glass,"blur\t"+(Blur?"1":"0"),"motion\t"+Motion};
   o.AddRange(Pins.Select(p=>String.Join("\t",new[]{"pin",Clean(p.Key),Clean(p.Name),Clean(p.Path),Clean(p.Args),p.Packaged?"1":"0"})));
   o.AddRange(Order.Select(k=>"order\t"+Clean(k)));
   o.AddRange(Opt.OrderBy(k=>k.Key,StringComparer.Ordinal).Select(k=>"opt\t"+Clean(k.Key)+"\t"+Clean(k.Value)));
   File.WriteAllLines(file+".tmp",o,new UTF8Encoding(false));
   if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);
  }catch(Exception e){Env.Log("settings write failed "+e.GetType().Name);}
 }
}

// Start with Windows: only the user's own Run key, written only when chosen from the menu.
static class Startup {
 const string Run="Software\\Microsoft\\Windows\\CurrentVersion\\Run";
 static string Command{get{return "\""+System.Windows.Forms.Application.ExecutablePath+"\"";}}
 // Tests replace these instead of using the real registry entry.
 public static Func<string> Read=()=>{try{using(var k=Registry.CurrentUser.OpenSubKey(Run))return k==null?null:k.GetValue("Isles") as string;}catch{return null;}};
 public static Action<string> Write=v=>{using(var k=Registry.CurrentUser.CreateSubKey(Run)){if(v!=null)k.SetValue("Isles",v);else k.DeleteValue("Isles",false);}};
 public static bool Enabled{
  get{return String.Equals(Read(),Command,StringComparison.OrdinalIgnoreCase);}
  set{if(Env.ReadOnly||Env.Test!=""&&Write.Method.DeclaringType==typeof(Startup))throw new InvalidOperationException("Not available in preview.");Write(value?Command:null);}
 }
}
