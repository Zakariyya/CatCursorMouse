using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace CatCursorDesktop
{
    // One top-down premultiplied surface, reused until the user changes scale.
    sealed class CatSurface : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Header {
            public int size, width, height;
            public ushort planes, bits;
            public int compression, bytes, x, y, used, important;
        }
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header h, uint usage, out IntPtr pixels, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        public readonly int Size;
        public readonly IntPtr Handle, Pixels;
        public readonly Bitmap Image;
        public readonly Graphics Canvas;
        public CatSurface(double scale, int radius=136) {
            Size = 2*(int)Math.Ceiling(radius*scale);
            Header h = new Header { size=40, width=Size, height=-Size, planes=1, bits=32 };
            IntPtr pixels;
            Handle=CreateDIBSection(IntPtr.Zero,ref h,0,out pixels,IntPtr.Zero,0);
            if(Handle==IntPtr.Zero) throw new OutOfMemoryException();
            Pixels=pixels;
            Image=new Bitmap(Size,Size,Size*4,PixelFormat.Format32bppPArgb,pixels);
            Canvas=Graphics.FromImage(Image);
            Canvas.SmoothingMode=SmoothingMode.AntiAlias;
            Canvas.PixelOffsetMode=PixelOffsetMode.HighQuality;
            Canvas.TranslateTransform(Size/2,Size/2);
            Canvas.ScaleTransform((float)scale,(float)scale);
        }
        public void Dispose(){Canvas.Dispose();Image.Dispose();DeleteObject(Handle);}
    }

    // Local axes: x is lateral, y is height, z points toward the nose.
    sealed partial class CatRig : IDisposable
    {
        const double Pi=Math.PI, Tau=2*Pi;
        static double S(double a){return Math.Sin(a);}
        static double C(double a){return Math.Cos(a);}
        static double Sat(double a){return Math.Max(0,Math.Min(1,a));}
        static double Smooth(double a){a=Sat(a);return a*a*(3-2*a);}
        static double Pulse(double t,double a,double b){return Smooth((t-a)/(b-a));}
        static double Wrap(double a){return Math.Atan2(S(a),C(a));}
        static double Ease(double a,double b,double dt,double time){return a+(b-a)*(1-Math.Exp(-dt/time));}
        public double Heading {get; private set;}
        double clock,phase,stride,gallop,sitting,lying,nap,stretch,roll,turn,fall,bounce;
        double sin,cos,rs,rc,originX,originY,headY,headZ,hipY,chestY,lift;
        double call,happy,dizzy,waking,hitTime=10,hitLength;
        const double PawRadius=5.7;
        double toeX,toeY;
        double FrontZ {get{return 16+lying*14+stretch*20-sitting*5;}}
        // Ease the chasing cat into contact without moving the system pointer.
        public double CatchUp(double dt){
            if(hitTime>=hitLength)return 0;
            double t=hitTime/hitLength;
            if(t>=.66)return 0;
            double remaining=1-Smooth(t/.38);
            return remaining<.00001?1:Sat(1-(1-Smooth((hitTime+dt)/(.38*hitLength)))/remaining);
        }
        // Keep the entire contact interval pinned, then release into the normal lag.
        public double ContactWeight(double dt){
            if(hitTime>=hitLength)return 0;
            double t=(hitTime+dt)/hitLength;
            return Pulse(t,.09,.38)*(1-Pulse(t,.68,.94));
        }
        double look,stepLength=1;
        string hit;
        public void Strike(string side){hit=side;hitTime=0;hitLength=side=="pawBoth"?.52:.42;}
        public void Advance(double dt,double target,double speed,string state,double age,bool natural=false) {
            clock+=dt; hitTime+=dt;
            double delta=Wrap(target-Heading);
            if(natural){
                // Critically damped turn with angular momentum. Use small steps
                // for consistent reversals at 60 Hz and high refresh rates.
                int steps=(int)Math.Ceiling(dt/.005);
                double h=dt/Math.Max(1,steps);
                for(int n=0;n<steps;n++){
                    double error=Wrap(target-Heading);
                    if(Math.Abs(error)>2.85 && angularSpeed*error<0 && Math.Abs(angularSpeed)>2)
                        error-=Math.Sign(error)*Tau;
                    angularSpeed+=(441*error-42*angularSpeed)*h;
                    angularSpeed=Math.Max(-17,Math.Min(17,angularSpeed));
                    Heading=Wrap(Heading+angularSpeed*h);
                }
                double gaze=speed>0 ? Math.Max(-.64,Math.Min(.64,Wrap(target-Heading))) : 0;
                look=Ease(look,gaze,dt,.032);
            }else{
                angularSpeed=0;
                Heading=Wrap(Heading+delta*(1-Math.Exp(-dt/.041)));
                look=0;
            }
            bool moving=speed>0;
            bool rest=state=="sleep" || state=="lieDown";
            double down=state=="sleep"?1:state=="lieDown"?Smooth(age/1.76):0;
            double wake=state=="wake"?1:0;
            waking=wake*S(Pi*Sat(age/2.8));
            sitting=Ease(sitting,state=="sit"?1:rest?1-down:0,dt,.16);
            lying=Ease(lying,down,dt,.115);
            nap=Ease(nap,state=="sleep"?1:0,dt,.12);
            stretch=Ease(stretch,state=="stretch"?S(Pi*Sat(age/2.8)):waking,dt,.10);
            fall=Ease(fall,state=="spinFall"?Pulse(age,1.05,1.45)*(1-Pulse(age,2.88,3.55)):0,dt,.085);
            dizzy=state=="spinFall"?Pulse(age,.6,1.24)*(1-Pulse(age,3,3.6)):0;
            happy=state=="purr360"?S(Pi*Sat(age/2.6)):0;
            call=state=="meow"?Pulse(age,.04,.22)*(1-Pulse(age,.57,.97)):0;
            double turnGoal=state=="spinFall"?Tau*2*Smooth(age/1.3):state=="purr360"?Tau*Smooth(age/2.6):0;
            turn=Ease(turn,turnGoal+Tau*Math.Round((turn-turnGoal)/Tau),dt,.028);
            double rollGoal=fall*1.48;
            roll=Ease(roll,rollGoal+Tau*Math.Round((roll-rollGoal)/Tau),dt,.03);
            if(Math.Abs(roll)>Tau*4)roll=Wrap(roll);
            if(Math.Abs(turn)>Tau*4)turn=Wrap(turn);
            stride=Ease(stride,moving && !rest && state!="spinFall" && state!="roll" && state!="stretch"?1:0,dt,.063);
            gallop=Ease(gallop,state=="run" || speed>480?1:0,dt,.09);
            double cadence=1.12+.53*Sat(speed/400)+gallop*(.53+.48*Sat(speed/1500));
            if(natural){
                stepLength=Ease(stepLength,.55+.45*Sat(speed/175)+.23*Sat((speed-350)/670),dt,.055);
                cadence=.85+1.18*Sat(speed/190)+gallop*(.25+1.65*Sat((speed-185)/810));
            }else stepLength=1;
            phase=(phase+Tau*dt*cadence)%Tau;
            bounce=stride*(1.7+gallop*2.6)*S(2*phase-.6);
            sin=S(Heading+turn);cos=C(Heading+turn);rs=S(roll);rc=C(roll);
            // Use the planted left forepaw, not the swinging leg, as the stable
            // reference. Root spin and roll must not orbit around the raised paw.
            double sx=S(Heading),cz=C(Heading),toeDown=.72+.375*cz;
            double radius=PawRadius/Math.Sqrt(sx*sx+toeDown*toeDown);
            toeX=radius*sx; toeY=radius*toeDown;
            originX=-(9.5*cz+FrontZ*sx)-toeX;
            originY=.927*5-.375*(FrontZ*cz-9.5*sx)-toeY;
            FollowBody(dt,natural,speed);
            if(Striking){
                double t=hitTime/hitLength;
                double reach=Pulse(t,.04,.36)*(1-Pulse(t,.67,.98));
                double lateral=hit=="pawBoth"?0:(hit=="pawLeft"?5:-5);
                originX=Mix(originX,-40*sx-lateral*cz-toeX,reach);
                originY=Mix(originY,.927*5-.375*(40*cz-lateral*sx)-toeY,reach);
            }
            lift=4*(1-rc)-13*fall+happy*2;
            double breath=(1.1+nap*.65)*S(clock*3.1)*(1-stride);
            hipY=24-11*sitting-12*lying+5*stretch+bounce;
            chestY=26+4*sitting-14*lying-13*stretch+bounce+breath;
            headY=48+7*sitting-27*lying-21*stretch+bounce*.86+breath+call*5+happy*3;
            headZ=21-9*sitting+5*lying+9*stretch+stride*2;
            _grounded=state=="idle";
            SampleMotion(dt,speed,state,age,natural);
            if(hitTime<hitLength){
                double t=hitTime/hitLength;
                double push=Pulse(t,.20,.53)*(1-Pulse(t,.57,.99))*(1-gaitWeight);
                chestY-=4*push; headY-=5*push; headZ+=3*push;
            }
        }
        struct V {
            public float x,y,d;
            public V(double x,double y,double d){this.x=(float)x;this.y=(float)y;this.d=(float)d;}
            public PointF P {get{return new PointF(x,y);}}
        }
        V Project(double x,double y,double z){
            double u=x*rc+(y-24)*rs, v=24+(y-24)*rc-x*rs+lift;
            double depth=z*cos-u*sin;
            return new V(originX+u*cos+z*sin,originY+.375*depth-.927*v,.927*depth+.375*v);
        }

        Graphics g;
        bool tabby,outline,_grounded;
        Color fur,mark,detail;
        static readonly Color White=Color.FromArgb(251,250,247);
        static readonly Color Ink=Color.FromArgb(7,7,9);
        static readonly Color Gold=Color.FromArgb(255,195,46);
        readonly SolidBrush brush=new SolidBrush(Color.Black);
        readonly Pen pen=new Pen(Color.Black){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        readonly GraphicsPath path=new GraphicsPath();
        readonly Font lettering=new Font("Arial",10,FontStyle.Bold,GraphicsUnit.Pixel);
        void Stroke(Color c,double w){pen.Color=c;pen.Width=(float)w;}
        void Oval(Color c,double x,double y,double rx,double ry){
            if(rx<=0||ry<=0)return;
            brush.Color=c;g.FillEllipse(brush,(float)(x-rx),(float)(y-ry),(float)(2*rx),(float)(2*ry));
        }
        void Line(Color c,double w,double x,double y,double X,double Y){
            Stroke(c,w);g.DrawLine(pen,(float)x,(float)y,(float)X,(float)Y);
        }
        void Curve(Color c,double width,V a,V b,V e,V f){
            Stroke(c,width);g.DrawBezier(pen,a.P,b.P,e.P,f.P);
        }
        void Shape(Color c){
            if(outline){Stroke(White,5.6);g.DrawPath(pen,path);}
            brush.Color=outline?White:c;g.FillPath(brush,path);
        }
        Color Coat {get{return outline?White:fur;}}
        double Width(double w){return w+(outline?5.6:0);}
        readonly V[] tail=new V[14];
        void Tail(){
            double x=0,y=hipY,z=-19;
            tail[0]=Project(x,y,z);
            double fold=Sat(sitting+lying+fall);
            for(int i=1;i<tail.Length;i++){
                double t=i/13.0;
                double angle=.38+1.23*Smooth(t*2.4)+.34*S(4*t-clock*3)-.45*stride;
                double sway=.32*S(clock*2.7-3*t)+.18*S(clock*5-t*4)+.24*stride*S(phase-t*4);
                x+=4*((1-fold)*sway+fold*S(4*t+.13*S(clock*3)));
                z+=4*(-(1-fold)*C(angle)-fold*C(4*t));
                y+=3.55*S(angle)*(1-fold)+fold*(5-y)*.34;
                tail[i]=Project(x,y,z);
            }
            for(int i=0;i<14;i++){
                double point=i*12.0/13;
                int j=Math.Min(11,(int)point),k=21+j*3;
                double x1=Mix(pose[k],pose[k+3],point-j)-lean*i*.86;
                double y1=Mix(pose[k+1],pose[k+4],point-j);
                double z1=Mix(pose[k+2],pose[k+5],point-j);
                V target=Project(x1,y1,z1);
                tail[i]=new V(Mix(tail[i].x,target.x,gaitWeight),Mix(tail[i].y,target.y,gaitWeight),target.d);
            }
            if(!outline)for(int i=1;i<14;i++)Line(detail,10-i*.31,tail[i-1].x,tail[i-1].y,tail[i].x,tail[i].y);
            for(int i=1;i<14;i++){
                V a=tail[i-1],b=tail[i];
                Line(Coat,Width(8.7-i*.31),a.x,a.y,b.x,b.y);
            }
            if(!outline && tabby)for(int i=3;i<13;i+=3){
                V a=tail[i],b=tail[i-1];
                Line(mark,2,a.x+(a.y-b.y)*.65,a.y-(a.x-b.x)*.65,a.x-(a.y-b.y)*.65,a.y+(a.x-b.x)*.65);
            }
        }
        void Body(){
            V a=Project(hipX,hipY,hipZ),b=Project(chestX,chestY,chestZ);
            V m=Project((hipX+chestX)*.5,(hipY+chestY)*.5+2+stride*S(phase*2),(hipZ+chestZ)*.5);
            Curve(Coat,Width(28),a,m,m,b);
            V h=Project(headX,headY,headZ);
            Line(Coat,Width(22),b.x,b.y,h.x,h.y);
            if(tabby&&!outline){
                for(int i=-1;i<=1;i++){
                    double z=i*8,t=(z+13)/26,y=hipY+(chestY-hipY)*t;
                    int side=sin>=0?-1:1;
                    V p=Project(0,y+14,z),q=Project(side*9,y+13,z-2),r=Project(side*13,y+8,z-3),s=Project(side*13,y+2+Math.Abs(i)*3,z-2);
                    Curve(mark,2.6,p,q,r,s);Curve(mark,1.3,r,s,s,Project(side*13,y-1+Math.Abs(i)*3,z-1));
                }
            }
        }
        readonly V[] paws=new V[4], joints=new V[4], roots=new V[4];
        readonly double[] impacts=new double[4];
        void SolveLeg(int i){
            bool front=i<2;
            int side=(i%2==0?1:-1),f=front?1:-1;
            double walk=phase+(side<0?Pi:0)+(front?0:Pi*.64);
            double run=phase+(front?0:Pi)+side*.37;
            double sweep=(1-gallop)*S(walk)*10+gallop*S(run)*16;
            double rise=(1-gallop)*Math.Max(0,C(walk))*9+gallop*Math.Max(0,C(run))*13;
            double y=front?chestY:hipY,z=front?chestZ:hipZ;
            double px=side*9.5,py=5+stride*rise,pz=stride*sweep*stepLength+(front?FrontZ:-16+12*sitting+lying*7);
            double t=hitTime/Math.Max(.01,hitLength);
            bool active=front && t<1 && (hit=="pawBoth" || hit==(i==0?"pawLeft":"pawRight"));
            impacts[i]=0;
            if(active){
                double up=Pulse(t,0,.24)*(1-Pulse(t,.32,.54));
                double reach=Pulse(t,.20,.51)*(1-Pulse(t,.6,1));
                py=py*(1-reach)+(5+up*30)*reach+up*22*(1-reach);
                px+=side*up*15;pz+=up*15;
                impacts[i]=Pulse(t,.385,.43)*(1-Pulse(t,.43,.69));
            }
            int bone=9+3*i;
            double blend=active?1:gaitWeight;
            px=Mix(px,pose[bone],blend);
            py=Mix(py,pose[bone+1],blend);
            pz=Mix(pz,pose[bone+2],blend);
            if(!active && stride>.001)pz+=(pose[bone+2]-f*16)*(stepLength-1)*stride;
            if(front && !active && stride<.01 && sitting<.01 && lying<.01 && stretch<.01 && !Striking && _grounded){
                px=side*9.5;py=5;pz=16;
            }
            double dz=pz-z,dy=py-y,len=Math.Max(1,Math.Sqrt(dy*dy+dz*dz));
            double bend=Math.Min(5.5,Math.Sqrt(Math.Max(0,144-len*len*.25)))*(front?-1:1);
            roots[i]=Project(side*8+(front?chestX:hipX),y,z);
            joints[i]=Project(side*10,y+dy*.5+dz/len*bend,z+dz*.5-dy/len*bend);
            paws[i]=Project(px,py,pz);
            if(active){
                // Constrain the rounded toe at impact. Both paws straddle the
                // same point on a middle click. Move the elbow with the wrist.
                double w=Pulse(t,.31,.40)*(1-Pulse(t,.64,.94));
                double tx=hit=="pawBoth"?side*4.4:-toeX;
                double ty=hit=="pawBoth"?-Math.Sqrt(PawRadius*PawRadius-4.4*4.4):-toeY;
                float dx=(float)((tx-paws[i].x)*w),dyScreen=(float)((ty-paws[i].y)*w);
                paws[i].x+=dx; paws[i].y+=dyScreen;
                joints[i].x+=dx*.55f; joints[i].y+=dyScreen*.55f;
            }
        }
        void Leg(int i){
            V a=roots[i],b=joints[i],p=paws[i];
            if(!outline)Curve(detail,12.4,b,b,b,p);
            Curve(Coat,Width(11.4),a,b,b,p);
            if(tabby&&!outline){
                double dx=p.x-b.x,dy=p.y-b.y,l=Math.Max(1,Math.Sqrt(dx*dx+dy*dy));
                for(int n=0;n<2;n++){
                    double x=b.x+dx*(.18+n*.28),y=b.y+dy*(.18+n*.28);
                    Line(mark,1.7,x-dy/l*3,y+dx/l*3,x+dy/l*1.5,y-dx/l*1.5);
                }
            }
        }
        void Head(){
            V h=Project(headX,headY,headZ);
            double yaw=Heading+turn+look+pose[62]*gaitWeight;
            double sy=S(yaw),cy=C(yaw);
            double tilt=Math.Atan2(rs*cos,rc+.64*sin*sin)+pose[61]*gaitWeight-.15*lean+.17*happy*S(clock*10)+.24*dizzy*S(clock*9);
            var saved=g.Save();
            g.TranslateTransform(h.x,h.y);
            g.RotateTransform((float)(tilt*180/Pi));
            double ear=nap*4+pose[60]*6;
            double spread=Math.Sqrt(cy*cy+.34*sy*sy);
            double offset=-2*sy;
            path.Reset();
            path.AddBezier(-19,3,-20,-4,-18,-10,(float)(offset-11*spread-4),-16);
            for(int i=-1;i<=1;i+=2){
                float x=(float)(offset+i*11*spread),y=(float)(-28+ear+pose[i<0?63:64]*12+i*sy*3+fall*4);
                if(i==1)path.AddLine((float)(offset-11*spread+5),-15,x-5,-15);
                path.AddBezier(x-5,-15,x-3,y+1,x-1,y,x,y);
                path.AddBezier(x,y,x+2,y,x+4,y+6,x+5,-15);
            }
            path.AddBezier((float)(offset+11*spread+5),-15,18,-10,20,-4,19,3);
            path.AddBezier(19,3,19,13,11,17,0,17);
            path.AddBezier(0,17,-11,17,-19,13,-19,3);path.CloseFigure();
            if(!outline){Stroke(detail,1.3);g.DrawPath(pen,path);}
            Shape(fur);
            if(!outline){
                if(tabby){
                    for(int i=-1;i<=1;i++){
                        double x=sy*9+i*4.6*cy,y=-11+Math.Abs(i)*2;
                        Line(mark,2.4,x,y,x+sy*3,y+4.4);
                        Line(mark,1.35,x+sy*3,y+4.4,x+sy*3.4,y+6.6);
                    }
                    if(Math.Abs(sy)>.29){
                        double x=-Math.Sign(sy)*12*(1-Math.Abs(sy)*.8);
                        for(int i=0;i<2;i++)Line(mark,1.7,x,3+i*3,x+sy*5,5+i*3);
                    }
                }
                double blink=Sat(1-pose[65]);
                double closed=Math.Max(nap,Math.Max(blink,Math.Max(stretch,happy)));
                for(int i=-1;i<=1;i+=2){
                    double angle=yaw+i*.43,vis=C(angle);
                    if(vis<.045)continue;
                    double x=16.95*S(angle),y=2.3+4.9*vis-call*2+pose[60]*8;
                    double rx=4.5*Math.Sqrt(vis),ry=4.15*(1-closed);
                    Color eye=tabby?Color.FromArgb(255,244,218):Gold;
                    if(dizzy>.36){
                        for(int n=-1;n<=1;n+=2)Line(eye,1.5,x-rx*.65,y-n*2.6,x+rx*.65,y+n*2.6);
                    }else if(ry<1.3){
                        Stroke(eye,1.35);g.DrawBezier(pen,(float)(x-rx), (float)y,(float)(x-rx*.5),(float)(y-2+nap*4),(float)(x+rx*.5),(float)(y-2+nap*4),(float)(x+rx),(float)y);
                    }else{
                        Oval(eye,x,y,rx,ry);
                        Oval(Ink,x+sy*.48+look*.85,y,rx*.74,ry*.76);
                    }
                }
                if(call>.04 && cy>.25)Oval(Color.LightCoral,16*sy,11,3.2*cy,call*3.8);
            }
            g.Restore(saved);
        }
        void Figure(){
            bool rear=cos<-.08;
            int far=roots[0].d<roots[1].d?0:1,near=1-far;
            if(!rear)Tail();
            if(rear)Head();
            // Draw all four limbs. Far paws remain visible below the torso.
            Leg(far); Leg(2+far);
            if(rear) Leg(near); else Leg(2+near);
            Body();
            if(rear) Leg(2+near); else Leg(near);
            if(!rear)Head();
            if(hitTime<hitLength && !rear){
                for(int i=0;i<2;i++)if(hit=="pawBoth" || hit==(i==0?"pawLeft":"pawRight")){
                    V p=paws[i],b=joints[i];
                    if(hitTime/hitLength>.09 && hitTime/hitLength<.69){
                        if(!outline)Line(detail,13,b.x,b.y,p.x,p.y);
                        Line(Coat,Width(11.4),b.x,b.y,p.x,p.y);
                    }
                }
            }
            if(rear)Tail();
        }
        void Label(string str,double x,double y,double alpha){
            brush.Color=Color.FromArgb((int)(255*Sat(alpha)),tabby?Color.SaddleBrown:Ink);
            g.DrawString(str,lettering,brush,(float)x,(float)y);
        }
        void Fx(string state,double age){
            V h=Project(headX,headY,headZ);
            double impact=Math.Max(impacts[0],impacts[1]);
            if(impact>0)for(int j=-1;j<=1;j++){
                double a=j*.84,r=3+5*(1-impact);
                Line(mark,1.7*impact,r*S(a),r*C(a),(r+4)*S(a),(r+4)*C(a));
            }
            if(nap>.05)for(int i=0;i<3;i++){
                double t=(clock*.54+i/3.0)%1;
                Label(i==0?"Z":"z",h.x+17+5*S(t*5),h.y-13-32*t,nap*S(t*Pi));
            }
            if(call>.04)Label("MEOW",h.x-17,h.y-43-4*call,call);
            if(happy>.03)for(int i=0;i<3;i++){
                double t=(age*.8+i/3.0)%1,x=h.x+24*S(t*6+i),y=h.y-22-21*t;
                Color pink=Color.FromArgb((int)(255*happy*S(Pi*t)),245,102,126);
                Line(pink,4,x-2,y,x,y+2);Line(pink,4,x+2,y,x,y+2);
            }
            if(dizzy>.03)for(int i=0;i<3;i++){
                double a=clock*6+i*Tau/3,x=h.x+23*S(a),y=h.y-30+5*C(a);
                Line(Gold,2,x-3*dizzy,y,x+3*dizzy,y);Line(Gold,2,x,y-4*dizzy,x,y+4*dizzy);
            }
            if(state=="loading")for(int i=0;i<10;i++){
                double a=clock*6+i*Tau/10;
                Oval(Color.FromArgb(35+i*24,mark),h.x+10*S(a),h.y-38-10*C(a),2,2);
            }
        }
        public void Draw(Graphics canvas,string state,double age,bool orange){
            g=canvas;tabby=orange;
            fur=orange?Color.FromArgb(242,142,49):Ink;
            mark=orange?Color.FromArgb(187,84,17):Color.FromArgb(52,51,55);
            detail=orange?Color.FromArgb(190,90,25):Color.FromArgb(65,64,67);
            g.Clear(Color.Transparent);
            if((state=="roll" || state=="meow") && !Striking){
                bank.Paint(g,orange,state=="roll",Heading, state=="roll"?RollCycle:age/1.1,originX,originY,Tuck);
                g.Flush(FlushIntention.Sync);
                return;
            }
            for(int i=0;i<5;i++)Oval(Color.FromArgb(9,0,0,0),originX+5,originY,17+12*Math.Abs(sin)+i*2,4+i*1.6);
            for(int i=0;i<4;i++)SolveLeg(i);
            outline=true;Figure();outline=false;Figure();Fx(state,age);

            g.Flush(FlushIntention.Sync);
        }
        public void Dispose(){bank.Dispose();brush.Dispose();pen.Dispose();path.Dispose();lettering.Dispose();}
    }
}

