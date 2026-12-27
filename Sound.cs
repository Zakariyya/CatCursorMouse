using System;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace CatCursorDesktop {
 // Read only per-session level meters. No recording or system volume changes.
 static class OtherAudio {
  [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
  [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Devices {void EnumAudioEndpoints(int flow,int mask,out Collection devices);}
  [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Collection {void GetCount(out int n);void Item(int i,out Device d);}
  [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Device {void Activate(ref Guid iid,int cls,IntPtr options,[MarshalAs(UnmanagedType.IUnknown)]out object obj);}
  [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Manager {void Skip1();void Skip2();void GetSessionEnumerator(out Sessions list);}
  [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Sessions {void GetCount(out int n);void GetSession(int i,[MarshalAs(UnmanagedType.IUnknown)]out object value);}
  [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Session {
   void GetState(out int state);
   void Skip1();void Skip2();void Skip3();void Skip4();void Skip5();void Skip6();
   void Skip7();void Skip8();void Skip9();void Skip10();
   void GetProcessId(out int id);
  }
  [ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Meter {void GetPeakValue(out float value);}
  static readonly int own=System.Diagnostics.Process.GetCurrentProcess().Id;
  static void Release(object obj){if(obj!=null)Marshal.ReleaseComObject(obj);}
  static bool Active(Device device){
   object manager=null;Sessions sessions=null;
   try{
    Guid id=typeof(Manager).GUID;
    device.Activate(ref id,23,IntPtr.Zero,out manager);
    ((Manager)manager).GetSessionEnumerator(out sessions);
    int n;sessions.GetCount(out n);
    for(int i=0;i<n;i++){
     object obj=null;
     try{
      sessions.GetSession(i,out obj);
      var session=(Session)obj;
      int state,pid;session.GetState(out state);if(state!=1)continue;
      session.GetProcessId(out pid);if(pid==own)continue;
      float peak;((Meter)obj).GetPeakValue(out peak);
      if(peak>0.00001f)return true;
     }catch(COMException){return true;}finally{Release(obj);}
    }
    return false;
   }finally{Release(sessions);Release(manager);}
  }
  internal static bool Playing(){
   var devices=(Devices)new Enumerator();Collection list=null;
   try{
    devices.EnumAudioEndpoints(0,1,out list);
    int n;list.GetCount(out n);
    for(int i=0;i<n;i++){
     Device d=null;
     try{list.Item(i,out d);if(Active(d))return true;}finally{Release(d);}
    }
    return false;
   }finally{Release(list);Release(devices);}
  }
 }
 sealed class CatSound : IDisposable {
  [StructLayout(LayoutKind.Sequential,Pack=2)]
  struct Format {public ushort tag,channels; public int rate,bytes; public ushort align,bits,extra;}
  [StructLayout(LayoutKind.Sequential)]
  struct Header {public IntPtr data; public int length,used; public IntPtr user; public int flags,loops; public IntPtr next,reserved;}
  [DllImport("winmm.dll")]static extern int waveOutOpen(out IntPtr device,int id,ref Format format,IntPtr callback,IntPtr instance,int flags);
  [DllImport("winmm.dll")]static extern int waveOutPrepareHeader(IntPtr device,IntPtr header,int size);
  [DllImport("winmm.dll")]static extern int waveOutUnprepareHeader(IntPtr device,IntPtr header,int size);
  [DllImport("winmm.dll")]static extern int waveOutWrite(IntPtr device,IntPtr header,int size);
  [DllImport("winmm.dll")]static extern int waveOutReset(IntPtr device);
  [DllImport("winmm.dll")]static extern int waveOutClose(IntPtr device);
  class Voice {
   public string name;public short[] data;public double pos,rate,level,up,down;
   public int start,end;public bool fade;
  }
  readonly Dictionary<string,short[]> bank=new Dictionary<string,short[]>();
  readonly List<Voice> voices=new List<Voice>();
  readonly Random random=new Random();
  readonly Thread thread;
  volatile bool stop;
  public volatile int Volume;
  string state="";
  long sleepAt,lastMeow=-10000;
  int loud;
  readonly System.Diagnostics.Stopwatch time=System.Diagnostics.Stopwatch.StartNew();
  long checkAt,quietUntil;
  internal Func<bool> ExternalSound=OtherAudio.Playing;
  internal bool Suppress(){
   long now=time.ElapsedMilliseconds;
   if(now>=checkAt){
    checkAt=now+55;
    try{if(ExternalSound())quietUntil=now+1400;}
    catch(Exception e){System.Diagnostics.Trace.WriteLine(e.Message);quietUntil=now+1400;}
   }
   if(now>=quietUntil)return false;
   lock(voices)voices.Clear();
   return true;
  }
  public CatSound(string root,bool output=true){
   string dir=Path.Combine(root,"sounds");
   if(!Directory.Exists(dir))return;
   foreach(string file in Directory.GetFiles(dir,"*.pcm")){
    try{byte[] bytes=File.ReadAllBytes(file);var data=new short[bytes.Length/2];Buffer.BlockCopy(bytes,0,data,0,data.Length*2);bank[Path.GetFileNameWithoutExtension(file)]=data;}
    catch(IOException){}
   }
   if(output){thread=new Thread(Output){IsBackground=true};thread.Start();}
  }
  void Add(string name,double rate=1,double start=0,double duration=0,double fadeIn=0,double fadeOut=0){
   short[] data;if(!bank.TryGetValue(name,out data)||data.Length<2)return;
   if(voices.Count>=12)voices.RemoveAt(0);
   voices.Add(new Voice{name=name,data=data,pos=start*24000,start=(int)(start*24000),end=duration==0?0:Math.Min(data.Length,(int)((start+duration)*24000)),rate=rate,
     level=fadeIn==0?1:0,up=fadeIn==0?0:1/(fadeIn*24000),down=fadeOut==0?0:1/(fadeOut*24000)});
  }
  public void Clear(){lock(voices){voices.Clear();state="";}}
  public void Preview(){lock(voices)Add("meow2");}
  public void Update(string action,int fx,bool orange,long now){
   if(Volume<=0)return;
   lock(voices){
    double rate=orange?.88:1.06;
    if((fx&3)!=0)Add((fx&2)!=0?"pats":"pat",.92+.16*random.NextDouble());
    if((fx&12)!=0&&now-lastMeow>=((fx&4)!=0?700:350)){
     loud=(loud+1+random.Next(2))%4;
     Add((fx&4)!=0?"meow"+(loud+1):"mew"+(1+random.Next(2)),rate);lastMeow=now;
    }
    if(action!=state){
     foreach(var v in voices)if(v.end>0)v.fade=true;
     if(action=="stretch")Add("rub");
     else if(state=="stretch"&&action!="spinFall")Add("drop");
     if(action=="spinFall")Add("fall");
     if(action=="roll")Add("roll",1,.1,.46,.08,.12);
     if(action=="purr360")Add("purr",rate,.1,8.03263,.35,.6);
     if(action=="sleep"){sleepAt=now;Add("sleep",rate,.1,5.37363,1.2,1.6);}
     state=action;
    }
    if(action=="sleep"&&now-sleepAt>=14000)foreach(var v in voices)if(v.name=="sleep")v.fade=true;
   }
  }
  internal bool Mix(short[] dest){
   lock(voices){
    if(voices.Count==0)return false;
    double gain=Volume*.01;
    for(int i=0;i<dest.Length;i++){
     double sum=0;
     for(int j=voices.Count-1;j>=0;j--){
      Voice v=voices[j];
      if(v.end>v.start&&v.pos>=v.end)v.pos-=v.end-v.start;
      if(v.pos>=v.data.Length || (v.fade&&v.level<=0)){voices.RemoveAt(j);continue;}
      int n=(int)v.pos;
      double a=v.data[n],b=v.data[Math.Min(n+1,v.data.Length-1)];
      sum+=(a+(b-a)*(v.pos-n))*v.level;
      v.pos+=v.rate;v.level=v.fade?v.level-v.down:Math.Min(1,v.level+v.up);
     }
     dest[i]=(short)Math.Max(-32768,Math.Min(32767,sum*gain));
    }
    return true;
   }
  }
  void Output(){
   try{
    while(!stop){
     bool any;lock(voices)any=voices.Count>0;
     if(!any){Thread.Sleep(10);continue;}
     checkAt=0;
     if(Suppress()){Thread.Sleep(40);continue;}
     if(!StreamAudio()){Clear();Thread.Sleep(250);}
    }
   }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
  }
  bool StreamAudio(){
   var format=new Format{tag=1,channels=1,rate=24000,bytes=48000,align=2,bits=16};
   IntPtr dev;
   if(waveOutOpen(out dev,-1,ref format,IntPtr.Zero,IntPtr.Zero,0)!=0)return false;
   int size=Marshal.SizeOf(typeof(Header)),offset=(int)Marshal.OffsetOf(typeof(Header),"flags");
   var samples=new short[360];var buffers=new IntPtr[3];var busy=new bool[3];
   try{
    for(int i=0;i<3;i++){
     IntPtr h=buffers[i]=Marshal.AllocHGlobal(size+720);
     Marshal.StructureToPtr(new Header{data=h+size,length=720},h,false);
     if(waveOutPrepareHeader(dev,h,size)!=0)return false;
    }
    int k=0,idle=0;
    while(!stop){
     if(Suppress())break;
     IntPtr h=buffers[k];
     if(busy[k]&&(Marshal.ReadInt32(h,offset)&1)==0){Thread.Sleep(3);continue;}
     if(!Mix(samples)){if(++idle>120)break;Thread.Sleep(10);continue;}
     idle=0;Marshal.Copy(samples,0,h+size,360);
     if(waveOutWrite(dev,h,size)!=0)return false;
     busy[k]=true;k=(k+1)%3;
    }
    return true;
   }finally{
    waveOutReset(dev);
    foreach(var h in buffers)if(h!=IntPtr.Zero){waveOutUnprepareHeader(dev,h,size);Marshal.FreeHGlobal(h);}
    waveOutClose(dev);
   }
  }
  public void Dispose(){stop=true;if(thread!=null)thread.Join(400);}
 }
}
