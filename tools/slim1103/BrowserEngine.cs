using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace CatCursorDesktop {
 sealed class WebEngine : IDisposable {
  readonly Form host=new Form {ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None};
  CoreWebView2Controller controller;
  CoreWebView2 core;
  CoreWebView2Environment environment;
  CoreWebView2SharedBuffer shared;
  bool ready,dead,disposed,reset=true;
  readonly StringBuilder samples=new StringBuilder();
  string events="";
  int sequence,firstValid,activeMode,inflight;
  double wheelX,wheelY;
  readonly Point[] cursors=new Point[128];
  readonly object frameLock=new object();
  sealed class Frame {
   public byte[] data,ball;
   public int id,size,x,y,bx,by,fx;
   public bool hasBall;
   public string state;
  }
  Frame latest=new Frame(),older=new Frame(),spare=new Frame();
  bool available,queued;
  public bool Smooth;
  public CatOverlayForm BallWindow;
  public CatSurface BallSurface;
  public Action<string,int> Sound;
  public bool Started {get;private set;}
  public string State {get;private set;}
  public int Count {get;private set;}
  long lastRead=Stopwatch.GetTimestamp();
  public bool Failed {get{return dead||(Stopwatch.GetTimestamp()-lastRead)/(double)Stopwatch.Frequency>(Started?2:15);}}
  public WebEngine(string root){
   if(SynchronizationContext.Current==null)SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
   Start(root);
  }
  void Fail(string reason){
   if(disposed)return;
   dead=true;Trace.WriteLine(reason);Bundle1103.Log(reason);
  }
  async void Start(string root){
   try{
    CoreWebView2Environment.SetLoaderDllFolderPath(root);
    var options=new CoreWebView2EnvironmentOptions();
    options.AdditionalBrowserArguments="--disable-background-networking --disable-background-timer-throttling --disable-renderer-backgrounding --disable-backgrounding-occluded-windows";
    environment=await CoreWebView2Environment.CreateAsync(null,Bundle1103.Profile,options);
    if(disposed)return;
    controller=await environment.CreateCoreWebView2ControllerAsync(host.Handle);
    if(disposed){controller.Close();return;}
    controller.Bounds=new Rectangle(0,0,2,2);controller.IsVisible=true;
    core=controller.CoreWebView2;
    core.Settings.AreDevToolsEnabled=false;
    core.Settings.AreDefaultContextMenusEnabled=false;
    core.Settings.AreHostObjectsAllowed=false;
    core.Settings.AreDefaultScriptDialogsEnabled=false;
    core.NavigationStarting+=(s,e)=>{if(e.Uri!="about:blank"&&!e.Uri.StartsWith("data:text/html"))e.Cancel=true;};
    core.NewWindowRequested+=(s,e)=>e.Handled=true;
    core.ProcessFailed+=(s,e)=>Fail("renderer "+e.ProcessFailedKind);
    core.WebMessageReceived+=Message;
    shared=environment.CreateSharedBuffer(3145728UL);
    core.NavigateToString(File.ReadAllText(Path.Combine(root,"engine.html")));
   }catch(Exception e){Fail(e.ToString());}
  }
  void Message(object sender,CoreWebView2WebMessageReceivedEventArgs args){
   if(disposed||dead)return;
   try{
    string line=args.TryGetWebMessageAsString();
    if(line=="init"){core.PostSharedBufferToScript(shared,CoreWebView2SharedBufferAccess.ReadWrite,"{}");return;}
    if(line=="ready"){ready=true;lastRead=Stopwatch.GetTimestamp();return;}
    if(line.StartsWith("error ")){Fail(line);return;}
    string[] v=line.Split(' ');
    if(v[0]=="sound"){
     int count=int.Parse(v[2]);if(count<2||count>524288)throw new InvalidDataException();
     var pcm=new short[count];
     Marshal.Copy(shared.Buffer,pcm,0,count);
     CatSound.Install(v[1],pcm);core.PostWebMessageAsString("ack");return;
    }
    int id=int.Parse(v[0]),n=int.Parse(v[1]);
    if(n<100||n>400||id<1)throw new InvalidDataException();
    inflight--;lastRead=Stopwatch.GetTimestamp();
    if(id<firstValid)return;
    var ptr=shared.Buffer+(id%3)*1048576;
    if(spare.data==null||spare.data.Length!=n*n*4)spare.data=new byte[n*n*4];
    Marshal.Copy(ptr,spare.data,0,spare.data.Length);
    spare.id=id;spare.size=n;spare.x=int.Parse(v[2]);spare.y=int.Parse(v[3]);spare.state=v[4];
    spare.fx=int.Parse(v[5]);spare.hasBall=v[6]=="1";
    if(spare.hasBall){
     if(spare.ball==null)spare.ball=new byte[262144];
     Marshal.Copy(ptr+655360,spare.ball,0,spare.ball.Length);
     spare.bx=int.Parse(v[7]);spare.by=int.Parse(v[8]);
    }
    if(queued)latest.fx|=older.fx&111;
    var tmp=older;older=latest;latest=spare;spare=tmp;
    queued=available;available=true;
   }catch(Exception e){Fail(e.ToString());}
  }
  public void Invalidate(){
   firstValid=sequence+1;lastRead=Stopwatch.GetTimestamp();
   samples.Clear();reset=true;events="";wheelX=wheelY=0;available=queued=false;
  }
  public void Event(string name){if(events.Length<512)events+=" "+name;}
  public void Wheel(int x,int y){wheelX+=x;wheelY+=y;}
  public void Sample(int x,int y,int time){
   if(samples.Length>8000)samples.Clear();
   if(samples.Length>0)samples.Append(';');
   samples.Append(x).Append(',').Append(y).Append(',').Append(time);
  }
  public void Send(double time,int mode,Point point,double catX,double catY,Rectangle bounds,double scale,bool orange,int play=0,Rectangle area=default(Rectangle),string spots="-"){
   if(!ready||dead||inflight>=3)return;
   string msg=String.Format(CultureInfo.InvariantCulture,"{0} {1:F3} {2} {3} {4} {5:F2} {6:F2} {7} {8} {9} {10} {11} {12} {13} {14} {15} {16} {17} {18} {19} {20} {21}",
    ++sequence,time*1000+1000,mode,point.X-bounds.X,point.Y-bounds.Y,catX-bounds.X,catY-bounds.Y,bounds.Width,bounds.Height,scale,orange?1:0,wheelX,wheelY,reset?1:0,play,area.X-bounds.X,area.Y-bounds.Y,area.Width,area.Height,Environment.TickCount,spots,samples.Length==0?"-":samples.ToString())+events;
   activeMode=mode;cursors[sequence%128]=point;
   reset=false;events="";wheelX=wheelY=0;samples.Clear();inflight++;
   try{core.PostWebMessageAsString(msg);}catch(Exception e){Fail(e.Message);}
  }
  public int LineY{get;private set;}
  /*PRESENT*/
  public void Dispose(){
   disposed=true;
   if(core!=null)core.WebMessageReceived-=Message;
   if(controller!=null)controller.Close();
   if(shared!=null)shared.Dispose();
   host.Dispose();
  }
 }
}
