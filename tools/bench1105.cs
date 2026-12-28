class Compare {
 static double Time(Action<int> scan){
  for(int n=0;n<100;n++)scan(n);
  var times=new double[5];
  for(int k=0;k<times.Length;k++){
   var sw=Stopwatch.StartNew();
   for(int n=0;n<600;n++)scan(n+100+k*600);
   times[k]=sw.Elapsed.TotalMilliseconds*1000/600;
  }
  Array.Sort(times);return times[2];
 }
 static void Main(string[] args){
  var bar=new Rectangle(0,1050,1920,30);
  using(var image=new Bitmap(1920,30)){
   using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(32,32,32));
   using(var changed=new Bitmap(image)){
    using(var g=Graphics.FromImage(changed))g.FillRectangle(Brushes.White,1684,7,4,4);
    foreach(bool moving in new[]{false,true}){
     var old=new Before.Detector();var next=new After.Detector();
     var t1=Time(n=>old.Sample(moving&&n%4==0?changed:image,bar,Point.Empty,n*160L));
     var t2=Time(n=>next.Sample(moving&&n%4==0?changed:image,bar,Point.Empty,n*160L));
     Console.WriteLine("{0} us/sample: {1:F2} -> {2:F2}, {3:F2}x",moving?"patch":"static",t1,t2,t1/t2);
    }
   }
   if(args.Length==0)return;
   using(var source=new Bitmap(args[0]))
   using(var g=Graphics.FromImage(image))g.DrawImageUnscaled(source,0,-46);
   foreach(int size in new[]{0,4,16}){
    var d=new After.Detector();
    using(var alt=new Bitmap(image)){
     if(size>0)using(var g=Graphics.FromImage(alt))using(var brush=new SolidBrush(Color.FromArgb(32,32,32)))g.FillRectangle(brush,1700-size,7,size,size);
     for(int i=0;i<5;i++)foreach(var h in d.Sample(i%2==1?alt:image,bar,Point.Empty,i*160L))
      Console.WriteLine("size={0} frame={1} x={2} steady={3}",size,i,h.Pos.X,h.Steady);
    }
   }
  }
 }
}
