using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

// Global shortcuts. Only exit has a default; the others work if the user assigns them.
static class Keys_ {
 public static readonly string[][] All={new[]{"exit","Exit and restore bars"},new[]{"settings","Settings"},new[]{"pomodoro","Pomodoro panel"},new[]{"clips","Clipboard history"},new[]{"notes","Quick notes"},new[]{"shelf","File shelf"},new[]{"spaces","Workspaces"},new[]{"capture","New note"},new[]{"search","Search"}};
 public static readonly HashSet<string> Busy=new HashSet<string>();
 public static string Of(string id){string v=Prefs.Get("key."+id,""),m;int a,b;return Parse(v,out a,out b,out m)?m:id=="exit"?"Ctrl+Alt+T":"";}
 // Requires a letter, digit or F key with at least Ctrl or Alt; a letter on its own would interfere with typing.
 public static bool Parse(string v,out int mods,out int key,out string text){
  mods=key=0;text="";var p=(v??"").Split('+');if(p.Length<2)return false;
  foreach(var x in p.Take(p.Length-1)){int m=x=="Ctrl"?2:x=="Alt"?1:x=="Shift"?4:0;if(m==0||(mods&m)!=0)return false;mods|=m;}
  string k=p[p.Length-1];int n;if(k.Length==1&&(k[0]>='A'&&k[0]<='Z'||k[0]>='0'&&k[0]<='9'))key=k[0];else if(k.Length>1&&k[0]=='F'&&int.TryParse(k.Substring(1),out n)&&n>=1&&n<=24&&n!=12)key=0x6F+n;else return false;
  if((mods&3)==0)return false;text=Text(mods,key);return true;
 }
 public static string Text(int mods,int key){string k=key>=0x70&&key<=0x87?"F"+(key-0x6F):key>='0'&&key<='9'||key>='A'&&key<='Z'?((char)key).ToString():"";return k==""?"":((mods&2)!=0?"Ctrl+":"")+((mods&1)!=0?"Alt+":"")+((mods&4)!=0?"Shift+":"")+k;}
}

// Settings transfer. Only known appearance and behaviour keys are included; pins, order, notes, clipboard, shelf, workspaces and statistics are never written.
static class Transfer {
 const string Head="isles-export 1";
 static readonly string[] exact={"islands","icon","corner","speed","opacity","glass.force","color.back","color.accent","color.use","design","tools","clip.max","edge","size"},starts={"show.","ind.","pomo.","key.","edge@","size@"};
 public static bool Known(string k){return exact.Contains(k)||starts.Any(k.StartsWith);}
 public static string Export(Settings s){
  var o=new List<string>{Head,"monitorOnly\t"+(s.MonitorOnly?"1":"0"),"theme\t"+s.Theme,"glass\t"+s.Glass,"blur\t"+(s.Blur?"1":"0"),"motion\t"+s.Motion};
  o.AddRange(s.Opt.Where(x=>Known(x.Key)).OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>"opt\t"+x.Key+"\t"+x.Value));return String.Join("\r\n",o)+"\r\n";
 }
 // An invalid file changes nothing. Your own pins, order and clipboard on/off choice are kept.
 public static Settings Import(string text,Settings own){
  if(text==null||text.Length>200000)return null;var l=text.Replace("\r\n","\n").Split('\n');if(l[0].TrimStart('﻿')!=Head)return null;
  var s=Settings.Parse(l.Skip(1).Where(x=>x.StartsWith("monitorOnly\t")||x.StartsWith("theme\t")||x.StartsWith("glass\t")||x.StartsWith("blur\t")||x.StartsWith("motion\t")||x.StartsWith("opt\t")));
  foreach(var k in s.Opt.Keys.ToList())if(!Known(k)||s.Opt[k].Length>200)s.Opt.Remove(k);foreach(var x in own.Opt)if(!Known(x.Key))s.Opt[x.Key]=x.Value;
  s.Pins=own.Pins;s.Order=own.Order;return s;
 }
}

// Small picture of the theme in true proportions: islands, note layout and timer. The colours are the theme's own.
class ThemeCard:Btn {
 public Pal Look_;
 public ThemeCard(){AccessibleRole=AccessibleRole.RadioButton;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);float foot=28*K;var r=new RectangleF(3*K,3*K,Width-6*K,Height-foot-3*K);var p=Look_;
  using(var path=IsleDock.Round(r,20*K))using(var b=new System.Drawing.Drawing2D.LinearGradientBrush(r,p.Light?Color.FromArgb(176,208,238):p.Id=="orbit"?Color.FromArgb(56,78,120):Color.FromArgb(62,84,160),p.Light?Color.FromArgb(246,224,200):p.Id=="orbit"?Color.FromArgb(214,140,110):Color.FromArgb(150,110,180),60f)){g.FillPath(b,path);}
  float u=r.Width/140f,v=r.Height/92f;Func<float,float,float,float,RectangleF> q=(x,y,w,h)=>new RectangleF(r.X+x*u,r.Y+y*v,w*u,h*v);Action<float,float,float,float,float,Color> box=(x,y,w,h,c,col)=>Ui.Fill(g,q(x,y,w,h),c*u,col);
  // Three islands
  box(127,8,9,18,3.5f,p.Back);box(127,29,9,34,3.5f,p.Back);box(127,66,9,18,3.5f,p.Back);using(var m=new Pen(p.Mint,1.2f*u))g.DrawEllipse(m,r.X+129*u,r.Y+11*v,5*u,5*u);for(int i=0;i<4;i++)box(129.5f,33+i*7,4,4,1,i==3?p.Accent:p.Mark);box(129.5f,70,4,1.5f,.7f,p.Text);box(129.5f,77,4,1.5f,.7f,p.Sub);
  if(p.Id=="midnight"){
   box(6,18,78,58,5,p.Back);box(6,28,78,.7f,.3f,p.Edge);box(11,22,20,2.6f,1,p.Text);box(31,28,.7f,48,.3f,p.Edge);box(8.5f,32,20,8,2,p.Active);for(int i=0;i<3;i++)box(12,35+i*10,13,2,1,i==0?p.Text:p.Sub);
   box(36,33,28,3.4f,1,p.Text);for(int i=0;i<3;i++){box(36,44+i*8,4,4,1,i==0?p.Mint:p.Track);box(43,45+i*8,30-i*5,2,1,p.Sub);}
   box(89,22,33,50,5,p.Back);using(var a=new Pen(p.Track,2*u))g.DrawEllipse(a,r.X+94*u,r.Y+28*v,23*u,23*u);using(var a=new Pen(p.Accent,2.2f*u))g.DrawArc(a,r.X+94*u,r.Y+28*v,23*u,23*u,-90,250);box(101,37,9,3,1,p.Text);for(int i=0;i<4;i++)box(93+i*6.6f,61,5.4f,2,1,i<2?p.Accent:p.Track);
  }else if(p.Id=="paper"){
   box(58,10,64,72,5,p.Back);box(63,14,18,2.6f,1,p.Text);for(int i=0;i<3;i++)box(63+i*18,22,13,2,1,i==0?p.Accent:p.Sub);box(62,27,56,.7f,.3f,p.Edge);box(62,26.2f,16,1.6f,.8f,p.Accent);using(var f=new Font("Georgia",8*u,FontStyle.Bold,GraphicsUnit.Pixel))using(var b=new SolidBrush(p.Text))g.DrawString("Aa",f,b,r.X+61*u,r.Y+30*v);
   for(int i=0;i<3;i++){box(63,46+i*11,4,4,1,i==0?p.Accent:p.Track);box(70,47+i*11,36-i*6,2,1,p.Sub);box(62,53.5f+i*11,56,.7f,.3f,p.Edge);}
   box(6,32,47,28,5,p.Back);box(11,38,20,6,1.5f,p.Text);using(var b=new SolidBrush(p.Accent))g.FillEllipse(b,r.X+38*u,r.Y+36*v,9*u,9*u);for(int i=0;i<4;i++)box(11+i*9.5f,51,8,2,1,i<2?p.Accent:p.Track);
  }else{
   box(62,6,60,80,5,p.Back);box(67,11,20,2.6f,1,p.Text);box(112,9,7,7,2,p.Accent);box(66,20,52,34,3,p.Card);box(66,20,1.6f,34,.8f,p.Accent);box(71,25,24,3,1,p.Text);for(int i=0;i<3;i++){box(71,33+i*6,3.4f,3.4f,1,i==0?p.Accent:p.Track);box(77,34+i*6,28-i*5,1.8f,.9f,p.Sub);}
   for(int i=0;i<2;i++){box(66,57+i*11,52,9,2,p.Card);box(70,60+i*11,3,3,1.5f,i==0?p.Mint:p.Lilac);box(76,60.6f+i*11,20,2,1,p.Text);}
   box(10,24,46,46,5,p.Back);using(var on=new Pen(p.Accent,1.3f*u))using(var off=new Pen(p.Track,1.3f*u))for(int i=0;i<21;i++){double a=(140+13.0*i)*Math.PI/180;float cx=r.X+33*u,cy=r.Y+45*v,c=(float)Math.Cos(a)*u,s=(float)Math.Sin(a)*u;g.DrawLine(i<14?on:off,cx+13*c,cy+13*s,cx+17*c,cy+17*s);}box(26,43,14,4,1,p.Text);
  }
  Ui.Outline(g,RectangleF.Inflate(r,2*K,2*K),12*K,On?Look.Accent:Look.Edge,(On?2.2f:1)*K);if(Focused&&ShowFocusCues)Ui.Focus(g,ClientRectangle,10*K,K);
  var t=new Rectangle(0,(int)(Height-foot),Width,(int)foot);int tw=Ui.Wide(g,Text,Font);int tx=(Width-tw)/2+(On?(int)(10*K):0);Ui.Say(g,Text,Font,Look.Text,new Rectangle(tx,t.Y,Width-tx,t.Height));if(On)Ui.Icon(g,Glyph.Check,Icons,Look.Accent,new RectangleF(tx-21*K,t.Y,16*K,t.Height));
 }
 class Acc:ButtonBaseAccessibleObject{ThemeCard c;public Acc(ThemeCard o):base(o){c=o;}public override AccessibleStates State{get{return base.State|(c.On?AccessibleStates.Checked:0);}}}
 protected override AccessibleObject CreateAccessibilityInstance(){return new Acc(this);}
}
class Swatch:Btn{
 public Color Now;protected override void Face(Graphics g){Ui.Fill(g,new RectangleF(6*K,6*K,Width-12*K,Height-12*K),5*K,Now);Ui.Outline(g,new RectangleF(6*K,6*K,Width-12*K,Height-12*K),5*K,Look.Mark,K);}
}

class SettingsSheet:Sheet {
 public const int Appearance=0,Islands=1,Displays=2,Timer_=3,Shortcuts=4,General=5;static bool Side_{get{return Look.Design=="midnight";}}
 static int tab;static Settings undo;static string pick="";readonly Timer later=new Timer{Interval=200};bool loading;readonly Rows nav;readonly Tabs tabs;int X{get{return Pad;}}int CW{get{return (Side_?W-Rail:W)-2*Pad;}}
 // On a narrow screen the left menu shrinks to icons; names appear in tooltips.
 int Rail{get{return W<640?64:180;}}
 static readonly string[] names={"Appearance","Islands","Displays","Focus timer","Shortcuts","General"},short_={"Look","Islands","Displays","Timer","Keys","General"},marks={Glyph.Palette,Glyph.Islands,Glyph.Display,Glyph.Clock,Glyph.Keyboard,Glyph.Settings};
 public static void Page_(int n){tab=n;}
 public SettingsSheet(IsleDock d):base(d,"Settings",Fit(d,Side_?640:520),Glyph.Settings){
  KeepOpen=true;later.Tick+=(s,e)=>{later.Stop();App.ApplySettings();};
  if(Side_){InL=Rail;nav=new Rows(P(42)){K=K,Font=Body,AccessibleName="Categories",Name_=i=>names[i]};nav.Paint_=(g,r,i)=>{bool on=i==nav.SelectedIndex;Ui.Icon(g,marks[i],Glyphs,on?Look.Accent:Look.Sub,new RectangleF(r.Left+P(10),r.Top,P(18),r.Height));if(InL>64)nav.Line(g,names[i],new Rectangle(r.Left+P(38),r.Top,r.Width-P(42),r.Height),Look.Text,on?Bold:null);};nav.SetBounds(P(12),P(Head+12),P(InL-24),P(42*6));if(InL<=64)nav.MouseMove+=(s,e)=>{int i=nav.IndexFromPoint(e.Location);string n=i>=0&&i<6?names[i]:"";if(n!=nav.Tag as string){nav.Tag=n;Hint_(nav,n);}};Controls.Add(nav);nav.Fill(6,tab);nav.SelectedIndexChanged+=(s,e)=>Turn(nav.SelectedIndex);}
  else{InT=50;tabs=new Tabs{K=K,Font=Body,Pills=Look.Design=="orbit",Even=true,AccessibleName="Categories"};tabs.SetBounds(P(Pad),P(Head),P(W-2*Pad),P(42));Controls.Add(tabs);tabs.Set(short_,tab);tabs.Picked+=Turn;}
  Build();
 }
 void Turn(int n){if(n<0||n==tab)return;tab=n;ScrollTo(0);Build();}
 public static int Tab{get{return tab;}}
 protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(Side_)using(var p=new Pen(Look.Edge))e.Graphics.DrawLine(p,P(InL),P(Head),P(InL),Height);}
 void Change(string k,string v){if(loading)return;Prefs.Put(k,v);later.Stop();later.Start();}
 void Change(Action a){if(loading)return;a();Model.Save();later.Stop();later.Start();}
 Label Say(string t,bool sub=false){return Line(t,sub,X,CW);}
 void Title(string t){Y+=P(6);Section(t,X,CW);}
 Toggle Check(string t,bool on,Action<bool> a,int cut=0){var c=Add(new Toggle{K=K,Font=Body,Text=t,Checked=on},X,CW-cut,32,4);c.CheckedChanged+=(s,e)=>a(c.Checked);return c;}
 T Side<T>(string t,T c,int w,int h=34) where T:Control{Put(new Words{Text=t,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},X-3,0,CW-w-8,h).Top=Y;c.AccessibleName=t;Put(c,X+CW-w,0,w,h).Top=Y;Y+=P(h+8);return c;}
 Choice Combo(string t,string[] text,int at,Action<int> a){var c=new Choice{K=K,Icons=Glyphs,Font=Body};c.Set(text,at);Side(t,c,230);c.Changed+=()=>a(c.SelectedIndex);return c;}
 Num Number(string t,string k,int now,int min,int max,int step,Action extra=null){var n=Add(new Num(K,t,now,min,max,step,Body,Glyphs),X,CW,34,6);n.Changed+=()=>{Change(k,n.Value.ToString());if(extra!=null)extra();};return n;}
 void Colour(string t,string k,Color now){
  var b=new Swatch{K=K,Now=now,Cursor=Cursors.Hand};b.Click+=(s,e)=>{using(var c=new ColorDialog{Color=now,FullOpen=true})if(c.ShowDialog(this)==DialogResult.OK){Model.Set.Opt["color.use"]="1";Change(k,"#"+c.Color.R.ToString("X2")+c.Color.G.ToString("X2")+c.Color.B.ToString("X2"));}};
  Side(t,b,64);Page.Controls[Page.Controls.Count-2].Width=P(CW-64-118);Y-=P(42);var d=Flat("Theme color",()=>Change(k,null));d.Enabled=Prefs.Colour(k)!=null;d.AccessibleName=t+", use theme color";Put(d,X+CW-64-118,0,110,34).Top=Y;Y+=P(42);
 }
 void Build(){
  loading=true;Page.SuspendLayout();while(Page.Controls.Count>0)Page.Controls[0].Dispose();Y=P(Side_?10:4);var s=Model.Set;
  if(Env.ReadOnly)Say("Preview: changes are for this run only and are not saved.",true).Height=P(26);if(Env.ReadOnly)Y+=P(6);
  if(tab==Appearance)Looks(s);else if(tab==Islands)IslandPage(s);else if(tab==Displays)DisplayPage(s);else if(tab==Timer_)TimerPage();else if(tab==Shortcuts)KeyPage();else DataPage();
  Page.ResumeLayout();loading=false;int height=Side_?600:640;
  if(tab==Appearance){
   height=0;
   if(Home.Side==Edge.Top||Home.Side==Edge.Bottom){
    int free=Home.Side==Edge.Top?Home.Monitor.Bounds.Bottom-Home.Bottom:Home.Top-Home.Monitor.Bounds.Top;
    height=Math.Min(Head+InT+(int)Math.Ceiling(Y/K)+12,Math.Max(240,(int)((free-24*Home.S)/K)));
   }
  }
  Finish(height);
  if(nav!=null){
   int row=Math.Min(P(42),Math.Max(P(24),(Height-nav.Top-P(8))/names.Length));
   nav.ItemHeight=row;
   nav.Height=row*names.Length;
  }
 }
 Choice glassMode;
 Num opacity;
 Toggle blur;
 Label glassInfo;
 internal void SyncGlass(){
  if(loading||tab!=Appearance||glassMode==null||glassMode.IsDisposed)return;
  var s=Model.Set;
  loading=true;
  try{
   glassMode.Set(Look.Labels,Array.IndexOf(Look.Modes,s.Glass));
   opacity.Value=s.Glass=="custom"?Prefs.Num("opacity",90,60,100):Look.Percent;
   opacity.Enabled=glassMode.Enabled=!Look.Contrast_;
   blur.Enabled=Look.BlurAvailable&&Look.Glass!=0;
   blur.Checked=Look.Blur;
   glassInfo.Text=Look.Contrast_?"High contrast keeps Isles solid.":
    "Islands: "+Look.Percent+"% opaque"+(Look.Blur?". Blur on.":!Look.SysTransparency?". Windows blur is off.":".");
  }finally{loading=false;}
 }
 void Looks(Settings s){
  bool follow=Look.Follows(s);Section("Theme",X,CW);float w=(CW-16)/3f;for(int i=0;i<3;i++){var p=Pal.All[i];var c=new ThemeCard{K=K,Look_=p,Text=p.Name,AccessibleName=p.Name+" theme",AccessibleDescription=p.About,Font=Body,Icons=Glyphs,On=Look.Design==p.Id};Hint_(c,p.About);c.Click+=(o,e)=>{Look.Choose(s,p.Id);Model.Save();later.Stop();App.ApplySettings();BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));};Put(c,X+i*(w+8),0,w,122).Top=Y;}Y+=P(130);
  Check("Follow Windows light and dark mode",follow,v=>{if(v){s.Opt.Remove("design");s.Theme="auto";}else Look.Choose(s,Look.Design);Model.Save();App.ApplySettings();BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));});Say("Uses Paper when Windows is light, Midnight when it is dark.",true);
  Title("My colors");bool any=Prefs.Colour("color.back")!=null||Prefs.Colour("color.accent")!=null;var own=Check("Use my own colors on top of the theme",Look.OwnColours(s),v=>Change("color.use",v?"1":"0"));own.Enabled=any;
  Colour("Background","color.back",Prefs.Colour("color.back")??Look.Back);Colour("Accent","color.accent",Prefs.Colour("color.accent")??Look.Accent);Say(any&&!Look.OwnColours(s)?"Your saved colors are kept, but not used with this theme.":"Text is adjusted so that it stays readable.",true);
  Title("Island transparency");
  glassMode=Combo("Glass",Look.Labels,Array.IndexOf(Look.Modes,s.Glass),i=>Change(()=>Look.SetGlass(s,Look.Modes[i])));
  opacity=Add(new Num(K,"Opacity, %",Look.Percent,60,100,1,Body,Glyphs),X,CW,34,6);
  opacity.Changed+=()=>Change(()=>Look.SetGlass(s,opacity.Value==100?"solid":"custom",opacity.Value));
  blur=Check("Blur behind the islands",Look.Blur,v=>Change(()=>s.Blur=v));
  glassInfo=Say("",true);
  loading=false;SyncGlass();loading=true;
  Title("Shape and motion");Number("Icon size","icon",Prefs.IconSize,18,36,1);Number("Corner roundness","corner",Prefs.Corner,1,44,1);
  var mo=new[]{"auto","on","off"};Combo("Animations",new[]{"Use Windows setting","On","Off"},Array.IndexOf(mo,s.Motion),i=>Change(()=>s.Motion=mo[i]));Number("Animation speed, %","speed",(int)Math.Round(Prefs.Speed*100),25,400,25);Defaults("glass.force","opacity","icon","corner","speed");
 }
 // Resets only this section's options to their defaults.
 void Defaults(params string[] keys){Y+=P(4);Row(X,CW,Confirm("Reset this page","Reset this page now?",()=>{foreach(var k in keys)Model.Set.Opt.Remove(k);if(tab==Appearance){Model.Set.Glass=Model.Set.Motion="auto";Model.Set.Blur=true;}if(tab==Islands)Model.Set.MonitorOnly=false;Model.Save();App.ApplySettings();BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));},Glyph.Reset));}
 void IslandPage(Settings s){
  Section("Order and visibility",X,CW);var order=Prefs.Order;var label=new Dictionary<string,string>{{"focus","Focus (Pomodoro, tools)"},{"apps","Start and apps"},{"system","System and clock"}};
  for(int i=0;i<3;i++){int at=i;string k=order[i];int y=Y;Check(label[k],Prefs.On("show."+k,true),v=>Change("show."+k,v?"1":"0"),84);
   Action<int> move=to=>{var o=order.ToList();o.RemoveAt(at);o.Insert(to,k);Change("islands",String.Join(",",o));BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));};
   var up=Make(Shape.Icon,Glyph.Up,"Move "+k+" earlier",()=>move(at-1));var dn=Make(Shape.Icon,Glyph.Down,"Move "+k+" later",()=>move(at+1));up.Enabled=i>0;dn.Enabled=i<2;Put(up,X+CW-72,0,32,32).Top=y;Put(dn,X+CW-36,0,32,32).Top=y;}
  Say("If all three are hidden, the system island stays visible.",true);Title("Buttons and indicators");
  Check("Show note, clipboard, file shelf and search",Modules.Tools,v=>Change("tools",v?"1":"0"));
  foreach(var x in new[]{new[]{"volume","Volume"},new[]{"network","Network"},new[]{"bluetooth","Bluetooth"},new[]{"battery","Battery"},new[]{"tray","Windows tray icons"}}){var k=x[0];Check(x[1],Prefs.On("ind."+k,true),v=>Change("ind."+k,v?"1":"0"));}
  Say("Indicators appear only when the hardware is present.",true);Title("Windows");Check("Show only windows on the same display",s.MonitorOnly,v=>Change(()=>s.MonitorOnly=v));
  Defaults("islands","show.focus","show.apps","show.system","tools","ind.volume","ind.network","ind.bluetooth","ind.battery","ind.tray");
 }
 void DisplayPage(Settings s){
  Section("Position and size",X,CW);var mons=App.Docks.Select(d=>d.Monitor).ToList();if(pick!=""&&!mons.Any(m=>m.Id==pick))pick="";
  Combo("Settings for",new[]{"All displays"}.Concat(mons.Select(m=>"Display "+m.Device.Replace("\\\\.\\DISPLAY","")+": "+m.Bounds.Width+" × "+m.Bounds.Height)).ToArray(),mons.FindIndex(m=>m.Id==pick&&pick!="")+1,i=>{pick=i==0?"":mons[i-1].Id;BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));});
  string q=pick==""?"":"@"+pick;bool own=pick!=""&&(s.Opt.ContainsKey("edge"+q)||s.Opt.ContainsKey("size"+q));var mon=mons.Find(m=>m.Id==pick&&pick!="")??new Mon();
  var ed=new[]{"right","left","top","bottom"};Combo("Screen edge",new[]{"Right","Left","Top","Bottom"},Array.IndexOf(ed,Prefs.Side(mon).ToString().ToLowerInvariant()),i=>Change("edge"+q,ed[i]));
  Number("Size, %","size"+q,Prefs.Size(mon),70,200,5);
  if(pick!=""){var b=Flat("Use the same as all displays",()=>{Prefs.Put("edge"+q,null);Change("size"+q,null);Build();});b.Enabled=own;Row(X,CW,b);}else Say("A display with its own choice keeps it.",true);
  Say("Isles can overlap maximized windows.",true);
 }
 void TimerPage(){
  Action live=()=>App.UpdateAll();Section("Lengths in minutes",X,CW);Number("Focus","pomo.focus",Prefs.Num("pomo.focus",25,1,180),1,180,1,live);Number("Short break","pomo.short",Prefs.Num("pomo.short",5,1,60),1,60,1,live);Number("Long break","pomo.long",Prefs.Num("pomo.long",15,1,120),1,120,1,live);
  Title("Rounds");Number("Before a long break","pomo.rounds",Prefs.Num("pomo.rounds",4,1,12),1,12,1,live);Check("Start the next one automatically",Prefs.On("pomo.auto",false),v=>Change("pomo.auto",v?"1":"0"));Defaults("pomo.focus","pomo.short","pomo.long","pomo.rounds","pomo.auto");
 }
 void KeyPage(){
  Section("Keyboard shortcuts",X,CW);Say("Click a box and press the keys. Backspace clears it.",true);
  foreach(var x in Keys_.All){string id=x[0];var f=Side(x[1]+(Keys_.Busy.Contains(id)?" (in use)":""),new Field(K,Body,"",Glyphs,"None"),190,36);var t=f.Box;t.ReadOnly=true;t.BackColor=Look.Card;t.ShortcutsEnabled=false;t.Text=Keys_.Of(id);t.AccessibleName=x[1]+" shortcut";
   t.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Tab||e.KeyCode==Keys.Escape)return;e.SuppressKeyPress=e.Handled=true;if(e.KeyCode==Keys.Back||e.KeyCode==Keys.Delete){Set(id,null);return;}string v=Keys_.Text((e.Control?2:0)|(e.Alt?1:0)|(e.Shift?4:0),(int)e.KeyCode),m;int a,b;if(Keys_.Parse(v,out a,out b,out m))Set(id,m);};}
  Say("Ctrl or Alt is required. Exit always has a shortcut.",true);
 }
 void DataPage(){
  if(!Env.ReadOnly){Section("Startup",X,CW);Check("Start with Windows",Startup.Enabled,v=>{if(loading)return;try{Startup.Enabled=v;}catch(Exception e){Notice.Show("Startup setting was not changed",e.Message);}});Y+=P(6);}
  Section("Clipboard history",X,CW);Number("Items to keep","clip.max",Clips.Max,10,200,10,Clips.Trim);
  Title("Move settings");Say("Export keeps look, layout, shortcuts and timer lengths.");Say("Pins, notes, clipboard, shelf, workspaces: never exported.",true);
  Row(X,CW,Flat("Export…",()=>{using(var f=new SaveFileDialog{Filter="Isles settings|*.isles",FileName="isles-settings.isles"})if(f.ShowDialog(this)==DialogResult.OK)try{File.WriteAllText(f.FileName,Transfer.Export(Model.Set),new UTF8Encoding(false));}catch(Exception e){Notice.Show("Settings were not exported",e.Message);}}),
   Flat("Import…",()=>{using(var f=new OpenFileDialog{Filter="Isles settings|*.isles|All files|*.*"})if(f.ShowDialog(this)==DialogResult.OK)Import(f.FileName);}));
  var u=Flat("Undo import",()=>{if(undo!=null)Use(undo);undo=null;BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));},Glyph.Undo);u.Enabled=undo!=null;Row(X,CW,u);Say("Importing keeps your own pins and the clipboard on/off choice.",true);
  Title("Reset");Row(X,CW,Confirm("Reset to defaults","Reset everything now?",()=>{undo=Copy();var n=Transfer.Import("isles-export 1\n",Model.Set);Use(n);BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));},Glyph.Reset));Say("Undo import reverses a reset. Notes and pins stay safe.",true);
 }
 void Set(string id,string v){string o;if(v!=null&&(o=Keys_.All.Select(x=>x[0]).FirstOrDefault(x=>x!=id&&Keys_.Of(x)==v))!=null){Notice.Show("Already used in Isles",v+" is assigned to "+Keys_.All.First(x=>x[0]==o)[1]+".");return;}Prefs.Put("key."+id,v);App.RegisterKeys();BeginInvoke(new Action(()=>{if(!IsDisposed)Build();}));}
 static Settings Copy(){return Transfer.Import(Transfer.Export(Model.Set),Model.Set);}
 static void Use(Settings s){s.Pins=Model.Set.Pins;s.Order=Model.Set.Order;Model.Set=s;Model.Save();App.RegisterKeys();App.ApplySettings();}
 public static bool Import(string file){
  Settings n=null;try{if(new FileInfo(file).Length<200000)n=Transfer.Import(File.ReadAllText(file,Encoding.UTF8),Model.Set);}catch(Exception e){Env.Log("import failed "+e.GetType().Name);}
  if(n==null){Notice.Show("Settings were not imported","This is not an Isles settings file, or it could not be read. Nothing was changed.");return false;}
  undo=Copy();Use(n);var c=Current as SettingsSheet;if(c!=null&&!c.IsDisposed)c.Build();return true;
 }
 protected override void OnFormClosed(FormClosedEventArgs e){if(later.Enabled){later.Stop();if(App.Docks.Count>0&&!App.Docks[0].IsDisposed&&App.Docks[0].IsHandleCreated)App.Docks[0].BeginInvoke(new Action(App.ApplySettings));}base.OnFormClosed(e);}
 protected override void Dispose(bool d){if(d)later.Dispose();base.Dispose(d);}
}
