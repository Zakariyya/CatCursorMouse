using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace CatCursorDesktop {
 internal static class Bundle154 {
  public static string Root;
  static string Hash(Stream stream){
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
  }
  static bool Valid(string file,string digest){
   if(!File.Exists(file))return false;
   using(var stream=File.OpenRead(file))return Hash(stream)==digest;
  }
  static void Prepare(bool test){
   var assembly=Assembly.GetExecutingAssembly();
   string manifest;
   using(var reader=new StreamReader(assembly.GetManifestResourceStream("contents")))manifest=reader.ReadToEnd();
   string folder;
   using(var stream=assembly.GetManifestResourceStream("contents"))folder=Hash(stream).Substring(0,20);
   Root=test?Path.Combine(Path.GetTempPath(),"CatCursor-check-"+Guid.NewGuid().ToString("N")):
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CatCursorDesktop","Runtime","v1.5.4-"+folder);
   Directory.CreateDirectory(Root);
   using(var stream=assembly.GetManifestResourceStream("runtime"))
   using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
    foreach(string row in manifest.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries)){
     string digest=row.Substring(0,64),name=row.Substring(65).TrimEnd('\r');
     string path=Path.GetFullPath(Path.Combine(Root,name));
     if(!path.StartsWith(Root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
     if(Valid(path,digest))continue;
     Directory.CreateDirectory(Path.GetDirectoryName(path));
     string pending=path+"."+Guid.NewGuid().ToString("N")+".tmp";
     try{
      using(Stream input=zip.GetEntry(name).Open())
      using(var output=File.Open(pending,FileMode.CreateNew,FileAccess.Write))input.CopyTo(output);
      if(!Valid(pending,digest))throw new InvalidDataException(name);
      if(File.Exists(path))File.Replace(pending,path,null);
      else File.Move(pending,path);
     }finally{if(File.Exists(pending))File.Delete(pending);}
    }
   }
  }
  public static bool Init(bool test){
   try{
    Prepare(test);
    if(!test)return true;
    // Without installing global hooks or replacing system pointers, require a
    // real rendered frame, the fallback animation bank and the cat sound bank.
    using(var bank=new MotionBank())
    using(var surface=new CatSurface(.7))
    using(var form=new CatOverlayForm())
    using(var engine=new WebEngine(Root)){
     var handle=form.Handle;
     var sw=Stopwatch.StartNew();
     while(sw.ElapsedMilliseconds<8000&&!engine.Failed){
      var area=new Rectangle(0,0,1280,720);
      engine.Send(sw.Elapsed.TotalSeconds,2,new Point(320,250),320,250,area,.7,false,2,area);
      if(engine.Present(surface,form,area,0)&&engine.Started&&Directory.GetFiles(Path.Combine(Root,"sounds"),"*.pcm").Length==14){
       Environment.ExitCode=0;return false;
      }
      Thread.Sleep(15);
     }
     throw new InvalidOperationException("动画引擎未返回有效画面。");
    }
   }catch(Exception e){
    Environment.ExitCode=2;
    if(!test)MessageBox.Show("启动失败，请检查本地磁盘空间与文件权限。\n"+e.Message,"Cat Cursor v1.5.4");
    return false;
   }finally{
    if(test&&Root!=null){
     try{Directory.Delete(Root,true);}catch(IOException){}
    }
   }
  }
 }
}
