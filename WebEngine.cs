using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CatCursorDesktop
{
    // Bounded two-frame queue. Never wait for a renderer in an input hook.
    sealed class WebEngine : IDisposable
    {
        readonly Process child;
        readonly Thread reader,writer;
        readonly object frameLock=new object(),inputLock=new object();
        readonly AutoResetEvent signal=new AutoResetEvent(false);
        sealed class Frame {
            public byte[] data,ball;
            public int id,size,x,y,bx,by,fx;
            public bool hasBall;
            public string state;
        }
        Frame latest=new Frame(),older=new Frame(),spare=new Frame();
        bool queued;
        public bool Smooth;
        
        public CatOverlayForm BallWindow;
        public CatSurface BallSurface;
        public Action<string,int> Sound;
        readonly StringBuilder samples=new StringBuilder();
        int sendLength;
        public void Sample(int x,int y,int time){
            lock(inputLock){
                if(samples.Length>8000){samples.Clear();sendLength=0;}
                if(samples.Length>0)samples.Append(';');
                samples.Append(x).Append(',').Append(y).Append(',').Append(time);
            }
        }
        volatile bool available,dead,disposed;
        string input,extras,events="";
        double wheelX,wheelY;
        bool reset=true;
        int sequence,firstValid;
        readonly Point[] cursors=new Point[128];
        int activeMode;
        long lastRead=Stopwatch.GetTimestamp();
        public bool Started {get; private set;}
        public string State {get;private set;}
        public int Count {get;private set;}
        public int Pid {get{return child.Id;}}
        public bool Failed {get{return dead || ((Stopwatch.GetTimestamp()-Interlocked.Read(ref lastRead))/(double)Stopwatch.Frequency>(Started?2:6));}}
        public WebEngine(string root){
            string node=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe");
            if(!File.Exists(node))node=Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432")??@"C:\Program Files","nodejs","node.exe");
            if(!File.Exists(node) || !File.Exists(Path.Combine(root,"web","core-v1.4.0.js")))throw new FileNotFoundException();
            var info=new ProcessStartInfo(node,"web/desktop.cjs"){
                CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=root,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            info.EnvironmentVariables.Remove("NODE_OPTIONS");
            info.EnvironmentVariables.Remove("NODE_PATH");
            info.EnvironmentVariables.Remove("NAPI_RS_NATIVE_LIBRARY_PATH");
            child=Process.Start(info);
            child.ErrorDataReceived+=(s,e)=>{if(e.Data!=null)Trace.WriteLine(e.Data);};
            child.BeginErrorReadLine();
            reader=new Thread(ReadFrames){IsBackground=true};
            writer=new Thread(WriteInputs){IsBackground=true};
            reader.Start();writer.Start();
        }
        public void Invalidate(){
            firstValid=sequence+1;
            Interlocked.Exchange(ref lastRead,Stopwatch.GetTimestamp());
            lock(inputLock){samples.Clear();sendLength=0;input=null;reset=true;events="";wheelX=wheelY=0;}
        }
        public void Event(string name){
            lock(inputLock){if(events.Length<512)events+=" "+name;}
        }
        public void Wheel(int x,int y){lock(inputLock){wheelX+=x;wheelY+=y;}}
        public void Send(double time,int mode,Point point,double catX,double catY,Rectangle bounds,double scale,bool orange,int play=0,Rectangle area=default(Rectangle),string spots="-"){
            string data=String.Format(CultureInfo.InvariantCulture,"{0} {1:F3} {2} {3} {4} {5:F2} {6:F2} {7} {8} {9} {10}",
                ++sequence,time*1000+1000,mode,point.X-bounds.X,point.Y-bounds.Y,catX-bounds.X,catY-bounds.Y,bounds.Width,bounds.Height,scale,orange?1:0);
            activeMode=mode; cursors[sequence%128]=point;
            lock(inputLock){
                input=data;sendLength=samples.Length;extras=" "+play+" "+(area.X-bounds.X)+" "+(area.Y-bounds.Y)+" "+area.Width+" "+area.Height+" "+Environment.TickCount+" "+spots;
            }
            signal.Set();
        }
        void WriteInputs(){
            try{
                while(!disposed){
                    signal.WaitOne();
                    if(disposed)break;
                    string message;
                    lock(inputLock){
                        if(input==null)continue;
                        message=input+" "+wheelX+" "+wheelY+" "+(reset?"1":"0")+extras+" "+(sendLength==0?"-":samples.ToString(0,sendLength))+events;
                        if(sendLength!=0)samples.Remove(0,Math.Min(samples.Length,sendLength+1));
                        sendLength=0;
                        input=null;reset=false;events="";wheelX=wheelY=0;
                    }
                    child.StandardInput.WriteLine(message);
                    child.StandardInput.Flush();
                }
            }catch(Exception e){if(!disposed){Trace.WriteLine(e);dead=true;}}
        }
        static void ReadAll(Stream stream,byte[] buf,int count){
            int pos=0;
            while(pos<count){
                int got=stream.Read(buf,pos,count-pos);
                if(got==0)throw new EndOfStreamException();
                pos+=got;
            }
        }
        void ReadFrames(){
            try{
                Stream stream=child.StandardOutput.BaseStream;
                byte[] h=new byte[48];
                while(!disposed){
                    ReadAll(stream,h,48);
                    int n=BitConverter.ToInt32(h,4);
                    if(n<100 || n>512)throw new InvalidDataException();
                    if(spare.data==null||spare.data.Length!=n*n*4)spare.data=new byte[n*n*4];
                    ReadAll(stream,spare.data,spare.data.Length);
                    spare.hasBall=BitConverter.ToInt32(h,32)!=0;
                    if(spare.hasBall){
                        if(spare.ball==null)spare.ball=new byte[256*256*4];
                        ReadAll(stream,spare.ball,spare.ball.Length);
                        spare.bx=BitConverter.ToInt32(h,36);spare.by=BitConverter.ToInt32(h,40);
                    }
                    spare.fx=BitConverter.ToInt32(h,44);
                    spare.id=BitConverter.ToInt32(h,0);spare.size=n;
                    spare.x=BitConverter.ToInt32(h,8);spare.y=BitConverter.ToInt32(h,12);
                    spare.state=Encoding.ASCII.GetString(h,16,16).TrimEnd('\0');
                    lock(frameLock){
                        if(queued)latest.fx|=older.fx&111;
                        var tmp=older;older=latest;latest=spare;spare=tmp;
                        queued=available;
                        available=true;
                    }
                    Interlocked.Exchange(ref lastRead,Stopwatch.GetTimestamp());
                }
            }catch(Exception e){if(!disposed){Trace.WriteLine(e);dead=true;}}
        }
        public int LineY{get;private set;}
        public bool Present(CatSurface target,CatOverlayForm overlay,Rectangle bounds,byte alpha){
            if(!available)return false;
            int x,y,bx,by,sounds;bool ball;string state;
            lock(frameLock){
                // On high-refresh displays allow a single extra frame for variable worker time.
                bool buffered=Smooth&&activeMode!=0&&latest.id==sequence;
                if(buffered&&!queued)return false;
                Frame frame=buffered?older:latest;
                sounds=frame.fx&111;
                if(!buffered&&queued&&older.id>=firstValid)sounds|=older.fx&111;
                queued=false;available=buffered;
                int frameId=frame.id;
                if(frame.size!=target.Size || frameId<firstValid)return false;
                State=state=frame.state;LineY=frame.fx>>8;
                bx=frame.bx;by=frame.by;ball=frame.hasBall && BallWindow!=null;
                if(ball)Marshal.Copy(frame.ball,0,BallSurface.Pixels,frame.ball.Length);
                Marshal.Copy(frame.data,0,target.Pixels,frame.data.Length);x=frame.x;y=frame.y;
                if(activeMode==3 && state=="bite" || activeMode==0 || (frame.fx&16)!=0 && activeMode==2 && (!ball||BallWindow.Interactive)){
                    Point live=System.Windows.Forms.Cursor.Position, prior=cursors[frameId%128];
                    x+=live.X-prior.X; y+=live.Y-prior.Y;
                }
            }
            if(ball){
                if(!BallWindow.Visible)BallWindow.Show();
                BallWindow.Present(BallSurface,bounds.X+bx,bounds.Y+by,255);
            }
            if(activeMode==3&&!ball&&BallWindow!=null&&BallWindow.Visible)BallWindow.Hide();
            if(Sound!=null)Sound(state,sounds);
            overlay.Present(target,bounds.X+x,bounds.Y+y,alpha);
            Started=true;Count++;
            return true;
        }
        public void Dispose(){
            if(disposed)return;disposed=true;signal.Set();
            try{
                if(writer.Join(150))child.StandardInput.Close();
                if(!child.WaitForExit(550))child.Kill();
                reader.Join(200);
                child.Dispose();
            }catch(Exception e){Trace.WriteLine(e);}
            signal.Dispose();
        }
    }
}
