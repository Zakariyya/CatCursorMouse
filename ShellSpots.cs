using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Microsoft.Win32;
using Accessibility;

namespace CatCursorDesktop {
 // Observe a narrow strip of the visible shell only. No app names or text.
 sealed class TaskbarBlink {
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr root,IntPtr after,string cls,string text);
  [StructLayout(LayoutKind.Sequential)]struct RECT {public int left,top,right,bottom;}
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr w,out RECT rect);
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int flags);
  [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
  [DllImport("user32.dll")]static extern bool GetCursorPos(out Point pt);
  Timer timer;
  int generation,busy;
  readonly Queue<string> pending=new Queue<string>();
  public string Take(){lock(pending)return pending.Count==0?null:pending.Dequeue();}
  public void Stop(){
   lock(pending){generation++;if(timer!=null)timer.Dispose();timer=null;pending.Clear();}
  }
  public void Start(Rectangle area,Rectangle desktop){
   Stop();
   int token=generation;
   var detector=new Detector();
   var clock=Stopwatch.StartNew();
   timer=new Timer(delegate{
    if(Interlocked.Exchange(ref busy,1)!=0)return;
    try{
     foreach(string cls in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"}){
      IntPtr h=IntPtr.Zero;
      while((h=FindWindowEx(IntPtr.Zero,h,cls,null))!=IntPtr.Zero){
       RECT raw;
       if(!GetWindowRect(h,out raw))continue;
       var bar=Rectangle.Intersect(area,Rectangle.FromLTRB(raw.left,raw.top,raw.right,raw.bottom));
       if(Math.Min(bar.Width,bar.Height)<16||Math.Max(bar.Width,bar.Height)<160)continue;
       Point cursor;GetCursorPos(out cursor);
       using(var image=new Bitmap(bar.Width,bar.Height)){
        using(var g=Graphics.FromImage(image))g.CopyFromScreen(bar.Location,Point.Empty,bar.Size);
        RECT tray;
        var zone=GetWindowRect(FindWindowEx(h,IntPtr.Zero,"TrayNotifyWnd",null),out tray)
         ?Rectangle.FromLTRB(tray.left,tray.top,tray.right,tray.bottom):Rectangle.Empty;
        foreach(var hit in detector.Sample(image,bar,cursor,clock.ElapsedMilliseconds,zone)){
         var target=hit.Pos;
         if(GetAncestor(WindowFromPoint(target),2)!=h)continue;
         lock(pending)if(token==generation&&pending.Count<32)
          pending.Enqueue("blink:"+(target.X-desktop.X)+":"+(target.Y-desktop.Y)+(hit.Steady?":steady":""));
        }
       }
       return;
      }
     }
    }catch(Exception e){Trace.WriteLine(e.GetType().Name);}
    finally{Interlocked.Exchange(ref busy,0);}
   },null,0,160);
  }
  internal sealed class Detector {
   const int Step=6;
   internal struct Hit {public Point Pos;public bool Steady;}
   sealed class Cell {
    public int[] offsets,basis;
    public Point pos;
    public int count,warm,threshold;
    public long last,repeat;
    public bool away;
   }
   readonly List<Hit> hits=new List<Hit>();
   Cell[] cells;
   int[] pixels;
   Rectangle bounds,zone;
   [DllImport("ucrtbase.dll",CallingConvention=CallingConvention.Cdecl)]
   static extern int memcmp(IntPtr data,[In] int[] previous,UIntPtr bytes);
   long lastSample,recheck;
   Point lastCursor;
   int side;
   bool wide;
   int Index(int x,int y){return wide?y*bounds.Width+x:x*bounds.Width+y;}
   void Layout(Rectangle bar,Rectangle tray){
    bounds=bar;zone=tray;wide=bar.Width>bar.Height;recheck=0;
    side=Math.Min(bar.Width,bar.Height);
    int length=Math.Max(bar.Width,bar.Height);
    pixels=new int[bar.Width*bar.Height];
    cells=new Cell[length/Step];
    for(int i=0;i<cells.Length;i++){
     int mid=i*Step+Step/2;
     var pt=new Point(bar.X+(wide?mid:side/2),bar.Y+(wide?side/2:mid));
     // Prefer the shell's notification bounds. Some taskbars expose no child HWND.
     bool small=tray.IsEmpty?mid>=length*.78:tray.Contains(pt);
     int rows=small?Math.Min(24,side/2):6;
     var offsets=new int[3*rows];
     for(int j=0;j<rows;j++){
      int y=small?side/2-rows+2*j:side*(5+6*j)/40;
      for(int k=0;k<3;k++)offsets[3*j+k]=Index(mid+2*k-2,y);
     }
     cells[i]=new Cell{pos=pt,threshold=small?2:5,offsets=offsets,basis=new int[offsets.Length],last=-10000};
    }
   }
   static int Red(int c){return (c>>16)&255;}
   static int Tint(int c){return Red(c)-(c&255);}
   static bool Amber(int c){
    int g=(c>>8)&255;
    return Tint(c)>=24&&Red(c)-g>=9&&g>=(c&255)-6;
   }
   bool Lit(int mid){
    int margin=Math.Max(1,side/12);
    int edge=pixels[Index(mid,side-1)],top=pixels[Index(mid,margin)];
    return Tint(edge)>=70&&Red(edge)>=Red(top)+24&&Amber(edge)&&Amber(top)&&Amber(pixels[Index(mid,side-1-margin)]);
   }
   // Collapse adjacent changed cells, keeping separated icons independent.
   void Collect(int start,int end,bool steady,long now){
    if(start<0||end-start>(steady?24:25)||steady&&end-start<4)return;
    if(steady){
     for(int j=start;j<end;j++)if(cells[j].repeat>now){
      recheck=Math.Min(recheck,cells[j].repeat);return;
     }
     recheck=Math.Min(recheck,now+2000);
    }
    int pos=(start+end)*Step/2;
    hits.Add(new Hit{Pos=new Point(bounds.X+(wide?pos:side/2),bounds.Y+(wide?side/2:pos)),Steady=steady});
    for(int j=start;j<end;j++){
     if(steady)cells[j].repeat=now+2000;
     else cells[j].count=0;
    }
   }
   public List<Hit> Sample(Bitmap image,Rectangle bar,Point cursor,long now,Rectangle tray=default(Rectangle)){
    hits.Clear();
    if(bounds!=bar||tray!=zone||cells==null)Layout(bar,tray);
    var vicinity=bar;vicinity.Inflate(40,40);
    if(!vicinity.Contains(cursor))cursor=new Point(int.MinValue/2,int.MinValue/2);
    bool gap=now-lastSample>650;lastSample=now;
    var map=image.LockBits(new Rectangle(Point.Empty,bar.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,
     System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    try{
     if(map.Stride==bar.Width*4){
      // An unchanged taskbar needs no rescan until a timed transition is due.
      if(!gap&&now<recheck&&cursor==lastCursor&&memcmp(map.Scan0,pixels,(UIntPtr)(pixels.Length*4))==0)return hits;
      Marshal.Copy(map.Scan0,pixels,0,pixels.Length);
     }
     else for(int y=0;y<bar.Height;y++)Marshal.Copy(IntPtr.Add(map.Scan0,y*map.Stride),pixels,y*bar.Width,bar.Width);
    }finally{image.UnlockBits(map);}
    lastCursor=cursor;recheck=long.MaxValue;
    int flashing=-1,lit=-1,changed=0;
    for(int i=0;i<cells.Length;i++){
     var c=cells[i];
     bool near=Math.Abs(c.pos.X-cursor.X)<40&&Math.Abs(c.pos.Y-cursor.Y)<40;
     bool reset=gap||near||c.last<0||((c.away||c.count>0)&&now-c.last>1600);
     if(reset){c.count=c.warm=0;c.away=false;c.last=near?-10000:now;}
     int different=0,warm=0;
     for(int j=0;j<c.offsets.Length;j++){
      int color=pixels[c.offsets[j]];
      if(reset){c.basis[j]=color;continue;}
      int b=c.basis[j];
      if(color==b)continue;
      if(Amber(color)&&Tint(color)-Tint(b)>=20)warm++;
      if(Math.Abs(Red(color)-Red(b))>=23||Math.Abs((color&255)-(b&255))>=23||
       Math.Abs(((color>>8)&255)-((b>>8)&255))>=23)different++;
     }
     bool away=different>=c.threshold;
     if(away)changed++;
     if(!c.away&&away||c.away&&different<=(c.threshold==2?0:1)){
      c.away=!c.away;c.last=now;c.count++;
     }
     c.warm=!near&&(warm>=c.offsets.Length*4/9||Lit(i*Step+Step/2))?c.warm+1:0;
     if(c.warm==1)recheck=now;
     if(c.away||c.count>0)recheck=Math.Min(recheck,c.last+1601);
     if(c.count>=3){if(flashing<0)flashing=i;}
     else if(flashing>=0){Collect(flashing,i,false,now);flashing=-1;}
     if(c.warm>=2){if(lit<0)lit=i;}
     else if(lit>=0){Collect(lit,i,true,now);lit=-1;}
    }
    Collect(flashing,cells.Length,false,now);
    Collect(lit,cells.Length,true,now);
    if(changed>Math.Max(27,cells.Length/4)){cells=null;hits.Clear();}
    return hits;
   }
  }
 }

 // Read geometry on a background MTA. Never select, move or open a shell item.
 sealed class ShellSpots {
  delegate bool EnumProc(IntPtr w,IntPtr l);
  [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc fn,IntPtr l);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
  [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int flags);
  [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point pt);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,System.Text.StringBuilder name,int length);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindowEx(IntPtr root,IntPtr after,string cls,string text);
  [DllImport("oleacc.dll")]static extern int AccessibleObjectFromWindow(IntPtr hwnd,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IAccessible obj);
  [StructLayout(LayoutKind.Sequential)]struct RECT {public int left,top,right,bottom;}
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr win,out RECT b);
  [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,EnumProc fn,IntPtr l);
  static int scanning;
  readonly Rectangle area;
  readonly List<Rectangle> spots=new List<Rectangle>();
  readonly Stopwatch elapsed=Stopwatch.StartNew();
  public readonly bool Idle;
  public volatile bool Done;
  public bool Ready { get {return Done||elapsed.ElapsedMilliseconds>1100;} }
  public ShellSpots(Rectangle area,bool idle){
   this.area=area;Idle=idle;
   if(Interlocked.CompareExchange(ref scanning,1,0)!=0){Done=true;return;}
   ThreadPool.QueueUserWorkItem(delegate{
    try{Find();}catch(Exception e){Trace.WriteLine(e.GetType().Name);}
    finally{Done=true;Interlocked.Exchange(ref scanning,0);}
   });
  }
  public string Pack(Rectangle desktop){
   if(!Done||spots.Count==0)return "-";
   var items=new List<string>();
   foreach(Rectangle r in spots)items.Add((r.X-desktop.X)+","+(r.Y-desktop.Y)+","+r.Width+","+r.Height);
   return string.Join(";",items);
  }
  static string ClassName(IntPtr w){
   var s=new System.Text.StringBuilder(128);GetClassName(w,s,128);return s.ToString();
  }
  static bool Visible(IntPtr root,int x,int y){
   return GetAncestor(WindowFromPoint(new Point(x,y)),2)==root;
  }
  void Add(IntPtr root,Rectangle r){
   if(r.Width<28||r.Height<28||!area.Contains(r))return;
   if(!Visible(root,r.Left+r.Width/2,r.Top+r.Height/2))return;
   foreach(int x in new[]{r.Left+2,r.Right-2})
    foreach(int y in new[]{r.Top+2,r.Bottom-2})if(!Visible(root,x,y))return;
   spots.Add(r);
  }
  void Desktop(IntPtr root,IntPtr view){
   IntPtr list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
   if(list==IntPtr.Zero||!IsWindowVisible(list))return;
   IAccessible obj;Guid iid=typeof(IAccessible).GUID;
   if(AccessibleObjectFromWindow(list,0xfffffffc,ref iid,out obj)!=0||obj==null)return;
   try{
    int size=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\Shell\Bags\1\Desktop","IconSize",48) as int? ?? 48;
    int count=Math.Min(obj.accChildCount,400);
    for(int i=1;i<=count&&spots.Count<48&&!Ready;i++){
     int x,y,w,h;
     try{obj.accLocation(out x,out y,out w,out h,i);}catch(COMException){continue;}catch(ArgumentException){continue;}
     if(w<28||w>512||h<28||h>600)continue;
     int side=Math.Min(size,Math.Min(w,h));
     Add(root,new Rectangle(x+(w-side)/2,y+2,side,side));
    }
   }finally{Marshal.ReleaseComObject(obj);}
  }
  void Explorer(IntPtr root){
   IntPtr view=IntPtr.Zero;
   EnumChildWindows(root,(child,l)=>{
    if(ClassName(child)=="SHELLDLL_DefView"&&IsWindowVisible(child)){view=child;return false;}
    return true;
   },IntPtr.Zero);
   RECT rect;if(view==IntPtr.Zero||!GetWindowRect(view,out rect))return;
   bool visible=false;
   for(int i=1;i<10&&!visible;i+=2)for(int j=1;j<10&&!visible;j+=2)
    visible=Visible(root,rect.left+(rect.right-rect.left)*i/10,rect.top+(rect.bottom-rect.top)*j/10);
   if(!visible)return;
   var win=AutomationElement.FromHandle(view);
   var list=win.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ClassNameProperty,"UIItemsView"));
   if(list==null)return;
   var walker=TreeWalker.RawViewWalker;
   var bounds=list.Current.BoundingRectangle;
   int count=0;
   for(var item=walker.GetFirstChild(list);item!=null&&count<32&&!Ready&&spots.Count<16;item=walker.GetNextSibling(item)){
    if(item.Current.ControlType!=ControlType.ListItem)continue;
    count++;
    var image=item.FindFirst(TreeScope.Children,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Image));
    if(image==null)continue;
    var box=image.Current.BoundingRectangle;
    if(box.Width<28||box.Height<28)break;
    if(box.IsEmpty||!bounds.Contains(box)||image.Current.IsOffscreen)continue;
    int side=(int)Math.Min(box.Width,box.Height);
    Add(root,new Rectangle((int)box.X,(int)box.Y,side,side));
   }
  }
  void Find(){
   var explorer=new List<IntPtr>();var desktop=new List<IntPtr>();
   EnumWindows((w,l)=>{
    if(IsWindowVisible(w)&&!IsIconic(w)){
     string name=ClassName(w);
     if(name=="CabinetWClass"||name=="ExploreWClass")explorer.Add(w);
     if(name=="WorkerW"||name=="Progman")desktop.Add(w);
    }
    return true;
   },IntPtr.Zero);
   foreach(IntPtr w in desktop){
    IntPtr view=FindWindowEx(w,IntPtr.Zero,"SHELLDLL_DefView",null);
    if(view!=IntPtr.Zero)try{Desktop(w,view);}catch(Exception e){Trace.WriteLine(e.GetType().Name);}
   }
   foreach(IntPtr w in explorer){
    if(Ready||spots.Count>=16)break;
    try{Explorer(w);}catch(Exception e){Trace.WriteLine(e.GetType().Name);}
   }
  }
 }
}

namespace CatCursorDesktop {
 // Top-level windows arrive in Z order. Subtract every higher window from
 // each potential foothold, including the space occupied by the cat's head.
 sealed class WindowLedges {
  [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
  internal sealed class WindowInfo {
   internal long id;
   internal Rectangle bounds;
   internal bool expanded;
  }
  internal sealed class Changes {
   List<WindowInfo> prior;
   long lastFocus;
   internal WindowInfo Observe(List<WindowInfo> now,long focus,bool dragging,Rectangle area){
    var before=prior;long oldFocus=lastFocus;
    prior=now;lastFocus=focus;
    if(before==null||dragging)return null;
    foreach(var item in now){
     if(!item.bounds.IntersectsWith(area))continue;
     // Only consider the foremost normal window. Moving that window,
     // resizing it, or leaving full screen does not create a new event.
     if(item.expanded||MediaGuard.Covers(item.bounds,area))return null;
     var old=before.Find(w=>w.id==item.id);
     if(old==null)return item;
     if(old.expanded||!old.bounds.Equals(item.bounds)||focus!=item.id||oldFocus==focus)return null;
     return item;
    }
    return null;
   }
  }
  string popup;
  public string TakePopup(){return Interlocked.Exchange(ref popup,null);}
  delegate bool EnumProc(IntPtr w,IntPtr l);
  [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc fn,IntPtr l);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr hwnd,int index);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]static extern int DwmRect(IntPtr w,int field,out RECT r,int size);
  [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]static extern int DwmInt(IntPtr w,int field,out int n,int size);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr w,System.Text.StringBuilder name,int length);
  [StructLayout(LayoutKind.Sequential)]struct RECT {public int left,top,right,bottom;}
  volatile string data="-";
  public volatile int WatchY;
  public string Data {get{return data;}}
  Timer timer;
  int generation,busy;
  public void Start(Rectangle area,Rectangle desktop,double scale,bool detectLines=false){
   Stop();int token=generation,cycle=0;string lines="-";
   var changes=new Changes();
   timer=new Timer(delegate{
    if(Interlocked.Exchange(ref busy,1)!=0)return;
    try{
     var windows=detectLines?new List<WindowInfo>():null;
     string next=Scan(area,desktop,scale,windows);if(detectLines){
      var opened=changes.Observe(windows,GetForegroundWindow().ToInt64(),
       GetAsyncKeyState(1)<0||GetAsyncKeyState(2)<0,area);
      if(opened!=null&&token==Volatile.Read(ref generation)){
       var b=opened.bounds;
       popup="popup:"+opened.id+":"+(b.Left-desktop.Left)+":"+(b.Top-desktop.Top)+":"+(b.Right-desktop.Left)+":"+(b.Bottom-desktop.Top);
      }
      int watch=WatchY;
      try{
       if(cycle++%6==0)lines=ScreenLines(area,desktop,scale);
       if(watch>0&&watch+desktop.Top>=area.Top+4&&watch+desktop.Top<area.Bottom-4){
        // Check just the eight rows around the paws between desktop scans.
        var band=new Rectangle(area.Left,watch+desktop.Top-4,area.Width,8);
        string sample=ScreenLines(band,desktop,scale,true);
        var keep=new List<string>();
        if(lines!="-")foreach(string item in lines.Split(';')){
         int y=int.Parse(item.Substring(item.LastIndexOf(',')+1));
         if(Math.Abs(y-watch)>3)keep.Add(item);
        }
        if(sample!="-")keep.Add(sample);
        lines=keep.Count==0?"-":string.Join(";",keep);
       }
      }catch(Exception ex){Trace.WriteLine(ex.GetType().Name);}
     }
     if(token==Volatile.Read(ref generation))data=lines=="-"?next:next=="-"?lines:next+";"+lines;}
    catch(Exception e){Trace.WriteLine(e.GetType().Name);}
    finally{Interlocked.Exchange(ref busy,0);}
   },null,0,350);
  }
  public void Stop(){
   Interlocked.Increment(ref generation);
   if(timer!=null){timer.Dispose();timer=null;}data="-";WatchY=0;popup=null;
  }
  static string ScreenLines(Rectangle area,Rectangle desktop,double scale,bool band=false){
   using(var image=new Bitmap(area.Width,area.Height,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
    using(var g=Graphics.FromImage(image))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
    return Lines(image,area.X-desktop.X,area.Y-desktop.Y,scale,band);
   }
  }
  // Sample every third column but every row, including one-pixel separators.
  internal static string Lines(Bitmap image,int ox,int oy,double scale,bool band=false){
   int w=image.Width,h=image.Height,pad=(int)(48*scale),minimum=Math.Max(168,(int)(180*scale));
   var map=image.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
   var found=new List<Rectangle>();
   try{
    int[] prev=new int[w],row=new int[w];
    int first=band?1:Math.Max(1,(int)(108*scale));
    if(first>=h)return "-";
    Marshal.Copy(IntPtr.Add(map.Scan0,(first-1)*map.Stride),prev,0,w);
    for(int y=first;y<(band?h:h-16);y++){
     Marshal.Copy(IntPtr.Add(map.Scan0,y*map.Stride),row,0,w);
     int start=0,sign=0;
     for(int x=0;x<w+3;x+=3){
      int d=0;
      if(x<w){
       int a=row[x],b=prev[x];
       d=((a>>16)&255)-((b>>16)&255)+2*(((a>>8)&255)-((b>>8)&255))+(a&255)-(b&255);
      }
      int edge=Math.Abs(d)>=52?Math.Sign(d):0;
      if(edge==sign)continue;
      if(sign!=0&&x-start>=minimum&&!found.Exists(r=>y-r.Y<7&&start<r.Right&&x>r.X))
       found.Add(new Rectangle(start,y,Math.Min(w,x)-start,1));
      start=x;sign=edge;
     }
     var tmp=row;row=prev;prev=tmp;
    }
   }finally{image.UnlockBits(map);}
   var result=new List<string>();
   for(int i=0;i<Math.Min(32,found.Count);i++){
    Rectangle r=found[i*found.Count/Math.Min(32,found.Count)];
    result.Add("-"+(1+(oy+r.Y)*(long)w+r.X)+","+(ox+r.Left+pad)+","+(ox+r.Right-pad)+","+(oy+r.Y));
   }
   return result.Count==0?"-":string.Join(";",result);
  }
  internal static List<Rectangle> VisibleParts(Rectangle strip,List<Rectangle> above){
   var parts=new List<Rectangle>{strip};
   foreach(Rectangle cover in above){
    for(int i=parts.Count-1;i>=0;i--){
     Rectangle r=parts[i];if(!r.IntersectsWith(cover))continue;
     parts.RemoveAt(i);
     if(cover.Left>r.Left)parts.Add(Rectangle.FromLTRB(r.Left,r.Top,cover.Left,r.Bottom));
     if(cover.Right<r.Right)parts.Add(Rectangle.FromLTRB(cover.Right,r.Top,r.Right,r.Bottom));
    }
   }
   return parts;
  }
  internal static string Scan(Rectangle area,Rectangle desktop,double scale,List<WindowInfo> windows=null){
   var above=new List<Rectangle>();var edges=new List<string>();
   int margin=(int)Math.Ceiling(48*scale)+3,height=(int)Math.Ceiling(105*scale);
   uint own;using(var proc=Process.GetCurrentProcess())own=(uint)proc.Id;
   EnumWindows((win,l)=>{
    uint pid;GetWindowThreadProcessId(win,out pid);
    if(pid==own||!IsWindowVisible(win)||IsIconic(win))return true;
    RECT bounds;int hidden;
    if(DwmInt(win,14,out hidden,4)==0&&hidden!=0)return true;
    if(DwmRect(win,9,out bounds,16)!=0)return true;
    var r=Rectangle.FromLTRB(bounds.left,bounds.top,bounds.right,bounds.bottom);
    if(r.Width<2||r.Height<2)return true;
    var name=new System.Text.StringBuilder(100);GetClassName(win,name,100);
    if(name.ToString()=="WorkerW"||name.ToString()=="Progman")return true;
    int style=GetWindowLongW(win,-16),ex=GetWindowLongW(win,-20);
    if(windows!=null&&(ex&0x080000a0)==0&&r.Width>=100&&r.Height>=70&&
       name.ToString()!="Shell_TrayWnd"&&name.ToString()!="Shell_SecondaryTrayWnd"){
     windows.Add(new WindowInfo{id=win.ToInt64(),bounds=r,expanded=IsZoomed(win)});
    }
    if(!r.IntersectsWith(area))return true;
    if(!IsZoomed(win)&&(style&0x00c40000)!=0&&(ex&0x080000a0)==0&&r.Height>=80&&r.Top>=area.Top+height&&r.Top<area.Bottom-20){
     var strip=Rectangle.FromLTRB(Math.Max(area.Left,r.Left),r.Top-height,Math.Min(area.Right,r.Right),r.Top+3);
     foreach(var part in VisibleParts(strip,above)){
      if(part.Width<2*margin+65*scale)continue;
      edges.Add(win.ToInt64()+","+(part.Left+margin-desktop.X)+","+(part.Right-margin-desktop.X)+","+(r.Top-desktop.Y));
     }
    }
    above.Add(r);return edges.Count<16&&above.Count<128;
   },IntPtr.Zero);
   return edges.Count==0?"-":string.Join(";",edges);
  }
 }
}
