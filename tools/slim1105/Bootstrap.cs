using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Reflection;
using System.IO.Compression;
using System.Security.Cryptography;

namespace CatCursorDesktop {
 internal static class Bundle1105 {
  [DllImport("cabinet.dll")]static extern bool CreateDecompressor(int algorithm,IntPtr allocator,out IntPtr ctx);
  [DllImport("cabinet.dll")]static extern bool Decompress(IntPtr ctx,byte[] input,IntPtr len,byte[] output,IntPtr cap,out IntPtr written);
  [DllImport("cabinet.dll")]static extern bool CloseDecompressor(IntPtr ctx);
  static Stream Unpack(ZipArchive zip,string name){
   var entry=zip.GetEntry(name);
   if(entry!=null)return entry.Open();
   entry=zip.GetEntry(name+".lzms");
   using(var reader=new BinaryReader(entry.Open())){
    int size=reader.ReadInt32();
    if(size<1||size>100000000)throw new InvalidDataException();
    var input=reader.ReadBytes((int)entry.Length-4);
    var output=new byte[size];
    IntPtr ctx,n;
    if(!CreateDecompressor(5,IntPtr.Zero,out ctx))throw new IOException();
    try{
     if(!Decompress(ctx,input,(IntPtr)input.Length,output,(IntPtr)size,out n)||n.ToInt32()!=size)throw new InvalidDataException(name);
    }finally{CloseDecompressor(ctx);}
    return new MemoryStream(output,false);
   }
  }
  /*PREPARE*/
  public static string Profile;
  static bool testing;
  public static void Log(string message){if(testing)Console.WriteLine(message);}
  [STAThread] static void Main(string[] args){
   if(args.Length>0&&args[0]=="--cursor-guard"){CursorWatch.Run(args);return;}
   testing=args.Length>0&&args[0]=="--verify-package";
   try{
    Prepare(testing);
    Profile=testing?Path.Combine(Root,"Profile"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CatCursorDesktop","Browser1105");
    AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>new AssemblyName(e.Name).Name=="Microsoft.Web.WebView2.Core"?Assembly.LoadFrom(Path.Combine(Root,"Microsoft.Web.WebView2.Core.dll")):null;
    if(testing)Test();else Program.Main(args);
   }catch(Exception e){
    Environment.ExitCode=2;
    if(testing)Log(e.ToString());else if(Array.IndexOf(args,"--update-trial")<0)MessageBox.Show("启动失败。\n"+e.Message,"Cat Cursor v1.10.5");
   }finally{
    if(testing&&Root!=null){
     for(int i=0;i<15;i++)try{Directory.Delete(Root,true);break;}catch(IOException){Thread.Sleep(150);}catch(UnauthorizedAccessException){Thread.Sleep(150);}
    }
   }
  }
  [DllImport("winmm.dll")]static extern uint timeBeginPeriod(uint n);
  [DllImport("winmm.dll")]static extern uint timeEndPeriod(uint n);
  [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr hwnd,int index);
  static void CheckRoam(WebEngine engine,CatSurface surface,CatOverlayForm form,Rectangle rect){
   var changes=new WindowLedges.Changes();
   var one=new WindowLedges.WindowInfo{id=1,bounds=new Rectangle(50,60,650,510)};
   var two=new WindowLedges.WindowInfo{id=2,bounds=new Rectangle(280,160,770,400)};
   var moved=new WindowLedges.WindowInfo{id=2,bounds=new Rectangle(140,90,770,400)};
   var big=new WindowLedges.WindowInfo{id=3,bounds=rect,expanded=true};
   var all=new WindowLedges.WindowInfo{id=4,bounds=rect};
   Func<long,WindowLedges.WindowInfo[],WindowLedges.WindowInfo> observe=(focus,list)=>
    changes.Observe(new System.Collections.Generic.List<WindowLedges.WindowInfo>(list),focus,false,rect);
   if(observe(1,new[]{one})!=null||observe(2,new[]{two,one})!=two||
      observe(2,new[]{moved,one})!=null||observe(1,new[]{one,moved})!=one||
      observe(2,new[]{two,one})!=null||observe(3,new[]{big,two,one})!=null||
      observe(4,new[]{all,big,two,one})!=null)throw new Exception("popup classification");
   Log("Popup, focus switch, motion and full screen exclusions OK");
   using(var bar=new Bitmap(900,48)){
    var detector=new TaskbarBlink.Detector();
    for(int i=0;i<8;i++){
     using(var g=Graphics.FromImage(bar)){
      g.Clear(Color.DimGray);
      if(i%2==1)g.FillRectangle(Brushes.Orange,420,9,24,28);
     }
     var target=detector.Sample(bar,new Rectangle(100,672,900,48),Point.Empty,i*420);
     if(i%3==0&&i>0?(target.Count!=1||Math.Abs(target[0].Pos.X-532)>6||target[0].Pos.Y!=696):target.Count!=0)
      throw new Exception("blink detector "+i);
    }
    Log("Synthetic taskbar flash location and transitions OK");
    foreach(bool tray in new[]{true,false}){
     detector=new TaskbarBlink.Detector();
     for(int i=0;i<5;i++){
      using(var g=Graphics.FromImage(bar)){
       g.Clear(Color.FromArgb(42,42,42));
       g.FillRectangle(Brushes.Orange,300,4,43,40);
       if(tray&&i%2==1)g.FillRectangle(Brushes.White,810,13,20,22);
       if(!tray&&i>0)using(var brush=new SolidBrush(Color.FromArgb(89,65,46)))g.FillRectangle(brush,130,3,48,42);
      }
      var p=detector.Sample(bar,new Rectangle(0,672,900,48),Point.Empty,160*i);
      if(i==(tray?3:2)?(p.Count!=1||p[0].Steady==tray||Math.Abs(p[0].Pos.X-(tray?820:154))>7):p.Count!=0)
       throw new Exception("tray or steady amber "+i);
     }
    }
    Log("Visible tray flash, static logo and new amber background OK");
    detector=new TaskbarBlink.Detector();
    using(var g=Graphics.FromImage(bar))
    using(var bg=new SolidBrush(Color.FromArgb(155,83,26)))
    using(var stripe=new SolidBrush(Color.FromArgb(255,114,0))){
     g.Clear(Color.FromArgb(32,32,32));g.FillRectangle(bg,297,0,36,48);
     g.FillRectangle(Brushes.Green,306,13,18,20);g.FillRectangle(stripe,297,45,36,3);
    }
    for(int i=0;i<5;i++){
     using(var g=Graphics.FromImage(bar)){
      var brush=i%2==1?Brushes.White:Brushes.Black;
      g.FillRectangle(brush,803,16,4,4);
      g.FillRectangle(brush,826,16,4,4);
     }
     var hits=detector.Sample(bar,new Rectangle(0,672,900,48),Point.Empty,160*i);
     if(i==1?(hits.Count!=1||!hits[0].Steady):i==3?(hits.Count!=2||hits[0].Steady||hits[1].Steady||
      Math.Abs(hits[0].Pos.X-805)>4||Math.Abs(hits[1].Pos.X-828)>4):hits.Count!=0)
      throw new Exception("steady amber with adjacent tray flashes "+i);
    }
    Log("Persistent amber and two independent 4x4 tray flashes OK");
   }
   form.Draggable(true);
   if((GetWindowLongW(form.Handle,-20)&32)!=0)throw new Exception("cat click through");
   form.Draggable(false);
   if((GetWindowLongW(form.Handle,-20)&32)==0)throw new Exception("click through not restored");
   using(var bmp=new Bitmap(700,400)){
    using(var g=Graphics.FromImage(bmp)){g.Clear(Color.White);g.DrawLine(Pens.Black,20,180,505,180);g.DrawLine(Pens.Black,0,290,50,290);}
    string lines=WindowLedges.Lines(bmp,30,10,1);
    if(!lines.EndsWith(",190")||lines.Contains(";"))throw new Exception("screen lines "+lines);
   }
   engine.Invalidate();
   var sw=Stopwatch.StartNew();
   using(var band=new Bitmap(700,8)){
    using(var g=Graphics.FromImage(band)){g.Clear(Color.White);g.DrawLine(Pens.Black,20,4,505,4);}
    if(!WindowLedges.Lines(band,0,296,1,true).EndsWith(",300"))throw new Exception("support check");
    using(var g=Graphics.FromImage(band))g.Clear(Color.White);
    if(WindowLedges.Lines(band,0,296,1,true)!="-")throw new Exception("stale support");
    Log("Horizontal support strip appearance and removal OK");
   }
   bool bite=false,fall=false,drag=false,roll=false;
   double grabbed=-1;
   while(sw.ElapsedMilliseconds<3600&&!engine.Failed){
    Application.DoEvents();
    double t=sw.Elapsed.TotalSeconds;
    if(engine.Present(surface,form,rect,0)){
     bite|=engine.State=="bite";fall|=engine.State=="spinFall";
     drag|=engine.State=="drag";roll|=engine.State=="roll";
     if(fall&&grabbed<0){engine.Event("grab");grabbed=t;}
     if(drag&&t-grabbed>.16&&grabbed<5){engine.Event("toss");grabbed=10;}
     if(roll)break;
    }
    int x=t<1.3?580+(int)(190*Math.Sin(26*t)):580+(int)(Math.Max(0,t-1.8)*500);
    engine.Send(150+t,3,new Point(x,320),0,0,rect,.7,false,3,rect,"300,0|-");
    Thread.Sleep(7);
   }
   Log("UI line and input styles OK, bite "+bite+" fall "+fall+" drag "+drag+" roll "+roll);
   if(!bite||!fall||!drag||!roll)throw new Exception("roam");
   engine.Invalidate();
   bool heard=false,tapped=false,shadow=false;
   sw.Restart();
   while(sw.ElapsedMilliseconds<6500&&!shadow){
    Application.DoEvents();
    if(engine.Present(surface,form,rect,0)){
     heard|=engine.State=="listen";
     if(engine.State=="notify"&&!tapped){tapped=true;engine.Event("shadow");}
     shadow=engine.State=="shadow";
    }
    if(!heard)engine.Event("blink:350:450");
    engine.Send(160+sw.Elapsed.TotalSeconds,3,new Point(550,360),0,0,rect,.7,false,3,rect,"120,0,1,6|-");
    Thread.Sleep(8);
   }
   if(!heard||!tapped||!shadow)throw new Exception("notification or pounce "+heard+" "+tapped+" "+shadow+" "+engine.State);
   Log("Taskbar investigation and shadow pounce OK");
  }
  [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
  static void CheckMove(WebEngine engine,CatSurface surface,CatOverlayForm overlay,Rectangle rect){
   using(var panel=new Form{FormBorderStyle=FormBorderStyle.FixedSingle,ShowInTaskbar=false}){
    var handle=panel.Handle;
    engine.Invalidate();
    var sw=Stopwatch.StartNew();
    int frames=0,held=0,callbacks=0,minX=int.MaxValue,maxX=int.MinValue;
    CatAppContext.AnimateDuringMove(panel,()=>{
     callbacks++;
     double t=sw.Elapsed.TotalSeconds;
     if(engine.Present(surface,overlay,rect,0)){
      frames++;
      if(t>.4&&t<2.6)held++;
      Rectangle bounds=overlay.ContentBounds;
      minX=Math.Min(minX,bounds.X);
      maxX=Math.Max(maxX,bounds.X);
     }
     int x=t<.4?300+(int)(t*800):t<2.6?620:620+(int)((t-2.6)*700);
     engine.Send(180+t,1,new Point(x,320),x,320,rect,.7,false);
    });
    SendMessage(handle,0x231,IntPtr.Zero,IntPtr.Zero);
    while(sw.ElapsedMilliseconds<3100&&!engine.Failed){
     long ms=sw.ElapsedMilliseconds;
     if(ms<400||ms>2600)panel.Left=(int)ms;
     Application.DoEvents();Thread.Sleep(6);
    }
    SendMessage(handle,0x232,IntPtr.Zero,IntPtr.Zero);
    int end=callbacks;
    panel.Left=100;Thread.Sleep(40);Application.DoEvents();
    Log("move frames "+frames+" held "+held+" span "+(maxX-minX)+" stopped "+(end==callbacks));
    if(engine.Failed||held<30||maxX-minX<280||end!=callbacks)throw new Exception("modal move");
   }
  }
  static void Test(){
   if(!CatAppContext.RoamEnabled(null)||!CatAppContext.RoamEnabled(1)||CatAppContext.RoamEnabled(0))
    throw new Exception("Roam preference");
   Log("Roam default on, saved on/off OK");
   Application.EnableVisualStyles();
   timeBeginPeriod(1);
   try{
    using(var bank=new MotionBank())
    using(var audio=new CatSound(Root,false))
    using(var surface=new CatSurface(.7))
    using(var toy=new CatSurface(1,128))
    using(var form=new CatOverlayForm())
    using(var ball=new CatOverlayForm())
    using(var engine=new WebEngine(Root)){
     var h=form.Handle;var bh=ball.Handle;
     var sw=Stopwatch.StartNew();
     var rect=new Rectangle(0,0,1280,720);
     double next=0,start=-1,previous=0;
     int frames=0,mode=0;
     double firstAuto=0,lastAuto=0;
     var autoDelta=new System.Collections.Generic.List<double>();
     var delta=new System.Collections.Generic.List<double>();
     bool walk=false,hit=false,roll=false,yarn=false,jumped=false;
     engine.Sound=(state,fx)=>{if((fx&3)!=0)hit=true;if(state=="roll")roll=true;if(state=="walk")walk=true;};
     while(!engine.Failed&&sw.Elapsed.TotalSeconds<26){
      Application.DoEvents();
      double now=sw.Elapsed.TotalSeconds;
      if(now<next){if(next-now>.0014)Thread.Sleep(1);else Thread.SpinWait(40);continue;}
      next+=1.0/144;if(next<now)next=now+1.0/144;
      engine.Smooth=true;
      if(engine.Present(surface,form,rect,0)){
       if(start<0){start=now;Log("first frame "+Math.Round(now*1000)+"ms");}
       double age=now-start;
       if(age>1&&age<5){frames++;if(previous>0)delta.Add(1000*(now-previous));previous=now;}
       if(age>5&&mode==0){engine.Event("left");mode++;}
       if(age>5.085&&mode==1){engine.Event("release");mode++;}
       if(age>5.6&&mode==2){engine.Wheel(0,120);mode++;}
       if(age>6.2&&mode==3){mode++;engine.Invalidate();engine.BallWindow=ball;engine.BallSurface=toy;}
       if(mode==4&&ball.LastPaint!=0){
        yarn=true;
        if(firstAuto==0)firstAuto=now;
        if(lastAuto>0)autoDelta.Add(1000*(now-lastAuto));
        lastAuto=now;
       }
       if(mode==4&&engine.State=="jump")jumped=true;
       if(jumped||age>21)break;
      }
      var pt=new Point(300+(int)Math.Round(40*Math.Min(5,Math.Max(0,now-start))),350);
      engine.Send(mode==4?now*6:now,2,pt,pt.X,pt.Y,rect,.7,false,mode==4?2:0,rect,"130,125,48,48|1,90,350,330;2,530,1190,318");
     }
     CheckRoam(engine,surface,form,rect);
     Log("External audio level probe OK, active="+OtherAudio.Playing());
     audio.Volume=25;
     audio.ExternalSound=()=>true;
     audio.Preview();audio.Update("sleep",15,false,10000);
     if(!audio.Suppress()||audio.Mix(new short[360])||audio.Volume!=25)throw new Exception("audio suppression");
     Log("Silent mixer and preserved volume OK");
     CheckMove(engine,surface,form,rect);
     delta.Sort();autoDelta.Sort();
     if(autoDelta.Count>0)Log("auto fps "+autoDelta.Count/(lastAuto-firstAuto)+" p95 "+autoDelta[(int)(.95*autoDelta.Count)]+" p99 "+autoDelta[(int)(.99*autoDelta.Count)]+" gaps>12ms "+autoDelta.FindAll(x=>x>12).Count+"/"+autoDelta.Count);
     Log("fps "+frames/4.0+" p95 "+(delta.Count>0?delta[(int)(.95*delta.Count)]:0)+" walk "+walk+" hit "+hit+" roll "+roll+" ball "+yarn+" jump "+jumped+" sounds "+CatSound.Loaded);
     if(!walk||!hit||!roll||!yarn||!jumped||CatSound.Loaded!=14||frames<150)throw new Exception("incomplete self test");
    }
   }finally{timeEndPeriod(1);}
  }
 }
}
