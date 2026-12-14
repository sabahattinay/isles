using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

// Windows owns the icons, menus and dismissal. Only look up the button on demand.
static class TrayFlyout {
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 static IntPtr Panel(){
  return FindWindowEx(IntPtr.Zero,IntPtr.Zero,"TopLevelWindowForOverflowXamlIsland",null);
 }
 internal static bool Matches(string cls,string id,string name){
  return (cls=="SystemTray.NormalButton"||cls=="SystemTray.ChevronIcon")&&
   (id=="SystemTrayIcon"||id=="ChevronIcon")&&
   (String.Equals(name,"Show hidden icons",StringComparison.OrdinalIgnoreCase)||
    String.Equals(name,"Show hidden icons Hide",StringComparison.OrdinalIgnoreCase)||
    String.Equals(name,"Gizli simgeleri göster Gizle",StringComparison.OrdinalIgnoreCase)||
    String.Equals(name,"Hide hidden icons",StringComparison.OrdinalIgnoreCase)||
    String.Equals(name,"Gizli simgeleri göster",StringComparison.OrdinalIgnoreCase)||
    String.Equals(name,"Gizli simgeleri gizle",StringComparison.OrdinalIgnoreCase));
 }
 internal static bool Toggle(){
  var bar=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"Shell_TrayWnd",null);
  if(bar==IntPtr.Zero)return false;
  var child=IntPtr.Zero;
  while((child=FindWindowEx(bar,child,"Windows.UI.Composition.DesktopWindowContentBridge",null))!=IntPtr.Zero){
   var root=AutomationElement.FromHandle(child);
   var condition=new OrCondition(new PropertyCondition(AutomationElement.AutomationIdProperty,"SystemTrayIcon"),
                                  new PropertyCondition(AutomationElement.AutomationIdProperty,"ChevronIcon"));
   foreach(AutomationElement button in root.FindAll(TreeScope.Descendants,condition)){
    var b=button.Current;object pattern;
    if(!Matches(b.ClassName,b.AutomationId,b.Name)||!button.TryGetCurrentPattern(InvokePattern.Pattern,out pattern))continue;
    bool open=Native.IsWindowVisible(Panel());
    ((InvokePattern)pattern).Invoke();
    for(int n=0;n<30;n++){
     Thread.Sleep(25);
     if(Native.IsWindowVisible(Panel())!=open)return true;
    }
    return open;
   }
  }
  return false;
 }
 static bool busy;
 public static void Show(IsleDock d){
  if(busy)return;
  if(!App.Live||Env.Test!=""){App.Peek();return;}
  Sheet.CloseAll();Previews.Hide_();
  busy=true;
  var ui=SynchronizationContext.Current;
  ThreadPool.QueueUserWorkItem(_=>{
   bool ok=false;
   try{ok=Toggle();}catch(Exception ex){Env.Log("tray "+ex.GetType().Name);}
   ui.Post(state=>{
    busy=false;
    if(d.IsDisposed||!d.Visible||App.Peeking)return;
    var h=Panel();Native.RECT r;
    if(!ok&&!Native.IsWindowVisible(h)){App.Peek();return;}
    if(!Native.IsWindowVisible(h)||!Native.GetWindowRect(h,out r))return;
    int at=d.CellCenter("#tray");
    if(at==IsleDock.None)at=d.CellCenter("#clock");
    if(at==IsleDock.None)return;
    var box=Popup.Near(r.Rect.Size,d,at);
    Native.SetWindowPos(h,IntPtr.Zero,box.X,box.Y,0,0,0x15);
   },null);
  });
 }
}
