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
  string pending;
  public string Take(){return Interlocked.Exchange(ref pending,null);}
  public void Stop(){
   lock(this){generation++;if(timer!=null)timer.Dispose();timer=null;pending=null;}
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
        var target=detector.Sample(image,bar,cursor,clock.ElapsedMilliseconds);
        if(target.HasValue&&GetAncestor(WindowFromPoint(target.Value),2)==h){
         lock(this)if(token==generation)pending="blink:"+(target.Value.X-desktop.X)+":"+(target.Value.Y-desktop.Y);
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
   sealed class Cell {
    public Color[] basis=new Color[18];
    public int count,warm;
    public long last;
    public bool away;
   }
   Cell[] cells;
   Rectangle bounds;
   long quiet,lastSample;
   static bool Amber(Color c){
    return c.R-c.B>=24&&c.R-c.G>=9&&c.G>=c.B-6;
   }
   // A lit task button can already be present when monitoring begins.
   // Require amber padding and an accent stripe, not just an orange icon.
   static bool Lit(Bitmap image,bool wide,int mid,int side){
    int a=Math.Max(1,side/12),b=side-1;
    var top=image.GetPixel(wide?mid:a,wide?a:mid);
    var edge=image.GetPixel(wide?mid:b,wide?b:mid);
    var fill=image.GetPixel(wide?mid:side-1-a,wide?side-1-a:mid);
    return Amber(top)&&Amber(fill)&&Amber(edge)&&edge.R>=top.R+24&&edge.R-edge.B>=70;
   }
   public Point? Sample(Bitmap image,Rectangle bar,Point cursor,long now){
    if(now<quiet)return null;
    bool wide=bar.Width>bar.Height;
    int length=wide?bar.Width:bar.Height,side=wide?bar.Height:bar.Width;
    const int step=9;
    if(bounds!=bar||now-lastSample>650){cells=null;bounds=bar;}
    lastSample=now;
    if(cells==null)cells=new Cell[length/step];
    int first=-1,last=-1,changed=0,amberStart=-1,amberEnd=-1,run=0;
    for(int i=0;i<cells.Length;i++){
     int mid=i*step+4;
     var point=new Point(bar.X+(wide?mid:side/2),bar.Y+(wide?side/2:mid));
     if(Math.Abs(point.X-cursor.X)<40&&Math.Abs(point.Y-cursor.Y)<40){cells[i]=null;run=0;continue;}
     var c=cells[i];
     bool reset=c==null||now-c.last>1600;
     if(reset)c=cells[i]=new Cell{last=now};
     int different=0,warm=0;
     for(int j=0;j<18;j++){
      int x=mid+3*(j%3-1),y=side*(5+6*(j/3))/40;
      var color=image.GetPixel(wide?x:y,wide?y:x);
      if(reset)c.basis[j]=color;
      var b=c.basis[j];
      // Look for a new warm background, including translucent amber on
      // dark themes. An unchanged orange logo contributes no votes.
      if(color.R-color.B>=24&&color.R-color.G>=9&&color.G>=color.B-6&&
         color.R-color.B-(b.R-b.B)>=20)warm++;
      if(Math.Max(Math.Abs(color.R-b.R),Math.Max(Math.Abs(color.G-b.G),Math.Abs(color.B-b.B)))>=23)different++;
     }
     if(different>=5)changed++;
     c.warm=warm>=8||Lit(image,wide,mid,side)?c.warm+1:0;
     run=c.warm>=2?run+1:0;
     if(run>=3&&run>amberEnd-amberStart+1){amberStart=i-run+1;amberEnd=i;}
     if((!c.away&&different>=5)||(c.away&&different<=1)){
      c.away=!c.away;c.last=now;c.count++;
     }
     if(c.count>=3){if(first<0)first=i;last=i;}
    }
    // Ignore theme changes, desktop transitions and distant simultaneous changes.
    if(first<0&&amberEnd-amberStart>=2){first=amberStart;last=amberEnd;}
    if(changed>18||last-first>16){cells=null;return null;}
    if(first<0)return null;
    int pos=(first+last+1)*step/2;
    quiet=now+60000;cells=null;
    return new Point(bar.X+(wide?pos:side/2),bar.Y+(wide?side/2:pos));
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
