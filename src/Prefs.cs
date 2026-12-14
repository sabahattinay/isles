using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

// The single place where options are read. Invalid values fall back to the default and out-of-range values to the limit.
static class Prefs {
 static Settings S{get{return Model.Set;}}
 public static string Get(string k,string d){return Get(S,k,d);}
 public static string Get(Settings s,string k,string d){string v;return s.Opt.TryGetValue(k,out v)?v:d;}
 public static bool On(string k,bool d){string v=Get(k,"");return v=="1"||(v!="0"&&d);}
 public static int Num(string k,int d,int min,int max){return Num(S,k,d,min,max);}
 public static int Num(Settings s,string k,int d,int min,int max){int n;return int.TryParse(Get(s,k,""),NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n)?Math.Max(min,Math.Min(max,n)):d;}
 public static void Put(string k,string v){if(v==null)S.Opt.Remove(k);else S.Opt[k]=v;Model.Save();}
 // Without a monitor-specific value, the general value applies.
 static string For(string k,Mon m){return m.Id!=""&&S.Opt.ContainsKey(k+"@"+m.Id)?k+"@"+m.Id:k;}
 public static Edge Side(Mon m){Edge e;string v=Get(For("edge",m),"right");return v.Length>2&&Enum.TryParse(v,true,out e)&&Enum.IsDefined(typeof(Edge),e)?e:Edge.Right;}
 public static int Size(Mon m){return Num(For("size",m),100,70,200);}
 public static readonly string[] Kinds={"focus","apps","system"};
 public static string[] Order{get{var o=Get("islands","").Split(',').Where(k=>Kinds.Contains(k)).Distinct().ToList();return o.Concat(Kinds.Where(k=>!o.Contains(k))).ToArray();}}
 // If everything were hidden, exit would be unreachable; in that case the system island stays visible.
 public static bool Shown(string kind){return On("show."+kind,true)||(kind=="system"&&!On("show.focus",true)&&!On("show.apps",true));}
 public static int IconSize{get{return Num("icon",28,18,36);}}
 public static int Corner{get{return Num("corner",27,1,44);}}
 public static double Speed{get{return Num("speed",100,25,400)/100.0;}}
 public static Color? Colour(string k){return Colour(S,k);}
 public static Color? Colour(Settings s,string k){
  string v=Get(s,k,"");int n;if(v.Length!=7||v[0]!='#'||!int.TryParse(v.Substring(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out n))return null;return Color.FromArgb(255,n>>16&255,n>>8&255,n&255);
 }
}
