using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace CatCursorDesktop
{
    // CatClips samples: 121 time points per clip, positions in model space.
    // 0..8: pelvis/chest/head, 9..20: paws, 21..59: tail, 60..68: face and root.
    sealed class MotionBank : IDisposable
    {
        const int Channels=69, Samples=121, RollCount=48*60, CoatCount=RollCount+32*42;
        readonly float[] curves=new float[12*Samples*Channels];
        readonly int[] offsets=new int[2*CoatCount+1];
        readonly byte[] packed;
        readonly byte[] pixels=new byte[224*224*4];
        readonly Bitmap curl=new Bitmap(224,224,PixelFormat.Format32bppPArgb);
        readonly Bitmap voice=new Bitmap(208,208,PixelFormat.Format32bppPArgb);
        int last=-1;
        public MotionBank(){
            packed=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"sprites","motion-v1.bin"));
            Buffer.BlockCopy(packed,0,curves,0,curves.Length*4);
            offsets[0]=curves.Length*4;
            for(int i=0;i<2*CoatCount;i++){
                int length=BitConverter.ToInt32(packed,offsets[i]);
                if(length<=0 || length>224*224*4)throw new InvalidDataException();
                offsets[i+1]=offsets[i]+4+length;
            }
            if(offsets[2*CoatCount]!=packed.Length)throw new InvalidDataException();
        }
        public void Blend(double[] output,int clip,double t,double weight){
            if(weight<=0)return;
            double pos=Math.Max(0,Math.Min(1,t))*120;
            int k=Math.Min(119,(int)pos),start=(clip*Samples+k)*Channels;
            for(int i=0;i<Channels;i++){
                double a=curves[start+i],b=curves[start+i+Channels];
                output[i]+=(a+(b-a)*(pos-k)-output[i])*weight;
            }
        }
        public void Paint(Graphics g,bool orange,bool rolling,double heading,double t,double x,double y,double tuck){
            int directions=rolling?48:32;
            int d=((int)Math.Round(heading*directions/(2*Math.PI))+directions)%directions;
            int index=(orange?CoatCount:0)+(rolling?d*60+(tuck<1?48+(int)Math.Round(11*tuck):(int)Math.Floor((t-Math.Floor(t))*48)):
                RollCount+d*42+Math.Min(41,(int)Math.Round(t*41)));
            Bitmap frame=rolling?curl:voice;
            int size=frame.Width;
            if(index!=last){
                using(var stream=new MemoryStream(packed,offsets[index]+4,offsets[index+1]-offsets[index]-4,false))
                using(var zip=new DeflateStream(stream,CompressionMode.Decompress)){
                    int count=size*size*4,p=0;
                    while(p<count){
                        int bytes=zip.Read(pixels,p,count-p);
                        if(bytes==0)throw new InvalidDataException();
                        p+=bytes;
                    }
                    var bits=frame.LockBits(new Rectangle(0,0,size,size),ImageLockMode.WriteOnly,frame.PixelFormat);
                    try{Marshal.Copy(pixels,0,bits.Scan0,count);}finally{frame.UnlockBits(bits);}
                }
                last=index;
            }
            g.DrawImage(frame,(float)(x-size/2),(float)(y-(rolling?165:177)),size,size);
        }
        public void Dispose(){curl.Dispose();voice.Dispose();}
    }

    sealed partial class CatRig
    {
        readonly MotionBank bank=new MotionBank();
        readonly double[] pose=new double[69];
        double gaitWeight, angularSpeed, lean, hipX, chestX, headX, hipZ, chestZ, spring, recoil;
        double restTime,walkCycle,runCycle;
        public double RollCycle, Tuck=1;
        double trail, lagX, lagY;
        readonly double[] previous=new double[69],transition=new double[69];
        string lastState;
        double transitionAge;
        double travelX,travelY,inputX,inputY,bodyX,bodyY;
        bool haveBody;
        public void SetTravel(double x,double y,double dx,double dy){
            travelX=x;travelY=y;inputX=dx;inputY=dy;
        }
        void FollowBody(double dt,bool natural,double speed){
            // Body follows a point behind the pointer. The strike constraint
            // remains in pointer coordinates even when the shoulders are moving.
            if(!natural){trail=lagX=lagY=0;haveBody=false;return;}
            double amount=Sat(speed/265);
            trail=Ease(trail,amount,dt,amount>trail?.065:.085);
            double forward=20*trail;
            double offsetX=trail*9.5*C(Heading)-forward*S(Heading);
            double offsetY=-trail*9.5*.375*S(Heading)-.375*forward*C(Heading);
            lagX=Ease(lagX,offsetX,dt,.028);
            lagY=Ease(lagY,offsetY,dt,.028);
            if(trail<.001 && speed==0)lagX=lagY=0;
            originX+=lagX;originY+=lagY;
            // Do not let a rotating shoulder offset pull the whole animal
            // backwards against a reversal. Keep the toe lock independent.
            double amountMoved=Math.Sqrt(inputX*inputX+inputY*inputY);
            if(haveBody && amountMoved>.5 && !Striking && speed>0){
                double vx=inputX/amountMoved,vy=inputY/amountMoved;
                double forwardStep=(originX+travelX-bodyX)*vx+(originY+travelY-bodyY)*vy;
                if(forwardStep<0){
                    double correction=Math.Min(22,-forwardStep);
                    originX+=correction*vx;originY+=correction*vy;
                }
            }
            bodyX=originX+travelX;bodyY=originY+travelY;haveBody=true;
        }
        public bool Striking {get{return hitTime<hitLength;}}
        static double Mix(double a,double b,double weight){return a+(b-a)*weight;}
        void SampleMotion(double dt,double speed,string state,double age,bool natural){
            restTime=(restTime+dt/4)%1;
            double walkRate=natural?Math.Min(3.5,speed/40):1/.72;
            double runRate=natural?Math.Min(4.6,Math.Max(1.6,speed/100)):1/.44;
            if(stride<.02){walkCycle=.33;runCycle=.08;}
            walkCycle=(walkCycle+dt*walkRate)%1;
            runCycle=(runCycle+dt*runRate)%1;
            bank.Blend(pose,0,restTime,1);
            bank.Blend(pose,1,walkCycle,stride);
            bank.Blend(pose,2,runCycle,stride*gallop);
            if(state=="sit")bank.Blend(pose,6,(age%4)/4,Smooth(age/.23));
            if(state=="lieDown")bank.Blend(pose,7,age/1.8,1);
            if(state=="sleep")bank.Blend(pose,8,(age%3.6)/3.6,Smooth(age/.18));
            if(state=="wake")bank.Blend(pose,9,age/2.8,Smooth(age/.15));
            if(state=="stretch")bank.Blend(pose,10,(age%2.8)/2.8,Smooth(age/.17));
            if(state=="loading")bank.Blend(pose,11,(age%3.2)/3.2,Smooth(age/.15));
            // Blend from the actual pose, including interrupted sleep or stretch.
            if(lastState!=state){
                bool locomotion=state=="run" || state=="walk" || state=="idle";
                bool wasMoving=lastState=="run" || lastState=="walk" || lastState=="idle";
                transitionAge=lastState==null || (locomotion && wasMoving) ? 1 : 0;
                Array.Copy(previous,transition,69);
                lastState=state;
            }
            transitionAge+=dt;
            if(transitionAge<.17){
                double w=Smooth(transitionAge/.17);
                for(int k=0;k<69;k++)pose[k]=Mix(transition[k],pose[k],w);
            }
            Array.Copy(pose,previous,69);
            if(Striking){
                double t=hitTime/hitLength;
                bank.Blend(pose,hit=="pawLeft"?3:hit=="pawRight"?4:5,t,Smooth(t/.095)*(1-Smooth((t-.72)/.28)));
            }
            bool special=state=="spinFall"||state=="purr360";
            gaitWeight=Ease(gaitWeight,special?0:1,dt,.045);
            double a=gaitWeight;
            // Shift weight into a turn, then let the spine and tail settle independently.
            lean=Ease(lean,Math.Max(-1,Math.Min(1,angularSpeed/14))*stride,dt,.065);
            double accel=Math.Min(1,speed/620);
            spring=Ease(spring,accel,dt,.055);
            recoil=Ease(recoil,spring-accel,dt,.033);
            hipX=(pose[0]-lean*2)*a; chestX=(pose[3]+lean*2.7)*a;
            headX=(pose[6]+lean*4+look*4)*a;
            hipY=Mix(hipY,pose[1]+2*recoil,a);chestY=Mix(chestY,pose[4]-3*recoil,a);
            headY=Mix(headY,pose[7]-4*recoil,a);
            hipZ=Mix(-13+6*sitting,pose[2],a);chestZ=Mix(13-5*sitting,pose[5],a);
            headZ=Mix(headZ,pose[8]+recoil*3,a);
        }
    }
}
