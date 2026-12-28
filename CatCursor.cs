using System;

using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyVersion("1.10.5.0")]

namespace CatCursorDesktop
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        private static System.Threading.Mutex _mutex;

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public Point pt;
        }

        private const uint PM_REMOVE = 1;
        private const uint WM_QUIT = 0x0012;
        [StructLayout(LayoutKind.Sequential)]
        struct Owner { public IntPtr ProcessId, ThreadId; }
        [DllImport("ntdll.dll")]
        static extern int NtQueryMutant(Microsoft.Win32.SafeHandles.SafeWaitHandle handle,
            int informationClass, out Owner owner, int size, out int returned);
        [DllImport("user32.dll")]
        static extern bool PostThreadMessage(uint thread, uint message, IntPtr w, IntPtr l);
        [DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int pid);

        static bool Acquire(System.Threading.Mutex mutex,int timeout)
        {
            try { return mutex.WaitOne(timeout); }
            catch(System.Threading.AbandonedMutexException) { return true; }
        }

        // The UI thread owns the mutex. The cursor watchdog uses the same EXE
        // but never owns it. Query MutantOwnerInformation instead of scanning names.
        static bool ReadOwner(out Owner owner)
        {
            int size;
            return NtQueryMutant(_mutex.SafeWaitHandle,1,out owner,IntPtr.Size*2,out size)==0
                && size==IntPtr.Size*2 && owner.ProcessId!=IntPtr.Zero && owner.ThreadId!=IntPtr.Zero;
        }
        static bool StartInstance()
        {
            using(var gate=new System.Threading.Mutex(false,@"Local\CatCursorDesktopLaunch"))
            {
                if(!Acquire(gate,15000))throw new TimeoutException("其他版本正在启动，请稍后重试。");
                try
                {
                    if(Acquire(_mutex,0))return true;
                    var timer=Stopwatch.StartNew();
                    while(timer.ElapsedMilliseconds<10000)
                    {
                        try
                        {
                            Owner owner,check;
                            if(!ReadOwner(out owner))break;
                            using(var app=Process.GetProcessById(owner.ProcessId.ToInt32()))
                            {
                                var assembly=System.Reflection.AssemblyName.GetAssemblyName(app.MainModule.FileName);
                                if(!assembly.Name.StartsWith("CatCursor",StringComparison.OrdinalIgnoreCase))break;
                                if(app.HasExited||!ReadOwner(out check)||!owner.Equals(check))continue;
                                if(assembly.Version>=typeof(Program).Assembly.GetName().Version)
                                {
                                    AllowSetForegroundWindow(app.Id);
                                    if(!Handoff.Trial)Panel.Set();
                                    return false;
                                }
                                // WM_QUIT runs the original cleanup, including cursor restoration.
                                if(PostThreadMessage((uint)owner.ThreadId.ToInt64(),WM_QUIT,IntPtr.Zero,IntPtr.Zero))
                                {
                                    if(Acquire(_mutex,10000))return true;
                                    throw new TimeoutException("旧版尚未退出，请关闭旧版后重试。");
                                }
                            }
                        }
                        catch(ArgumentException) { /* owner exited during inspection */ }
                        catch(InvalidOperationException) { }
                        catch(System.ComponentModel.Win32Exception e) { Trace.WriteLine(e);break; }
                        catch(EntryPointNotFoundException) { break; }
                        if(Acquire(_mutex,80))return true;
                    }
                    if(Acquire(_mutex,100))return true;
                    // Unknown owner or restricted access. Never force-close a process.
                    if(!Handoff.Trial)Panel.Set();
                    return false;
                }
                finally { gate.ReleaseMutex(); }
            }
        }
        internal static System.Threading.EventWaitHandle Panel;
        [STAThread]
        static void Main(string[] args)
        {
            if(args.Length>0&&args[0]=="--cursor-guard"){CursorWatch.Run(args);return;}
            if(Handoff.Begin(args))return;
            try { SetProcessDPIAware(); } catch { }
            MSG pending;
            PeekMessage(out pending,IntPtr.Zero,0,0,0);
            Panel=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\CatCursorDesktopPanel");
            _mutex=new System.Threading.Mutex(false,@"Local\CatCursorDesktopSingleton");
            if(!StartInstance()){_mutex.Dispose();Panel.Dispose();return;}

            try { timeBeginPeriod(1); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                using (var ctx = new CatAppContext())
                {
                    MSG msg;
                    while (ctx.Running)
                    {
                        while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                        {
                            if (msg.message == WM_QUIT) { ctx.Stop(); break; }
                            TranslateMessage(ref msg);
                            DispatchMessage(ref msg);
                        }
                        if (!ctx.Running) break;

                        double remainMs=ctx.Animate();
                        if(remainMs>0)
                        {
                            if (remainMs > 1.25) System.Threading.Thread.Sleep(1);
                            else System.Threading.Thread.SpinWait(50);
                        }
                    }
                }
            }
            finally
            {
                try { timeEndPeriod(1); } catch { }
                _mutex.ReleaseMutex();
                _mutex.Dispose();
                Panel.Dispose();
            }
            Handoff.Finish();
        }
    }

    class CatOverlayForm : Form
    {
        private const int WS_EX_LAYERED = 0x80000;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_TOPMOST = 0x8;
        private const int WS_EX_TOOLWINDOW = 0x80;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const byte AC_SRC_OVER = 0x00;
        private const byte AC_SRC_ALPHA = 0x01;
        private const int ULW_ALPHA = 0x02;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx; public int cy; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindow(
            IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private IntPtr _screenDc = IntPtr.Zero;
        private IntPtr _memDc = IntPtr.Zero;
        readonly bool interactive;
        bool draggable;
        public void Draggable(bool on){
            if(draggable==on)return;
            draggable=on;
            if(!on)Capture=false;
            UpdateStyles();
        }
        public bool Interactive { get {return interactive;} }
        public CatOverlayForm(bool interactive=false)
        {
            this.interactive=interactive;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Size = new Size(160, 160);
            Location = new Point(-1000, -1000);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            _screenDc = GetDC(IntPtr.Zero);
            _memDc = CreateCompatibleDC(_screenDc);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (_memDc != IntPtr.Zero) { DeleteDC(_memDc); _memDc = IntPtr.Zero; }
            if (_screenDc != IntPtr.Zero) { ReleaseDC(IntPtr.Zero, _screenDc); _screenDc = IntPtr.Zero; }
            base.OnHandleDestroyed(e);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | (interactive||draggable?0:WS_EX_TRANSPARENT) | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m){
            if(interactive&&m.Msg==0x84){
                Point p=PointToClient(Cursor.Position);
                if(Math.Pow(p.X-128,2)+Math.Pow(p.Y-128,2)>HitRadius*HitRadius){m.Result=(IntPtr)(-1);return;}
            }
            base.WndProc(ref m);
        }
        public double HitRadius=22;
        protected override bool ShowWithoutActivation { get { return true; } }

        public long LastPaint;
        public bool ValidFrame;
        public Rectangle ContentBounds;
        public void Present(CatSurface surface, int screenX, int screenY, byte alpha)
        {
            if (IsDisposed || !IsHandleCreated) return;
            int width = surface.Size, height = width;
            IntPtr previous = SelectObject(_memDc, surface.Handle);
            SIZE size = new SIZE { cx = width, cy = height };
            POINT pointSource = new POINT { x = 0, y = 0 };
            POINT topPos = new POINT { x = screenX, y = screenY };
            BLENDFUNCTION blend = new BLENDFUNCTION
            {
                BlendOp = AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = alpha,
                AlphaFormat = AC_SRC_ALPHA
            };
            bool ok = UpdateLayeredWindow(Handle, _screenDc, ref topPos, ref size, _memDc, ref pointSource, 0, ref blend, ULW_ALPHA);
            SelectObject(_memDc, previous);
            ValidFrame=ok&&alpha>=48;
            ContentBounds=new Rectangle(screenX+width/5,screenY+height/5,width*3/5,height*3/5);
            LastPaint=Stopwatch.GetTimestamp();
            if (!ok) Trace.WriteLine("Desktop surface unavailable, retrying next frame.");
        }

        public void EnsureTopMost()
        {
            if (!IsDisposed && IsHandleCreated && Visible)
            {
                SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
        }
    }

    partial class CatAppContext : IDisposable
    {
        public bool Running = true;
        public void Stop() { Running = false; }
        public void Dispose() { ExitApp(); }
        // Low-level hooks
        private const int WH_MOUSE_LL = 14;
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_MBUTTONDOWN = 0x0207;
        private long locateBlockedUntil;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_MOUSEHWHEEL = 0x020E;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);


        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

        [StructLayout(LayoutKind.Sequential)]
        private struct POINTAPI { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINTAPI ptScreenPos;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetCursorInfo(ref CURSORINFO pci);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadCursorFromFile(string lpFileName);

        [DllImport("user32.dll")]
        private static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetSystemCursor(IntPtr hcur, uint id);

        private const uint OCR_NORMAL = 32512;
        private const uint OCR_IBEAM = 32513;
        private const uint OCR_WAIT = 32514;
        private const uint OCR_CROSS = 32515;
        private const uint OCR_UP = 32516;
        private const uint OCR_SIZENWSE = 32642;
        private const uint OCR_SIZENESW = 32643;
        private const uint OCR_SIZEWE = 32644;
        private const uint OCR_SIZENS = 32645;
        private const uint OCR_SIZEALL = 32646;
        private const uint OCR_NO = 32648;
        private const uint OCR_HAND = 32649;
        private const uint OCR_APPSTARTING = 32650;

        private static readonly IntPtr IDC_IBEAM = new IntPtr(32513);

        private IntPtr _mouseHook = IntPtr.Zero;
        private IntPtr _kbdHook = IntPtr.Zero;
        private HookProc _mouseProc;
        private HookProc _kbdProc;

        private readonly string _baseDir;
        private readonly string _spritesDir;
        private readonly string _blankArrowPath;
        private readonly string _blankIBeamPath;
        private IntPtr _hIBeamDetect = IntPtr.Zero;
        private bool _osCursorHidden = false;

        private readonly CatOverlayForm _overlay;
        private readonly NotifyIcon _tray;
        private double _lastTime = 0;

        private readonly CatRig _rig = new CatRig();
        private CatSurface _surface;
        private WebEngine _web;
        private string _engineStatus="动画引擎：正在启动";
        private double nextFrame;
        private bool animating;
        // The dashboard move loop and the normal message pump share one clock
        // and deadline. Never send duplicate frames from nested messages.
        public double Animate(){
            if(!Running||animating)return 0;
            animating=true;
            try{
                double now=clock.Elapsed.TotalSeconds;
                if(Immediate)PumpWeb();
                if(now<nextFrame)return (nextFrame-now)*1000;
                if(!Immediate)PumpWeb();
                StepFrame(now);
                nextFrame=NextFrame(now,nextFrame);
                return 0;
            }finally{animating=false;}
        }
        private Rectangle _desktop;
        private byte _webAlpha=255;
        public bool Immediate {get{return _follow==Follow.Lock && _catVisible && play<2;}}
        public void PumpWeb(){
            if(clock.ElapsedMilliseconds>=checkPanel){
                checkPanel=clock.ElapsedMilliseconds+150;
                if(Program.Panel.WaitOne(0))OpenPanel();
                TickUpdates();
            }
            if(!Running||_web==null)return;
            if(!_catVisible){
                if(Handoff.Trial){
                    if(_web.Failed){Running=false;return;}
                    var p=Cursor.Position;
                    _web.Present(_surface,_overlay,_desktop,0);
                    _web.Send(clock.Elapsed.TotalSeconds,0,p,p.X,p.Y,_desktop,_scale,_coat=="orange");
                }
                return;
            }
            _web.Smooth=FrameInterval<.010;
            bool shown=_web.Present(_surface,_overlay,_desktop,_webAlpha);
            if(shown)ledges.WatchY=_web.LineY;
            if(shown&&play==3&&!dragging)_overlay.Draggable(_web.State!="notify"&&_web.State!="passIcon"&&_web.State!="peek");
            if(shown && _engineStatus!="动画引擎：网页原版")
                {
                    _engineStatus="动画引擎：网页原版";
                    if(dashboard!=null&&dashboard.Visible)dashboard.RefreshPage();
                }
        }
        private void Fallback(){
            EndPlay();if(audio!=null)audio.Clear();
            if(_web!=null){_web.Dispose();_web=null;}
            _engineStatus="动画引擎：本地兼容模式";
            if(dashboard!=null&&dashboard.Visible)dashboard.RefreshPage();
            ResetFollow();
        }
        private void WebAction(string name){if(_web!=null)_web.Event(name);}
        private void MenuAction(string name){
            WebAction(name);
            if(name=="roll")BeginRoll(true);
            else if(name=="sleep"){_idleTime=12;SetState("sleep");}
            else if(name=="stretch" || name=="loading"){
                _stateTime=0;_rollCooldown=name=="stretch"?2.8:3.2;_idleTime=0;SetState(name);
            }else TriggerAction(name);
        }
        private double _targetHeading;
        private bool _chasing;
        private double _nextMonitorCheck;
        public double FrameInterval = 1.0 / 144;
        [DllImport("gdi32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr CreateDC(string driver, string device, string output, IntPtr init);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc,int cap);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        private void UpdateRefresh(Point cur)
        {
            IntPtr dc=CreateDC("DISPLAY",Screen.FromPoint(cur).DeviceName,null,IntPtr.Zero);
            if(dc==IntPtr.Zero)return;
            int hz=GetDeviceCaps(dc,116);
            DeleteDC(dc);
            if(hz>=30 && hz<=500) FrameInterval=1.0/hz;
        }

        private string _coat = "black";
        private double _scale = 0.90;
        public bool IsVisible {get{return _catVisible;}}
        private bool _catVisible = true;
        private bool _hideSystemCursor = true;
        private bool _showHotspotDot;
        private CatOverlayForm _debugOverlay;
        private CatSurface _debugSurface;
        private enum Follow { Lock, Stroll, Natural }
        private Follow _follow = Follow.Lock;
        private double _bodyPace, _aimX, _aimY, _pace, _still, _travel;
        private bool _walking;
        private string _textAvoidMode = "fade"; // "fade" | "hide" | "off"
        private double _currentAlpha = 255.0;
        private bool _isOverText = false;
        private int _cursorCheckTick = 0;

        // Typing activity timestamp (no key logging! only records when a key was last pressed)
        private volatile int _lastKeyTick = Environment.TickCount - 10000;

        // Physics & state
        private double _catX, _catY;
        private double _lastMouseX, _lastMouseY;
        private double _velX = 0, _velY = 0;
        private double _idleTime = 0;
        private double _moveCooldown = 0;
        private double _rollCooldown = 0;
        private volatile bool _scrollTriggered = false;
        private double _wheelDistance, _wheelRate, _rollVelocity, _rollTravel;
        private int _wheelDirection=1;
        private bool _demoRoll, _unfolding;

        private void BeginRoll(bool demo)
        {
            if (_state!="roll" || demo){
                _rig.RollCycle=.90;
                _rig.Tuck=0;
                _rollVelocity=_rollTravel=_wheelRate=0;
                SetState("roll");
            }
            _demoRoll=demo; _unfolding=false;
            if(demo)_wheelDirection=1;
            _rollCooldown=demo?1.6:.16;
            _idleTime=0;
        }

        private void UpdateRoll(double dt)
        {
            double input=_demoRoll?1800:Math.Abs(_wheelDistance)/dt;
            _wheelDistance=0;
            _wheelRate+=(input-_wheelRate)*(1-Math.Exp(-dt/.14));
            double f=Math.Min(1,Math.Max(0,(_wheelRate-250)/4250));
            if(_unfolding){
                _rig.Tuck=Math.Max(0,_rig.Tuck-dt/.16);
                if(_rig.Tuck<=0) SetState("idle");
                return;
            }
            if(_rig.Tuck<1){
                _rig.Tuck=Math.Min(1,_rig.Tuck+dt/.10);
                return;
            }
            double desired=_rollCooldown>0 ? _wheelDirection*(1.15+1.85*f*f*(3-2*f))
                : (_rollVelocity<0?-3.3:3.3);
            _rollVelocity+=(desired-_rollVelocity)*(1-Math.Exp(-dt/.07));
            double prev=_rig.RollCycle;
            _rig.RollCycle+=_rollVelocity*dt;
            _rollTravel+=Math.Abs(_rollVelocity)*dt;
            if(_rollCooldown<=0 && _rollTravel>.60 &&
                Math.Floor(prev-.90)!=Math.Floor(_rig.RollCycle-.90)){
                _rig.RollCycle=.90; _unfolding=true;
            }
        }
        private string _state = "idle";
        private double _stateTime = 0;

        private int _lastTopMostTick = 0;

        // Shake detection
        private double _shakeEnergy = 0;
        private double _lastDxSign = 0;
        private double _lastShakeCooldown = 0;

        // Pending action from mouse hook
        private volatile string _pendingAction = null;


        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupAppName = "CatCursorDesktop";

        private const string SettingsKey = @"Software\CatCursorDesktop\Preferences";

        private void LoadSettings()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(SettingsKey))
                {
                    roam=RoamEnabled(k==null?null:k.GetValue("Roam"));
                    if (k == null) return;
                    notifyFlash=object.Equals(k.GetValue("TaskbarBlink"),1);
                    personality=Math.Max(0,Math.Min(2,k.GetValue("RoamPersonality") as int? ?? 0));
                    bond=Math.Max(-20,Math.Min(20,k.GetValue("RoamBond") as int? ?? 0));
                    chatter=object.Equals(k.GetValue("RoamMeow"),1);
                    unusedSeconds=Math.Max(1,Math.Min(86400,k.GetValue("RoamUnused") as int? ?? 300));
                    automatic=!object.Equals(k.GetValue("YarnAuto"),0);
                    int seconds=k.GetValue("YarnIdleSeconds") as int? ?? DefaultIdleSeconds;
                    idleSeconds=seconds>0?seconds:DefaultIdleSeconds;
                    soundOn=!object.Equals(k.GetValue("SoundOn"),0);
                    playSound=object.Equals(k.GetValue("AutoPlaySound"),1);
                    volume=Math.Max(0,Math.Min(100,k.GetValue("SoundVolume") as int? ?? 25));
                    if (k.GetValue("Coat") as string == "orange") _coat = "orange";
                    int? size = k.GetValue("SizePercent") as int?;
                    if (size == 70 || size == 90 || size == 115 || size == 145)
                        _scale = size.Value / 100.0;
                    string mode = k.GetValue("TextAvoid") as string;
                    if (mode == "off" || mode == "hide" || mode == "fade") _textAvoidMode = mode;
                    _follow = object.Equals(k.GetValue("LockToCursor"), 0) ? Follow.Stroll : Follow.Lock;
                    if (object.Equals(k.GetValue("NaturalFollow"), 1)) _follow = Follow.Natural;
                    _showHotspotDot = object.Equals(k.GetValue("DebugHotspot"), 1);
                    _hideSystemCursor = !object.Equals(k.GetValue("HideSystemCursor"), 0);
                    _catVisible = !object.Equals(k.GetValue("CatVisible"), 0);
                }
            }
            catch (Exception ex) { Trace.WriteLine(ex); }
        }

        private void SaveSettings()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(SettingsKey))
                {
                    k.SetValue("Roam",roam?1:0);
                    k.SetValue("RoamMeow",chatter?1:0);
                    k.SetValue("RoamUnused",unusedSeconds);
                    k.SetValue("TaskbarBlink",notifyFlash?1:0);
                    k.SetValue("RoamPersonality",personality);
                    k.SetValue("RoamBond",bond);
                    k.SetValue("YarnAuto",automatic?1:0);
                    k.SetValue("YarnIdleSeconds",idleSeconds);
                    k.SetValue("SoundOn",soundOn?1:0);
                    k.SetValue("AutoPlaySound",playSound?1:0);
                    k.SetValue("SoundVolume",volume);
                    k.SetValue("Coat", _coat);
                    k.SetValue("SizePercent", (int)Math.Round(_scale * 100));
                    k.SetValue("TextAvoid", _textAvoidMode);
                    if (_follow != Follow.Natural) k.SetValue("LockToCursor", _follow == Follow.Lock ? 1 : 0);
                    k.SetValue("NaturalFollow", _follow == Follow.Natural ? 1 : 0);
                    k.SetValue("DebugHotspot", _showHotspotDot ? 1 : 0);
                    k.SetValue("HideSystemCursor", _hideSystemCursor ? 1 : 0);
                    k.SetValue("CatVisible", _catVisible ? 1 : 0);
                }
            }
            catch (Exception ex)
            {
                Trace.WriteLine(ex);
                if (_tray != null) _tray.ShowBalloonTip(4000, "Cat Cursor", "设置保存失败，下次启动可能无法恢复。", ToolTipIcon.Warning);
            }
        }

        public CatAppContext()
        {
            _baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _spritesDir = Path.Combine(_baseDir, "sprites");
            _blankArrowPath = Path.Combine(_baseDir, "blank_arrow.cur");
            _blankIBeamPath = Path.Combine(_baseDir, "blank_ibeam.cur");

            if (!Directory.Exists(_spritesDir))
            {
                MessageBox.Show("找不到 sprites 资源文件夹：\n" + _spritesDir, "Cat Cursor 错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Running = false;
                return;
            }

            AppDomain.CurrentDomain.ProcessExit += (s, e) => RestoreSystemCursors();

            LoadSettings();
            _surface = new CatSurface(_scale);

            Point cur = Cursor.Position;
            _catX = cur.X;
            _catY = cur.Y;
            _lastMouseX = cur.X;
            _lastMouseY = cur.Y;
            _lastTime = 0;

            _overlay = new CatOverlayForm();
            if (_catVisible) _overlay.Show();

            watch=new CursorWatch();
            _hIBeamDetect = LoadCursor(IntPtr.Zero, IDC_IBEAM);

            _tray = BuildTray();
            _desktop=SystemInformation.VirtualScreen;
            try{_web=new WebEngine(_baseDir);}catch(Exception e){Trace.WriteLine(e);Fallback();}

            InitExtras();
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"--rollback")>=0){
                updateText="已恢复旧版，自动跳过 "+Handoff.FailedTag;
                _tray.ShowBalloonTip(4000,"已恢复旧版",updateText,ToolTipIcon.Warning);
            }
            _mouseProc = MouseHookCallback;
            _kbdProc = KeyboardHookCallback;
            using (Process p = Process.GetCurrentProcess())
            using (ProcessModule m = p.MainModule)
            {
                IntPtr mod = GetModuleHandle(m.ModuleName);
                _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, mod, 0);
                _kbdHook = SetWindowsHookEx(WH_KEYBOARD_LL, _kbdProc, mod, 0);
            }
        }

        private void ApplyHiddenSystemCursors()
        {
            if (!File.Exists(_blankArrowPath) || !File.Exists(_blankIBeamPath)) return;
            try
            {
                _osCursorHidden=true;
                uint[] normalIds = {
                    OCR_NORMAL, OCR_WAIT, OCR_CROSS, OCR_UP,
                    OCR_SIZENWSE, OCR_SIZENESW, OCR_SIZEWE, OCR_SIZENS,
                    OCR_SIZEALL, OCR_NO, OCR_HAND, OCR_APPSTARTING
                };
                foreach (uint id in normalIds)
                {
                    IntPtr h = LoadCursorFromFile(_blankArrowPath);
                    if (h==IntPtr.Zero||!SetSystemCursor(h,id)){RestoreSystemCursors();return;}
                }

                IntPtr hBeam = LoadCursorFromFile(_blankIBeamPath);
                if (hBeam==IntPtr.Zero||!SetSystemCursor(hBeam,OCR_IBEAM)){RestoreSystemCursors();return;}
                _hIBeamDetect = LoadCursor(IntPtr.Zero, IDC_IBEAM);
            }
            catch { RestoreSystemCursors(); }
        }

        private void RestoreSystemCursors()
        {
            if (!_osCursorHidden) return;
            try
            {
                if(!SystemParametersInfo(0x0057,0,IntPtr.Zero,2))return;
                if(watch!=null)watch.Disarm();
                _hIBeamDetect = LoadCursor(IntPtr.Zero, IDC_IBEAM);
                _osCursorHidden = false;
            }
            catch { }
        }

        private void RestoreWindowsDefaultScheme()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors", true))
                {
                    if (k != null)
                    {
                        k.SetValue("", "Windows Default");
                        k.SetValue("Scheme Source", 2);
                        string[] roles = { "Arrow", "Help", "AppStarting", "Wait", "Crosshair", "IBeam", "NWPen", "No", "SizeNS", "SizeWE", "SizeNWSE", "SizeNESW", "SizeAll", "UpArrow", "Hand", "Pin", "Person" };
                        foreach (var r in roles) k.SetValue(r, "");
                    }
                }
                if(!SystemParametersInfo(0x0057,0,IntPtr.Zero,2))return;
                if(watch!=null)watch.Disarm();
                _osCursorHidden = false;
                _hideSystemCursor = false;
                SaveSettings();
                _hIBeamDetect = LoadCursor(IntPtr.Zero, IDC_IBEAM);
            }
            catch { }
        }

        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr h);
        private Icon CreateTrayIcon(bool large=false)
        {
            string path=Path.Combine(_spritesDir,_coat+".ico");
            if(File.Exists(path)){
                try{return new Icon(path,large?SystemInformation.IconSize:SystemInformation.SmallIconSize);}
                catch(Exception e){Trace.WriteLine(e);}
            }
            try
            {
                string file = Path.Combine(_spritesDir, _coat + "_idle.png");
                if (File.Exists(file))
                {
                    using (Bitmap sheet = new Bitmap(file))
                    using (Bitmap icoBmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb))
                    using (Graphics g = Graphics.FromImage(icoBmp))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(sheet, new Rectangle(0, 0, 32, 32), new Rectangle(24, 28, 112, 112), GraphicsUnit.Pixel);
                        IntPtr h=icoBmp.GetHicon();
                        try { using (Icon icon=Icon.FromHandle(h)) return (Icon)icon.Clone(); }
                        finally { DestroyIcon(h); }
                    }
                }
            }
            catch { }
            return (Icon)SystemIcons.Application.Clone();
        }

        private NotifyIcon BuildTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("退出", null, (s,e)=>ExitApp());
            var ni = new NotifyIcon
            {
                Icon = CreateTrayIcon(),
                Text = "Cat Cursor 桌面猫咪（左键打开，右键退出）",
                ContextMenuStrip = menu,
                Visible = true
            };
            ni.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)OpenPanel();};
            return ni;
        }

        private void SwitchCoat(string coat)
        {
            _coat = coat;
            if (_tray != null) { Icon old=_tray.Icon; _tray.Icon = CreateTrayIcon(); old.Dispose(); }
            if(dashboard!=null&&!dashboard.IsDisposed){
                Icon old=dashboard.Icon;
                dashboard.Icon=CreateTrayIcon(true);
                if(old!=null)old.Dispose();
            }
            MenuAction("meow");
            SaveSettings();
        }

        private void SetScale(double s)
        {
            if(play==3)EndPlay();
            if(yarn!=null)yarn.HitRadius=17*Math.Max(.85,s)+4;
            CatSurface next = new CatSurface(s);
            _surface.Dispose();
            _surface = next;
            _scale = s;
            SaveSettings();
        }

        // The pointer can be far outside the cat surface in chase mode.
        private void PresentDebugPoint(Point p, byte alpha)
        {
            if(!_showHotspotDot || !_catVisible || play==2){
                if(_debugOverlay!=null && _debugOverlay.Visible) _debugOverlay.Hide();
                return;
            }
            if(_debugOverlay==null){
                _debugSurface=new CatSurface(1,6);
                Graphics g=_debugSurface.Canvas;
                g.Clear(Color.Transparent);
                g.FillEllipse(Brushes.Black,-3,-3,7,7);
                g.FillEllipse(Brushes.Gold,-2,-2,5,5);
                g.Flush(FlushIntention.Sync);
                _debugOverlay=new CatOverlayForm();
            }
            if(!_debugOverlay.Visible)_debugOverlay.Show();
            _debugOverlay.Present(_debugSurface,p.X-6,p.Y-6,alpha);
        }

        private void ToggleHotspotDot()
        {
            _showHotspotDot = !_showHotspotDot;
            PresentDebugPoint(Cursor.Position,(byte)_currentAlpha);
            SaveSettings();
        }

        private void ResetFollow()
        {
            _bodyPace=_aimX=_aimY=_pace=_still=_travel=0;
            _chasing=_walking=false;
            _targetHeading=_rig.Heading;
        }

        private void SetFollowMode(Follow mode)
        {
            if(roam)ToggleRoam();
            if (_follow != mode) ResetFollow();
            _follow = mode;
            if(_web!=null)_web.Invalidate();
            SaveSettings();
        }

        private void SetTextAvoid(string mode)
        {
            _textAvoidMode = mode;
            SaveSettings();
        }

        private void ToggleHideSystemCursor()
        {
            _hideSystemCursor = !_hideSystemCursor;
            if (!_hideSystemCursor) RestoreSystemCursors();
            SaveSettings();
        }

        private void ToggleVisible()
        {
            EndPlay();audio.Clear();_catVisible = !_catVisible;
            if(_web!=null)_web.Invalidate();
            if (_catVisible)
            {
                Point p=Cursor.Position;
                ResetFollow();
                _lastMouseX=_catX=p.X; _lastMouseY=_catY=p.Y; _velX=_velY=0;
                _overlay.Show();
                _overlay.ValidFrame=false;
            }
            else
            {
                _overlay.Hide();
                PresentDebugPoint(Point.Empty,0);
                RestoreSystemCursors();
            }
            SaveSettings();
        }

        private bool IsCursorIBeam()
        {
            try
            {
                CURSORINFO ci = new CURSORINFO();
                ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
                if (GetCursorInfo(ref ci) && (ci.flags & 1) != 0)
                {
                    if (_hIBeamDetect != IntPtr.Zero && ci.hCursor == _hIBeamDetect)
                        return true;
                }
            }
            catch { }
            return false;
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                    return k != null && k.GetValue(StartupAppName) != null;
            }
            catch { return false; }
        }

        private void ToggleStartup()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(StartupRegKey))
                {
                    if (k == null) return;
                    if (IsStartupEnabled())
                    {
                        k.DeleteValue(StartupAppName, false);
                    }
                    else
                    {
                        k.SetValue(StartupAppName, "\"" + Application.ExecutablePath + "\"");
                    }
                }
            }
            catch { }
        }

        private void TriggerAction(string action)
        {
            _idleTime = _rollCooldown = _stateTime = 0;
            SetState(action);
        }

        private void SetState(string next)
        {
            if (_state == next) return;
            _state = next;
            _stateTime = 0;
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _catVisible)
            {
                int msg = wParam.ToInt32();
                activity=clock.ElapsedMilliseconds;
                if(search!=null)cancelPlay=true;
                if(play==2){
                    cancelPlay=true;
                    if(msg!=0x0200 && _web!=null && !resumeInput){
                        _web.Invalidate();
                        resumeInput=true;
                    }
                }
                if(msg==0x0200&&_web!=null&&play!=2)
                    _web.Sample(Marshal.ReadInt32(lParam)-_desktop.X,Marshal.ReadInt32(lParam,4)-_desktop.Y,Marshal.ReadInt32(lParam,16));
                if(play==3){
                    if(msg!=0x0200)locateBlockedUntil=clock.ElapsedMilliseconds+220;
                    return CallNextHookEx(_mouseHook,nCode,wParam,lParam);
                }
                if(msg==WM_LBUTTONDOWN) WebAction((Control.ModifierKeys & Keys.Control)!=0?"right":"left");
                else if(msg==0x0202) WebAction("release");
                else if(msg==WM_RBUTTONDOWN) WebAction("right");
                else if(msg==WM_MBUTTONDOWN) WebAction("both");
                if (msg == WM_LBUTTONDOWN) _pendingAction = "pawLeft";
                else if (msg == WM_RBUTTONDOWN) _pendingAction = "pawRight";
                else if (msg == WM_MBUTTONDOWN) _pendingAction = "pawBoth";
                else if (msg == WM_MOUSEWHEEL || msg == WM_MOUSEHWHEEL){
                    int delta=Marshal.ReadInt16(lParam,10);
                    if(msg==WM_MOUSEWHEEL)delta=-delta;
                    if(delta!=0){
                        if(_web!=null && (Control.ModifierKeys & Keys.Control)==0)
                            _web.Wheel(msg==WM_MOUSEHWHEEL?delta:0,msg==WM_MOUSEWHEEL?delta:0);
                        _wheelDistance+=delta;
                        _wheelDirection=Math.Sign(delta);
                        _scrollTriggered=true;
                    }
                }
            }
            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    // Only volume controls are forwarded as named actions. No text is sent.
                    int vk=Marshal.ReadInt32(lParam);
                    if(vk==0xAD)WebAction("VolumeMute");
                    else if(vk==0xAE)WebAction("VolumeDown");
                    else if(vk==0xAF)WebAction("VolumeUp");
                    _lastKeyTick = Environment.TickCount;
                }
            }
            return CallNextHookEx(_kbdHook, nCode, wParam, lParam);
        }

        // Predict direction only. Position converges toward the live pointer
        // without overshooting it, even after a reversal or a monitor change.
        private double NaturalStep(double dt, double mx, double my, double mdx, double mdy)
        {
            double dx=mx-_catX, dy=my-_catY;
            double gap=Math.Sqrt(dx*dx+dy*dy);
            double distance=Math.Sqrt(mdx*mdx+mdy*mdy);
            bool moving=distance>0;
            _still=moving ? 0 : _still+dt;
            _travel=_still>.065 ? 0 : Math.Min(8, _travel+distance);
            double sample=Math.Min(3600*_scale,distance/dt);
            double gain=1-Math.Exp(-dt/(mdx*_aimX+mdy*_aimY<0 ? .009 : .024));
            double rate=moving ? sample/distance : 0;
            _aimX+=(mdx*rate-_aimX)*gain;
            _aimY+=(mdy*rate-_aimY)*gain;
            _pace+=(sample-_pace)*(1-Math.Exp(-dt/(moving ? .032 : .025)));
            double speed=_pace/_scale;
            if(moving && _travel>=2 && speed>12){
                double lead=.045+.070*Math.Min(1,Math.Max(0,(speed-150)/270));
                double magnitude=Math.Sqrt(_aimX*_aimX+_aimY*_aimY);
                lead=Math.Min(lead,28*_scale/Math.Max(.001,magnitude));
                double x=dx+_aimX*lead,y=dy+_aimY*lead;
                double facingX=Math.Sin(_rig.Heading), facingY=Math.Cos(_rig.Heading);
                double hold=_scale*(speed<145?17:8);
                x+=facingX*hold;
                y+=facingY*hold*.55;
                if(x*mdx+y*mdy<0 && speed>140){x=mdx;y=mdy;}
                if(x*x+y*y>.01)_targetHeading=Math.Atan2(x,y);
            }
            // A head start for small moves, followed by a short, bounded tow.
            double tau=.009+.017*Math.Min(1,speed/250);
            if(!moving)tau=.014;
            double lag=Math.Min(34*_scale,gap*Math.Exp(-dt/tau));
            if(moving && dx*mdx+dy*mdy<0)lag=0;
            if(lag<.35 || _still>=.095)lag=0;
            double fraction=gap>0 ? lag/gap : 0;
            _catX=mx-dx*fraction; _catY=my-dy*fraction;

            // Hysteresis avoids repeatedly restarting the walk cycle on slow input.
            _walking=_travel>=2 && _still<.065 && speed>(_walking?9:20);
            double travelled=Math.Sqrt(Math.Pow(mx-dx-_catX,2)+Math.Pow(my-dy-_catY,2));
            double bodySpeed=travelled/(_scale*dt);
            _bodyPace+=(bodySpeed-_bodyPace)*(1-Math.Exp(-dt/.043));
            double alignment=Math.Cos(_targetHeading-_rig.Heading);
            double brake=1-.86*Math.Max(0,Math.Min(1,(.68-alignment)/.95));
            return _walking ? Math.Min(4000,(.72*_bodyPace+.28*speed)*brake) : 0;
        }

        public void StepFrame(double now)
        {
            if (!_catVisible || !Running) return;

            const double fallbackDt = 1.0 / 144.0;
            double dt = _lastTime == 0 ? fallbackDt : (now - _lastTime);
            _lastTime = now;
            dt = dt <= 0 ? fallbackDt : Math.Min(.05, dt);

            Point cur = Cursor.Position;
            if(now >= _nextMonitorCheck){_desktop=SystemInformation.VirtualScreen;UpdateRefresh(cur);_nextMonitorCheck=now+1;}
            double mx = cur.X;
            double my = cur.Y;
            double mdx = mx - _lastMouseX;
            double mdy = my - _lastMouseY;
            _lastMouseX = mx;
            _lastMouseY = my;

            _velX += (mdx / dt - _velX) * Math.Min(1.0, 22.0 * dt);
            _velY += (mdy / dt - _velY) * Math.Min(1.0, 22.0 * dt);
            double speedMag = Math.Sqrt(_velX * _velX + _velY * _velY);

            if(_web!=null && _web.Failed)Fallback();
            CheckPlay(cur,mdx!=0||mdy!=0);
            CheckCursor(cur);
            bool nativeWeb=_web!=null && _web.Started;
            if(!nativeWeb){
            // Track reversals in pixels per second, independent of refresh rate.
            _lastShakeCooldown = Math.Max(0, _lastShakeCooldown-dt);
            if(Math.Abs(mdx) > 2592*dt){
                double sign=Math.Sign(mdx);
                if(sign!=_lastDxSign){_shakeEnergy++;_lastDxSign=sign;}
            }
            _shakeEnergy=Math.Max(0,_shakeEnergy-dt*3.8);
            if(_shakeEnergy>=5.5 && _lastShakeCooldown<=0 && _state!="spinFall"){
                _shakeEnergy=0; _lastShakeCooldown=4.2; TriggerAction("spinFall");
            }

            }
            bool moved = mdx!=0 || mdy!=0;
            _moveCooldown = moved ? .12 : Math.Max(0,_moveCooldown-dt);
            double speed=0;
            if(_follow==Follow.Natural){
                if(!nativeWeb)speed=NaturalStep(dt,mx,my,mdx,mdy);
                else {_catX=mx;_catY=my;}
            }else if(_follow==Follow.Lock){
                _catX=mx; _catY=my; _chasing=false;
                if(moved && speedMag>5) {
                    // A reversal must not leave the previous heading after a short flick.
                    _targetHeading=mdx*_velX+mdy*_velY<0 ? Math.Atan2(mdx,mdy) : Math.Atan2(_velX,_velY);
                }
                if(_moveCooldown>0 && speedMag>25) speed=speedMag;
            }else{
                double dx=mx-_catX,dy=my-_catY,dist=Math.Sqrt(dx*dx+dy*dy);
                _chasing=dist>(_chasing?12:28)*_scale;
                if(_chasing){
                    _targetHeading=Math.Atan2(dx,dy);
                    speed=dist>110*_scale?Math.Min(680,260+dist*2.1):Math.Min(230,95+dist*1.6);
                    double fraction=Math.Min(1,speed*dt/dist);
                    _catX+=dx*fraction; _catY+=dy*fraction;
                }
            }

            if(_web!=null){
                bool operating=play==3&&(clock.ElapsedMilliseconds<locateBlockedUntil||Control.MouseButtons!=MouseButtons.None);
                if(play==3){var popup=ledges.TakePopup();if(popup!=null)_web.Event(popup);}
                if(play==3&&notifyFlash){var flash=blink.Take();if(flash!=null)_web.Event(flash);}
                _web.Send(play==2?AutoClock(now):now,play>=2?play:(int)_follow,cur,_catX,_catY,_desktop,_scale,_coat=="orange",play,playArea,play==3?unusedSeconds+","+(chatter?1:0)+","+personality+","+bond+","+(operating?1:0)+"|"+ledges.Data:play==2?playSpots+"|"+ledges.Data:playSpots);
            }
            if(nativeWeb){
                _pendingAction=null;_scrollTriggered=false;_wheelDistance=0;
            }else{
            // Gestures share the same root orientation and never stop position tracking.
            _rollCooldown=Math.Max(0,_rollCooldown-dt);
            if(_scrollTriggered){
                _scrollTriggered=false;
                if(_state!="spinFall") BeginRoll(false); else _wheelDistance=0;
            }
            if(_state=="roll")UpdateRoll(dt);
            string act=_pendingAction;
            _pendingAction=null;
            if(act!=null && (_state!="spinFall" || _follow==Follow.Natural)){
                _rig.Strike(act); _idleTime=0;
                if(_state=="sleep" || _state=="lieDown" || _state=="sit" || _state=="roll" || _state=="meow") SetState("idle");
            }
            _idleTime=moved || speed>0 ? 0 : _idleTime+dt;
            bool busy=(_state=="spinFall" && _stateTime<3.6)
                || (_state=="meow" && _stateTime<1.1)
                || (_state=="purr360" && _stateTime<2.6)
                || (_state=="wake" && _stateTime<2.8)
                || _state=="roll" || ((_state=="loading" || _state=="stretch") && _rollCooldown>0);
            if(!busy){
                bool run=_follow==Follow.Natural ? speed>(_state=="run"?130:185) :
                    _follow==Follow.Lock ? speed>(_state=="run"?425:480) : speed>230;
                if(speed>0) SetState(run?"run":"walk");
                else if(_idleTime>=10) SetState("sleep");
                else if(_idleTime>=8.2) SetState("lieDown");
                else if(_idleTime>=3.2) SetState("sit");
                else SetState("idle");
            }

            }
            // Detect text-box hover (IBeam) OR active keyboard typing (last 2.5s)!
            _cursorCheckTick++;
            if (_cursorCheckTick >= 6)
            {
                _cursorCheckTick = 0;
                _isOverText = IsCursorIBeam();
            }
            bool isTyping = unchecked(Environment.TickCount - _lastKeyTick) < 2500;
            bool shouldFade = _isOverText || isTyping;

            double targetAlpha = 255.0;
            if (shouldFade)
            {
                if (_textAvoidMode == "fade") targetAlpha = 78.0;     // ~30% opacity so text is super readable!
                else if (_textAvoidMode == "hide") targetAlpha = 0.0;
            }
            double fadeRate = targetAlpha < _currentAlpha ? 22.0 : 10.0;
            _currentAlpha += (targetAlpha - _currentAlpha) * Math.Min(1.0, fadeRate * dt);
            byte renderAlpha = (byte)Math.Max(0, Math.Min(255, Math.Round(_currentAlpha)));

            _webAlpha=play>=2?(byte)255:renderAlpha;
            if(!nativeWeb){
            _stateTime += dt;

            if(_follow!=Follow.Lock){
                double catchUp=_follow==Follow.Natural ? _rig.ContactWeight(dt) : _rig.CatchUp(dt);
                _catX+=(mx-_catX)*catchUp; _catY+=(my-_catY)*catchUp;
            }
            _rig.SetTravel(_catX/_scale,_catY/_scale,mdx,mdy);
            _rig.Advance(dt,_targetHeading,speed,_state,_stateTime,_follow==Follow.Natural);
            _rig.Draw(_surface.Canvas,_state,_stateTime,_coat=="orange");
            _overlay.Present(_surface,(int)Math.Round(_catX)-_surface.Size/2,
                (int)Math.Round(_catY)-_surface.Size/2,renderAlpha);

            }
            PresentDebugPoint(cur,renderAlpha);
            _lastTopMostTick++;
            if (_lastTopMostTick >= 288)
            {
                _lastTopMostTick = 0;
                _overlay.EnsureTopMost();
                if(play==3&&yarn!=null)yarn.EnsureTopMost();
                if(_debugOverlay!=null)_debugOverlay.EnsureTopMost();
            }
        }

        private bool _exited = false;
        private void ExitApp()
        {
            if (_exited) return;
            _exited = true;
            Running = false;
            RestoreSystemCursors();
            if(watch!=null){watch.Dispose();watch=null;}
            if (_mouseHook != IntPtr.Zero) { UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
            if (_kbdHook != IntPtr.Zero) { UnhookWindowsHookEx(_kbdHook); _kbdHook = IntPtr.Zero; }
            if(request!=null)request.Cancel();
            EndExtras();
            if (_tray != null) { _tray.Visible = false; Icon icon=_tray.Icon;var menu=_tray.ContextMenuStrip; _tray.Dispose();menu.Dispose();icon.Dispose(); }
            if (_overlay != null) { _overlay.Close(); _overlay.Dispose(); }
            if (_debugOverlay != null) _debugOverlay.Dispose();
            if (_debugSurface != null) _debugSurface.Dispose();
            if (_web != null) _web.Dispose();
            if (_surface != null) _surface.Dispose();
            _rig.Dispose();
        }
    }
}
