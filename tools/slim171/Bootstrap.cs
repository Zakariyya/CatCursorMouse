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
 internal static class Bundle171 {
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
    Profile=testing?Path.Combine(Root,"Profile"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CatCursorDesktop","Browser171");
    AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>new AssemblyName(e.Name).Name=="Microsoft.Web.WebView2.Core"?Assembly.LoadFrom(Path.Combine(Root,"Microsoft.Web.WebView2.Core.dll")):null;
    if(testing)Test();else Program.Main(args);
   }catch(Exception e){
    Environment.ExitCode=2;
    if(testing)Log(e.ToString());else MessageBox.Show("启动失败。\n"+e.Message,"Cat Cursor v1.7.1");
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
  }
  static void Test(){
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
     delta.Sort();autoDelta.Sort();
     if(autoDelta.Count>0)Log("auto fps "+autoDelta.Count/(lastAuto-firstAuto)+" p95 "+autoDelta[(int)(.95*autoDelta.Count)]+" p99 "+autoDelta[(int)(.99*autoDelta.Count)]+" gaps>12ms "+autoDelta.FindAll(x=>x>12).Count+"/"+autoDelta.Count);
     Log("fps "+frames/4.0+" p95 "+(delta.Count>0?delta[(int)(.95*delta.Count)]:0)+" walk "+walk+" hit "+hit+" roll "+roll+" ball "+yarn+" jump "+jumped+" sounds "+CatSound.Loaded);
     if(!walk||!hit||!roll||!yarn||!jumped||CatSound.Loaded!=14||frames<150)throw new Exception("incomplete self test");
    }
   }finally{timeEndPeriod(1);}
  }
 }
}
