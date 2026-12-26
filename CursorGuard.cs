using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
namespace CatCursorDesktop {
 // An independent process can put the user's current Windows scheme back
 // even when the UI thread hangs or the parent process terminates abnormally.
 sealed class CursorWatch:IDisposable {
  readonly string key=@"Local\CatCursorWatch-"+Guid.NewGuid().ToString("N");
  EventWaitHandle arm,ping,restored,ready;
  Process worker;
  public CursorWatch(){
   try{
    arm=new EventWaitHandle(false,EventResetMode.ManualReset,key+"a");
    ping=new EventWaitHandle(false,EventResetMode.AutoReset,key+"p");
    restored=new EventWaitHandle(false,EventResetMode.AutoReset,key+"r");
    ready=new EventWaitHandle(false,EventResetMode.ManualReset,key+"s");
    using(var parent=Process.GetCurrentProcess()){
     worker=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--cursor-guard "+parent.Id+" "+key){
      UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
    }
   }catch(Exception e){Trace.WriteLine(e);}
  }
  public bool Alive {get{return worker!=null&&!worker.HasExited&&ready.WaitOne(0);}}
  public bool Recovered {get{return restored!=null&&restored.WaitOne(0);}}
  public void Pulse(){if(ping!=null)ping.Set();}
  public void Arm(){Pulse();arm.Set();}
  public void Disarm(){if(arm!=null)arm.Reset();}
  public void Dispose(){
   if(worker!=null)worker.Dispose();
   foreach(var ev in new[]{arm,ping,restored,ready})if(ev!=null)ev.Dispose();
  }
  [DllImport("user32.dll",SetLastError=true)]static extern bool SystemParametersInfo(uint action,uint param,IntPtr pv,uint flags);
  public static void Run(string[] args){
   try{
    int pid;
    if(args.Length!=3||!int.TryParse(args[1],out pid)||!args[2].StartsWith(@"Local\CatCursorWatch-"))return;
    string id=args[2];
    using(var parent=Process.GetProcessById(pid))
    using(var enabled=EventWaitHandle.OpenExisting(id+"a"))
    using(var beat=EventWaitHandle.OpenExisting(id+"p"))
    using(var signal=EventWaitHandle.OpenExisting(id+"r"))
    using(var started=EventWaitHandle.OpenExisting(id+"s")){
     started.Set();
     var last=Stopwatch.StartNew();
     for(;;){
      bool ended=parent.WaitForExit(150);
      if(beat.WaitOne(0))last.Restart();
      if((ended||last.ElapsedMilliseconds>1300)&&enabled.WaitOne(0)){
       if(SystemParametersInfo(0x57,0,IntPtr.Zero,2)){
        enabled.Reset();signal.Set();
       }
      }
      if(ended)break;
     }
    }
   }catch(Exception e){Trace.WriteLine(e);}
  }
 }
 partial class CatAppContext {
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int flags);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint id);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,System.Text.StringBuilder name,int n);
  [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr w,uint cmd);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr w);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr w);
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr w,out WindowBox b);
  [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr w,int attr,out int value,int size);
  [StructLayout(LayoutKind.Sequential)]struct WindowBox {public int left,top,right,bottom;}
  CursorWatch watch;
  long checkCursorAt,showUntil;
  IntPtr previousFront;
  uint lastPid;
  bool shellHost;
  bool ShellSurface(IntPtr h){
   if(h==IntPtr.Zero)return false;
   var name=new System.Text.StringBuilder(100);GetClassName(h,name,100);
   switch(name.ToString()){
    case "Windows.UI.Core.CoreWindow":case "XamlExplorerHostIslandWindow":
    case "TopLevelWindowForOverflowXamlIsland":case "ControlCenterWindow":return true;
   }
   uint pid;GetWindowThreadProcessId(h,out pid);
   if(lastPid==pid)return shellHost;
   lastPid=pid;shellHost=false;
   try{
    using(var p=Process.GetProcessById((int)pid)){
     switch(p.ProcessName.ToLowerInvariant()){
      case "startmenuexperiencehost":case "shellexperiencehost":case "searchhost":
      case "searchapp":case "textinputhost":case "shellexperience":shellHost=true;break;
     }
    }
   }catch(ArgumentException){}
   return shellHost;
  }
  bool Covered(){
   var rect=_overlay.ContentBounds;
   IntPtr h=_overlay.Handle;
   for(int i=0;i<32;i++){
    h=GetWindow(h,3); // GW_HWNDPREV
    if(h==IntPtr.Zero)break;
    if(!IsWindowVisible(h)||IsIconic(h)||(_debugOverlay!=null&&h==_debugOverlay.Handle)||(yarn!=null&&h==yarn.Handle))continue;
    WindowBox b;
    if(!GetWindowRect(h,out b)||!rect.IntersectsWith(Rectangle.FromLTRB(b.left,b.top,b.right,b.bottom)))continue;
    int cloaked;if(DwmGetWindowAttribute(h,14,out cloaked,4)==0&&cloaked!=0)continue;
    return true;
   }
   return false;
  }
  void CheckCursor(Point point){
   if(roam){if(_osCursorHidden)RestoreSystemCursors();return;}
   if(!_hideSystemCursor||watch==null)return;
   long now=clock.ElapsedMilliseconds;
   if(now<checkCursorAt)return;
   checkCursorAt=now+55;
   if(watch.Recovered){_osCursorHidden=false;showUntil=now+450;}
   bool safe=watch.Alive&&_overlay.Visible&&_overlay.ValidFrame&&
    (Stopwatch.GetTimestamp()-_overlay.LastPaint)<Stopwatch.Frequency/3;
   IntPtr front=GetForegroundWindow();
   bool shell=ShellSurface(front)||ShellSurface(GetAncestor(WindowFromPoint(point),2));
   if(front!=previousFront){_overlay.EnsureTopMost();previousFront=front;}
   if(!safe||shell||Covered()||play==2){
    showUntil=now+350;
    if(_osCursorHidden)RestoreSystemCursors();
    return;
   }
   if(now>=showUntil&&!_osCursorHidden){watch.Arm();ApplyHiddenSystemCursors();}
   if(_osCursorHidden)watch.Pulse();
  }
 }
}
