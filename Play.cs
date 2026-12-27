using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Windows.Media.Control;
namespace CatCursorDesktop {
 sealed class MediaGuard {
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr window,out RECT rect);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,System.Text.StringBuilder name,int length);
  [StructLayout(LayoutKind.Sequential)]struct RECT {public int left,top,right,bottom;}
  [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int flags);
  internal static bool Covers(Rectangle r,Rectangle b){
   return r.Left<=b.Left+2&&r.Top<=b.Top+2&&r.Right>=b.Right-2&&r.Bottom>=b.Bottom-2;
  }
  static bool CoversMonitor(IntPtr win){
   RECT r;
   if(win==IntPtr.Zero||!GetWindowRect(win,out r))return false;
   var name=new System.Text.StringBuilder(100);GetClassName(win,name,100);
   if(name.ToString()=="WorkerW"||name.ToString()=="Progman"||name.ToString()=="Shell_TrayWnd")return false;
   Rectangle b=Screen.FromHandle(win).Bounds;
   return Covers(Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom),b);
  }
  internal static bool Fullscreen(){
   IntPtr foreground=GetForegroundWindow();
   if(CoversMonitor(foreground))return true;
   // A fullscreen player can keep running on another monitor without focus.
   foreach(Screen screen in Screen.AllScreens){
    Rectangle r=screen.Bounds;
    IntPtr root=GetAncestor(WindowFromPoint(new Point(r.Left+r.Width/2,r.Top+r.Height/2)),2);
    if(root!=foreground&&CoversMonitor(root))return true;
   }
   return false;
  }
  static bool Playing(){
   var op=GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
   for(int i=0;i<80&&op.Status==Windows.Foundation.AsyncStatus.Started;i++)Thread.Sleep(10);
   if(op.Status!=Windows.Foundation.AsyncStatus.Completed)return true;
   foreach(var session in op.GetResults().GetSessions()){
    var p=session.GetPlaybackInfo();
    if(p!=null&&p.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)return true;
   }
   return false;
  }
  volatile bool blocked=true;
  int running;
  long checkedAt=-10000;
  public bool Blocked(long now){
   if(Fullscreen())return true;
   return MediaPlaying(now);
  }
  public bool MediaPlaying(long now){
   long age=now-Interlocked.Read(ref checkedAt);
   if(age>500&&Interlocked.CompareExchange(ref running,1,0)==0){
    ThreadPool.QueueUserWorkItem(delegate{
     try{blocked=Playing();}catch(Exception e){Trace.WriteLine(e);blocked=false;}
     finally{Interlocked.Exchange(ref checkedAt,now);Interlocked.Exchange(ref running,0);}
    });
   }
   return age>2000||blocked;
  }
 }
 partial class CatAppContext {
  [DllImport("dwmapi.dll")]static extern int DwmGetCompositionTimingInfo(IntPtr hwnd,[In,Out]byte[] timing);
  readonly byte[] timing=new byte[292];
  double syncAt;
  // Automatic motion has no live pointer to catch up with. Advance by one
  // refresh per tick, absorbing brief stalls instead of jumping to wall time.
  double autoTime,autoLast;
  double AutoClock(double now){
   if(autoLast==0)autoTime=now;
   else autoTime+=FrameInterval+Math.Min(FrameInterval*.1,Math.Max(-FrameInterval*.1,(now-autoTime-FrameInterval)*.08));
   autoLast=now;
   return autoTime;
  }
  public double NextFrame(double now,double previous){
   if(!_catVisible)return now+.04;
   double next=previous+FrameInterval;
   if(now>=syncAt){
    syncAt=now+1;
    try{
     timing[0]=36;timing[1]=1; // packed DWM_TIMING_INFO.cbSize = 292
     if(DwmGetCompositionTimingInfo(IntPtr.Zero,timing)==0){
      double period=BitConverter.ToInt64(timing,12)/(double)Stopwatch.Frequency;
      if(Math.Abs(period-FrameInterval)<FrameInterval*.025){
       FrameInterval=period;
       double phase=(Stopwatch.GetTimestamp()-BitConverter.ToInt64(timing,28))/(double)Stopwatch.Frequency;
       double delay=period-((phase+.0015)%period);
       if(delay<period*.52)delay+=period;
       next=now+delay;
      }
     }
    }catch(Exception e){Trace.WriteLine(e);}
   }
   // Discard missed ticks, never run multiple simulation updates back to back.
   while(next<=now+FrameInterval*.22)next+=FrameInterval;
   return next;
  }
  readonly Stopwatch clock=Stopwatch.StartNew();
  readonly MediaGuard media=new MediaGuard();
  readonly EventWaitHandle openPanel=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\CatCursorDesktopPanel");
  long activity,guardAt,checkPanel;
  const int DefaultIdleSeconds=300;
  int idleSeconds=DefaultIdleSeconds;
  long IdleDelay {get{return idleSeconds*1000L;}}
  int play,volume=25;
  bool playSound,roam=true,chatter,dragging;
  internal static bool RoamEnabled(object saved){return !object.Equals(saved,0);}
  int unusedSeconds=300,personality,bond;
  void ToggleRoam(){
   EndPlay();roam=!roam;
   if(roam&&_osCursorHidden)RestoreSystemCursors();
   SaveSettings();
   if(dashboard!=null&&dashboard.Visible&&!dashboard.ContainsFocus)dashboard.RefreshPage();
  }
  void ReleaseCat(){
   if(!dragging)return;
   dragging=false;_overlay.Capture=false;
   WebAction("toss");
  }
  readonly TaskbarBlink blink=new TaskbarBlink();
  bool notifyFlash;
  void ToggleFlash(){
   notifyFlash=!notifyFlash;
   if(notifyFlash&&play==3)blink.Start(playArea,_desktop);
   else{blink.Stop();WebAction("cancelBlink");}
   SaveSettings();
  }
  readonly WindowLedges ledges=new WindowLedges();
  bool resumeInput,automatic=true,soundOn=true,cancelPlay,guarded=true;
  Rectangle playArea;
  ShellSpots search;
  string playSpots="-";
  CatOverlayForm yarn;
  CatSurface toy;
  CatSound audio;
  Dashboard dashboard;
  void InitExtras(){
   _overlay.MouseDown+=(s,e)=>{
    if(play!=3||e.Button!=MouseButtons.Left)return;
    dragging=true;_overlay.Capture=true;WebAction("grab");
   };
   _overlay.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)ReleaseCat();};
   _overlay.MouseCaptureChanged+=(s,e)=>{if(!_overlay.Capture)ReleaseCat();};
   audio=new CatSound(_baseDir);
   audio.ExternalSound=()=>media.MediaPlaying(clock.ElapsedMilliseconds)||OtherAudio.Playing();
   SetVolume();
   if(_web!=null)_web.Sound=(state,fx)=>{
    if(play==3&&(fx&96)!=0){
     int updated=Math.Max(-20,Math.Min(20,bond+((fx&32)!=0?1:0)-((fx&64)!=0?1:0)));
     if(updated!=bond){bond=updated;SaveSettings();}
    }
    audio.Update(state,fx&15,_coat=="orange",clock.ElapsedMilliseconds);
   };
   if(Array.IndexOf(Environment.GetCommandLineArgs(),"--settings")>=0)OpenPanel();
  }
  void SetVolume(){
   audio.Volume=soundOn&&(play!=2||playSound)?volume:0;
   if(audio.Volume==0)audio.Clear();
  }
  void OpenPanel(){
   if(dashboard==null||dashboard.IsDisposed)dashboard=new Dashboard(this);
   dashboard.Show();dashboard.WindowState=FormWindowState.Normal;dashboard.Activate();dashboard.RefreshPage();
  }
  void NewPlay(int mode,bool fromIdle=false,bool scanned=false){
   if(!scanned)search=null;
   if(play!=0)EndPlay();
   if(mode==0)return;
   if(_web==null||!_web.Started){
    _tray.ShowBalloonTip(2000,"毛线球","需要网页动画引擎就绪后才能玩球。",ToolTipIcon.Info);return;
   }
   if(dashboard!=null && !fromIdle)dashboard.Hide();
   var monitor=Screen.FromPoint(Cursor.Position);
   playArea=mode==3?monitor.Bounds:monitor.WorkingArea;
   if(mode==2&&!scanned){
    search=new ShellSpots(playArea,fromIdle);
    cancelPlay=false;return;
   }
   autoLast=0;play=mode;cancelPlay=false;
   SetVolume();
   if(mode==3&&notifyFlash)blink.Start(playArea,_desktop);
   if(mode>=2)ledges.Start(playArea,_desktop,_scale,mode==3);
   _overlay.Draggable(mode==3);
   if(toy==null)toy=new CatSurface(1,128);
   yarn=new CatOverlayForm(mode==1||mode==3){HitRadius=17*Math.Max(.85,_scale)+4};
   if(mode==2){
    media.Blocked(clock.ElapsedMilliseconds);guarded=false;
    guardAt=clock.ElapsedMilliseconds+(fromIdle?150:800);
   }
   var window=yarn;
   bool holding=false;
   Action release=()=>{
    if(!holding)return;
    holding=false;window.Capture=false;
    if(window==yarn&&play==mode)WebAction("release");
   };
   window.MouseDown+=(s,e)=>{
    if(e.Button!=MouseButtons.Left)return;
    holding=true;window.Capture=true;WebAction("yarn");
   };
   window.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)release();};
   window.MouseCaptureChanged+=(s,e)=>{if(!window.Capture)release();};
   _web.BallWindow=yarn;_web.BallSurface=toy;_web.Invalidate();
  }
  void EndPlay(){
   activity=clock.ElapsedMilliseconds;cancelPlay=false;search=null;playSpots="-";
   if(play==0)return;
   dragging=false;_overlay.Draggable(false);play=0;ledges.Stop();blink.Stop();SetVolume();
   if(_web!=null){_web.BallWindow=null;if(!resumeInput)_web.Invalidate();}
   resumeInput=false;
   if(yarn!=null){yarn.Dispose();yarn=null;}
   Point p=Cursor.Position;
   _lastMouseX=_catX=p.X;_lastMouseY=_catY=p.Y;ResetFollow();
  }
  internal bool Eligible(long elapsed,bool enabled,bool blocked,bool buttons){
   return enabled&&elapsed>=IdleDelay&&!blocked&&!buttons;
  }
  void CheckPlay(Point p,bool moved){
   long now=clock.ElapsedMilliseconds;
   if(soundOn&&volume>0)media.MediaPlaying(now);
   if(moved)activity=now;
   if((play==2||search!=null)&&(moved||cancelPlay)){EndPlay();return;}
   if(_web==null||!_web.Started)return;
   if(roam){
    if(play==3&&now>=guardAt){
     guardAt=now+750;
     if(!Array.Exists(Screen.AllScreens,s=>s.Bounds==playArea))EndPlay();
    }
    if(play!=3)NewPlay(3,true);
    return;
   }
   if(search!=null){
    if(!search.Ready)return;
    var request=search;search=null;
    if(MediaGuard.Fullscreen()||(request.Idle&&(!automatic||media.Blocked(now)))){EndPlay();return;}
    playSpots=request.Pack(_desktop);
    NewPlay(2,request.Idle,true);return;
   }
   if(play!=0 && now>=guardAt && !Array.Exists(Screen.AllScreens,s=>s.WorkingArea==playArea)){EndPlay();return;}
   if(play==1){if(now>=guardAt)guardAt=now+1000;return;}
   if(!automatic&&play==0)return;
   if(now-activity<IdleDelay-2000&&play==0)return;
   if(now>=guardAt){guardAt=now+(play==2?150:250);guarded=media.Blocked(now);}
   if(play==2&&guarded){audio.Clear();EndPlay();return;}
   if(play==0&&Eligible(now-activity,automatic,guarded,Control.MouseButtons!=MouseButtons.None)){
    guarded=media.Blocked(now);
    if(!guarded)NewPlay(2,true);
   }
  }
  void EndExtras(){
   openPanel.Dispose();
   if(dashboard!=null)dashboard.Dispose();
   EndPlay();if(toy!=null)toy.Dispose();
   if(audio!=null)audio.Dispose();
  }
 }
}
