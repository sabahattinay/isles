using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Focus time and breaks. Time spent asleep or suspended does not count.
static class Pomodoro {
 public enum Phase{Focus,Short,Long}
 public static Func<double> Now=()=>Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency; // fake clock in tests
 public static Phase Current;public static int Round;static double done,last,saved;static bool run;
 public static int Minutes(Phase p){return p==Phase.Focus?Prefs.Num("pomo.focus",25,1,180):p==Phase.Short?Prefs.Num("pomo.short",5,1,60):Prefs.Num("pomo.long",15,1,120);}
 public static int Rounds{get{return Prefs.Num("pomo.rounds",4,1,12);}}
 static double Length{get{return Minutes(Current)*60;}}
 static void Flow(){
  if(!run)return;double n=Now(),d=(n-last)/1000;last=n;if(d<=0||d>30)return;
  d=Math.Max(0,Math.Min(d,Length-done));done+=d;if(Current==Phase.Focus)Stats.Add(d,0);
 }
 public static bool Running{get{return run;}}
 public static bool OnBreak{get{return Current!=Phase.Focus;}}
 public static string Remaining{get{Flow();int s=(int)Math.Max(0,Math.Ceiling(Length-done-.001));return (s/60).ToString("00")+":"+(s%60).ToString("00");}}
 public static double Left{get{Flow();return Math.Max(0,Math.Min(1,1-done/Length));}} // fraction left, 0–1
 public static string Stamp{get{return Remaining+run+Current;}}
 public static string Name(Phase p){return p==Phase.Focus?"Focus":p==Phase.Short?"Short break":"Long break";}
 public static string Hint{get{return Name(Current)+" · Click to "+(run?"pause":"start");}}
 public static void Toggle(){Flow();run=!run;last=Now();if(!run)Stats.Save();}
 public static void Reset(){Flow();run=false;done=0;Current=Phase.Focus;Round=0;Stats.Save();}
 public static void Skip(){Flow();Next(false);}
 public static void Tick(){if(!run)return;Flow();if(done>=Length){Next(true);return;}if(Now()-saved>60000){saved=Now();Stats.Save();}}
 static void Next(bool finished){
  var was=Current;if(was==Phase.Focus){if(finished){Stats.Add(0,1);Round++;}Current=Round>=Rounds?Phase.Long:Phase.Short;}else{if(was==Phase.Long)Round=0;Current=Phase.Focus;}
  bool going=run;done=0;last=Now();run=finished?Prefs.On("pomo.auto",false):going;Stats.Save();
  if(!finished)return;if(Env.Test=="")System.Media.SystemSounds.Asterisk.Play();
  Notice.Show(Name(was)+" finished",Name(Current)+" ("+Minutes(Current)+" min) "+(run?"has started.":"is next. Click here to start it."),()=>{if(!run)Toggle();});
 }
}

// Daily focus time and number of completed sessions; local only, last 366 days.
static class Stats {
 public static Func<DateTime> Today=()=>DateTime.Today;
 static SortedDictionary<string,double[]> days;static bool dirty;
 static string File_{get{return Env.FileIn("stats.txt");}}
 static string Key(DateTime d){return d.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
 static void Load(){
  if(days!=null)return;days=new SortedDictionary<string,double[]>(StringComparer.Ordinal);
  try{if(File.Exists(File_))foreach(var l in File.ReadAllLines(File_)){var p=l.Split('\t');int s,n;DateTime d;if(p.Length==3&&DateTime.TryParseExact(p[0],"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)&&int.TryParse(p[1],out s)&&int.TryParse(p[2],out n)&&s>=0&&n>=0)days[p[0]]=new double[]{s,n};}}catch(Exception e){Env.Log("stats read failed "+e.GetType().Name);}
 }
 public static void Forget(){days=null;dirty=false;}
 public static void Add(double seconds,int sessions){Load();string k=Key(Today());double[] v;if(!days.TryGetValue(k,out v))days[k]=v=new double[2];v[0]+=seconds;v[1]+=sessions;dirty=true;}
 public static double[] Get(DateTime d){Load();double[] v;return days.TryGetValue(Key(d),out v)?v:new double[2];}
 public static void Save(){
  if(!dirty||Env.ReadOnly)return;while(days.Count>366)days.Remove(days.Keys.First());
  if(Store.Write(File_,String.Join("\r\n",days.Select(d=>d.Key+"\t"+(int)Math.Round(d.Value[0])+"\t"+(int)d.Value[1]))))dirty=false;
 }
 public static string Text(double[] v){int m=(int)(v[0]/60);return (m>=60?m/60+" h ":"")+m%60+" min · "+(int)v[1]+(v[1]==1?" session":" sessions");}
}

// An interrupted write does not damage the old file. Preview never writes.
static class Store {
 public static bool Write(string file,string text){return Write(file,new System.Text.UTF8Encoding(false).GetBytes(text));}
 public static bool Write(string file,byte[] data){
  if(Env.ReadOnly)return false;
  try{Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllBytes(file+".tmp",data);if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);return true;}
  catch(Exception e){Env.Log("write failed "+e.GetType().Name);return false;}
 }
}

// Timer face: Midnight has a thin ring, Orbit an arc of short ticks, Paper only large digits. The filled part is the time left.
class Dial:Control {
 public string Time="25:00",Note="";public double Part=1;public float K=1;public Font Big,Small;readonly string design=Look.Design;
 public Dial(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);SetStyle(ControlStyles.Selectable,false);AccessibleRole=AccessibleRole.Clock;}
 public void Set(string time,double left,string note,string spoken){if(AccessibleName!=spoken)AccessibleName=spoken;if(time==Time&&note==Note&&Math.Abs(left-Part)<1e-9)return;Time=time;Part=left;Note=note;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);var col=Pomodoro.OnBreak?Look.Lilac:Look.Accent;float w=Ui.DigitWidth(g,Time,Big);
  if(design=="paper"){Ui.Digits(g,Time,Big,Look.Text,0,Height/2f);return;}
  float cx=Width/2f;
  if(design=="midnight"){
   float t=7*K;var r=new RectangleF(t,t,Width-2*t,Width-2*t);using(var p=new Pen(Look.Track,5*K))g.DrawEllipse(p,r);if(Part>0)using(var p=new Pen(col,6.5f*K){StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round}){if(Part>=.9999)g.DrawEllipse(p,r);else g.DrawArc(p,r,-90,(float)(360*Part));}
   Ui.Digits(g,Time,Big,Look.Text,cx-w/2,Height*.41f);
  }else{
   int n=49;float R=Width/2f-4*K;using(var on=new Pen(col,3.2f*K))using(var off=new Pen(Look.Track,3.2f*K))for(int i=0;i<n;i++){double a=(140+260.0*i/(n-1))*Math.PI/180;float c=(float)Math.Cos(a),s=(float)Math.Sin(a);g.DrawLine(i<Part*n-.001?on:off,cx+(R-13*K)*c,cx+(R-13*K)*s,cx+R*c,cx+R*s);}
   Ui.Digits(g,Time,Big,Look.Text,cx-w/2,Width*.44f);
  }
  if(Note!="")Ui.Say(g,Note,Small,Look.Sub,new Rectangle(0,(int)(Width*.23f),Width,(int)(20*K)),TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
 }
}
// Round segments: finished rounds are full, the current one is filled by elapsed time.
class Steps:Control {
 int n,done;double part;public float K=1;
 public Steps(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);SetStyle(ControlStyles.Selectable,false);AccessibleRole=AccessibleRole.ProgressBar;}
 public void Set(int count,int finished,double p){p=Math.Round(p,3);if(n==count&&done==finished&&part==p)return;n=count;done=finished;part=p;AccessibleName=finished+" of "+count+" focus rounds finished";Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);if(n<1)return;float gap=7*K,w=(Width-gap*(n-1))/n,h=Math.Min(Height,7*K),y=(Height-h)/2;
  for(int i=0;i<n;i++){var r=new RectangleF(i*(w+gap),y,w,h);Ui.Fill(g,r,h/2,Look.Track);double f=i<done?1:i==done?part:0;if(f>0){var s=g.Save();g.SetClip(new RectangleF(r.X,r.Y-1,(float)(w*f),h+2));Ui.Fill(g,r,h/2,Look.Accent);g.Restore(s);}}
 }
}
// Focus time for the last 7 days. Data comes only from the local statistics file.
class Week:Control {
 DateTime day;double[][] v=new double[0][];public float K=1;public Font Strong;public readonly Tip Tip_;int hot=-1;static readonly CultureInfo en=CultureInfo.GetCultureInfo("en-US");
 public Week(float k){K=k;Tip_=new Tip(k);SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);SetStyle(ControlStyles.Selectable,false);AccessibleRole=AccessibleRole.Chart;}
 public static int[] Minutes_(DateTime today){return Enumerable.Range(0,7).Select(i=>(int)(Stats.Get(today.AddDays(i-6))[0]/60)).ToArray();}
 public bool Empty{get{return v.All(x=>x[0]<60);}}public string[] Values{get{return v.Select((x,i)=>Say(i)).ToArray();}}
 string Say(int i){return day.AddDays(i-6).ToString("ddd d MMM",en)+": "+Stats.Text(v[i]);}
 public void Set(DateTime today){
  var n=Enumerable.Range(0,7).Select(i=>(double[])Stats.Get(today.AddDays(i-6)).Clone()).ToArray();if(today==day&&v.Length==7&&Enumerable.Range(0,7).All(i=>(int)(n[i][0]/60)==(int)(v[i][0]/60)&&n[i][1]==v[i][1]))return;
  v=n;day=today;AccessibleName="Focus time, last 7 days";AccessibleDescription=String.Join("; ",Values);Invalidate();
 }
 static string Short(int m){return m<100?m+"m":m/60+"h"+(m%60==0?"":(m%60).ToString("00"));}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Ui.Under(this));Ui.Smooth(g);if(v.Length==0)return;var mid=TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding;int lab=(int)(18*K);float cw=Width/7f,foot=Height-lab,top=lab,max=(float)Math.Max(60,v.Max(x=>x[0])),bw=Math.Min(24*K,cw*.6f);
  using(var p=new Pen(Look.Edge,Math.Max(1,K)))g.DrawLine(p,0,foot,Width,foot);
  for(int i=0;i<7;i++){
   bool now=i==6;int m=(int)(v[i][0]/60);var c=new Rectangle((int)(i*cw),0,(int)cw,lab);Ui.Say(g,day.AddDays(i-6).ToString("ddd",en),now?Strong:Font,now?Look.Text:Look.Sub,new Rectangle(c.X,(int)foot+1,c.Width,lab),mid);if(Empty)continue;
   float h=m==0?0:Math.Max(3*K,(float)(v[i][0]/max)*(foot-top-2*K)),x=i*cw+(cw-bw)/2,y=foot-h,r=Math.Min(4*K,h);if(h>0)using(var b=new SolidBrush(now||i==hot?Look.Accent:Look.Mix(Look.Back,Look.Accent,.6)))using(var q=new System.Drawing.Drawing2D.GraphicsPath()){q.AddArc(x,y,2*r,2*r,180,90);q.AddArc(x+bw-2*r,y,2*r,2*r,270,90);q.AddLine(x+bw,foot,x,foot);q.CloseFigure();g.FillPath(b,q);}
   Ui.Say(g,m==0?"0":Short(m),now?Strong:Font,now?Look.Text:Look.Sub,new Rectangle(c.X,(int)(foot-h)-lab,c.Width,lab),mid);
  }
  if(Empty)Ui.Say(g,"No focus time in the last 7 days",Font,Look.Sub,new Rectangle(0,0,Width,(int)foot),mid);
 }
 protected override void OnMouseMove(MouseEventArgs e){int i=Math.Max(0,Math.Min(6,(int)(e.X/(Width/7f))));if(i==hot||v.Length==0)return;hot=i;Tip_.SetToolTip(this,Say(i));Invalidate();}
 protected override void OnMouseLeave(EventArgs e){hot=-1;Invalidate();}
 protected override void Dispose(bool d){if(d)Tip_.Dispose();base.Dispose(d);}
}

class PomodoroSheet:Sheet {
 static string D{get{return Look.Design;}}static int Wide{get{return D=="paper"?412:D=="orbit"?324:308;}}
 readonly Dial dial;readonly Steps steps;readonly Week week;readonly Label round,today,total;readonly Btn go;
 public PomodoroSheet(IsleDock d):base(d,"Focus",Wide,Glyph.Clock){
  Btn more=null;more=HeadBtn(Glyph.More,"More",()=>More(more));
  dial=new Dial{K=K,Big=F(Faces.Digits,D=="paper"?48:46),Small=Small};go=Make(Shape.RoundMain,Glyph.Play,"Start",()=>{Pomodoro.Toggle();Fill();App.UpdateAll();});go.Icons=F(Faces.Icon,20);
  var reset=Make(D=="midnight"?Shape.Icon:Shape.Round,Glyph.Reset,"Reset",()=>{Pomodoro.Reset();Fill();App.UpdateAll();});var skip=Make(D=="midnight"?Shape.Icon:Shape.Round,Glyph.Skip,"Skip",()=>{Pomodoro.Skip();Fill();App.UpdateAll();});
  steps=new Steps{K=K};round=new Words{UseMnemonic=false,Font=Body,ForeColor=Look.Sub,TextAlign=D=="paper"?ContentAlignment.MiddleLeft:ContentAlignment.MiddleCenter};int foot;
  if(D=="midnight"){
   Put(dial,(W-216)/2f,16,216,216);Put(go,70,126,76,42,dial);Put(reset,Pad,244,34,34);Put(round,Pad+36,244,W-2*Pad-72,34);Put(skip,W-Pad-34,244,34,34);Put(steps,Pad+4,286,W-2*Pad-8,10);foot=308;
  }else if(D=="paper"){
   Put(dial,Pad+2,0,168,60);Put(go,W-Pad-158,4,52,52);Put(reset,W-Pad-94,9,42,42);Put(skip,W-Pad-44,9,42,42);Put(round,Pad,62,200,22);Put(steps,Pad+2,90,W-2*Pad-4,10);foot=112;
  }else{
   Put(dial,(W-244)/2f,0,244,222);Put(reset,37,142,44,44,dial);Put(go,92,134,60,60,dial);Put(skip,163,142,44,44,dial);Put(round,Pad,226,W-2*Pad,24);Put(steps,Pad+10,256,W-2*Pad-20,10);foot=280;
  }
  Page.Paint+=(s,e)=>{using(var p=new Pen(Look.Edge))e.Graphics.DrawLine(p,P(Pad),P(foot),P(W-Pad),P(foot));};
  Y=P(foot+10);Section("Today",Pad,60);Y-=P(28);today=Line("",true,Pad+60,W-2*Pad-60,22,8);today.TextAlign=ContentAlignment.MiddleRight;
  week=Add(new Week(K){Font=Small,Strong=F(Faces.Strong,12.5f)},Pad,W-2*Pad,D=="paper"?104:112,6);total=Line("",true);
  Fill();Finish();ActiveControl=go;
 }
 void More(Control at){
  var m=new Menu_(K);m.Put(Glyph.Reset,"Reset",()=>{Pomodoro.Reset();Fill();App.UpdateAll();});m.Put(Glyph.Skip,"Skip to the next one",()=>{Pomodoro.Skip();Fill();App.UpdateAll();});m.Items.Add(new ToolStripSeparator());
  m.Put(Glyph.Settings,"Timer lengths…",()=>{var h=Home;Close();SettingsSheet.Page_(SettingsSheet.Timer_);Modules.Open(h,"settings");});m.Later();m.Ready();m.Show(at,new Point(at.Width-m.PreferredSize.Width,at.Height+P(4)));
 }
 public Week Chart{get{return week;}}public string Round_{get{return round.Text;}}public string Time{get{return dial.Time;}}
 void Fill(){
  bool run=Pomodoro.Running,rest=Pomodoro.OnBreak;int n=Pomodoro.Rounds,at=Math.Max(1,Math.Min(Pomodoro.Round+(rest?0:1),n));string phase=Pomodoro.Name(Pomodoro.Current),time=Pomodoro.Remaining;
  dial.Set(time,Pomodoro.Left,rest?phase:"",phase+", "+time+" left, "+(run?"running":"stopped"));round.Text=(rest&&D=="paper"?phase+" · ":"")+"Session "+at+" of "+n;steps.Set(n,Math.Min(n,Pomodoro.Round),rest?0:1-Pomodoro.Left);
  string t=run?"Pause":"Start";if(go.Text!=t){go.Text=go.AccessibleName=t;Hint_(go,t);go.Glyph_=run?Glyph.Pause:Glyph.Play;go.Invalidate();}
  var day=Stats.Today();today.Text=Stats.Text(Stats.Get(day));week.Set(day);int all=Week.Minutes_(day).Sum();total.Text="Last 7 days: "+(all>=60?all/60+" h ":"")+all%60+" min in total";
 }
 public override void Tick(){Fill();}
}
