using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Diagnostics;
using System.Threading;
using System.Drawing;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CatCursorDesktop {
 internal sealed class Release {
  internal const string Repo="Zakariyya/CatCursorMouse";
  internal static readonly Version Current=Parse("v"+Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
  internal static Version Parse(string tag){
   if(tag==null||!Regex.IsMatch(tag,@"\Av(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\z"))throw new InvalidDataException("版本号不正确");
   return new Version(tag.Substring(1));
  }
  public sealed class Info {
   public string tag_name{get;set;}
   public bool draft{get;set;}
   public bool prerelease{get;set;}
   public string body{get;set;}
  }
  public sealed class Asset {
   public int size{get;set;}
   public string sha256{get;set;}
  }
  public sealed class Manifest {
   public string version{get;set;}
   public Asset System{get;set;}
   public Asset Standalone{get;set;}
  }
  internal string Tag,Flavor,Notes,Proof,PathName;
  internal Asset FileInfo;
  internal string Name{get{return "CatCursor-"+Tag+"-"+Flavor+".exe";}}
  internal string BaseUrl{get{return "https://github.com/"+Repo+"/releases/download/"+Tag+"/";}}
  internal static bool HasWebView(){
   try{
    using(var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,RegistryView.Registry32))
    foreach(var hive in new[]{Registry.CurrentUser,machine}){
     using(var clients=hive.OpenSubKey(@"Software\Microsoft\EdgeUpdate\Clients")){
      if(clients==null)continue;
      foreach(string name in clients.GetSubKeyNames())using(var client=clients.OpenSubKey(name)){
       if(client==null)continue;
       Version v;
       if(Convert.ToString(client.GetValue("name")).IndexOf("WebView2",StringComparison.OrdinalIgnoreCase)>=0 &&
        Version.TryParse(client.GetValue("pv") as string,out v)&&v.Major>=120)return true;
      }
     }
    }
   }catch(Exception e){Trace.WriteLine(e);}
   return false;
  }
  internal static Release Signed(byte[] json,byte[] sig,string tag,string flavor){
   if(json.Length>16384||sig.Length!=384||!(flavor=="System"||flavor=="Standalone"))throw new InvalidDataException("清单格式错误");
   using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){
    rsa.PersistKeyInCsp=false;
    rsa.FromXmlString(UpdateKey.Xml);
    if(!rsa.VerifyData(json,"SHA256",sig))throw new InvalidDataException("更新签名无效");
   }
   Manifest m=new JavaScriptSerializer().Deserialize<Manifest>(Encoding.UTF8.GetString(json));
   if(m.version!=tag||Parse(tag)<=Current)throw new InvalidDataException("更新版本不符");
   var a=flavor=="System"?m.System:m.Standalone;
   if(a==null||a.size<=0||a.size>128*1024*1024||!Regex.IsMatch(a.sha256??"",@"\A[0-9a-fA-F]{64}\z"))throw new InvalidDataException("发布文件信息不完整");
   return new Release{Tag=tag,Flavor=flavor,FileInfo=a,
    Proof=tag+"|"+flavor+"|"+Convert.ToBase64String(json)+"|"+Convert.ToBase64String(sig)};
  }
  // Restrict both the initial request and every redirect to GitHub over HTTPS.
  static readonly HttpClient client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=Timeout.InfiniteTimeSpan};
  static void Read(string url,Stream dest,int limit,CancellationToken cancel,Action<int> progress){
   Uri uri=new Uri(url);
   for(int redirects=0;redirects<5;redirects++){
    if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
      !(uri.Host=="api.github.com"||uri.Host=="github.com"||uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com"))
     throw new InvalidDataException("下载地址不可信");
    using(var req=new HttpRequestMessage(HttpMethod.Get,uri)){
     req.Headers.UserAgent.ParseAdd("CatCursor/"+Current);
     using(var res=client.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,cancel).GetAwaiter().GetResult()){
      if((int)res.StatusCode>=300&&(int)res.StatusCode<400&&res.Headers.Location!=null){
       uri=new Uri(uri,res.Headers.Location);continue;
      }
      if(res.StatusCode==HttpStatusCode.NotFound)throw new InvalidOperationException("无法访问发行源（404），可能尚未公开或缺少发布文件");
      res.EnsureSuccessStatusCode();
      using(var stream=res.Content.ReadAsStreamAsync().GetAwaiter().GetResult())
      using(cancel.Register(()=>stream.Dispose())){
       byte[] buf=new byte[65536];int n,total=0;
       while((n=stream.Read(buf,0,buf.Length))>0){
        cancel.ThrowIfCancellationRequested();
        total+=n;if(total>limit)throw new InvalidDataException("更新文件过大");
        dest.Write(buf,0,n);
        if(progress!=null)progress((int)(100L*total/limit));
       }
       return;
      }
     }
    }
   }
   throw new InvalidDataException("重定向次数过多");
  }
  static byte[] Get(string url,int limit,CancellationToken token){
   using(var b=new MemoryStream()){Read(url,b,limit,token,null);return b.ToArray();}
  }
  internal static Release Latest(bool standalone,CancellationToken token){
   ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
   var info=new JavaScriptSerializer().Deserialize<Info>(Encoding.UTF8.GetString(Get("https://api.github.com/repos/"+Repo+"/releases/latest",1048576,token)));
   if(info.draft||info.prerelease||Parse(info.tag_name)<=Current)return null;
   string root=new Release{Tag=info.tag_name}.BaseUrl;
   var r=Signed(Get(root+"update.json",16384,token),Get(root+"update.json.sig",512,token),info.tag_name,standalone||!HasWebView()?"Standalone":"System");
   r.Notes=info.body??"";
   return r;
  }
  // Hold a read-only file lease through Process.Start to prevent a replacement
  // between the digest check and Windows loading the executable.
  internal FileStream Verified(string file){
   var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read);
   try{
    using(var hash=SHA256.Create()){
     if(stream.Length!=FileInfo.size||!String.Equals(BitConverter.ToString(hash.ComputeHash(stream)).Replace("-",""),FileInfo.sha256,StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException("文件校验失败，请重新下载");
    }
    if(AssemblyName.GetAssemblyName(file).Version.ToString(3)!=Tag.Substring(1))throw new InvalidDataException("程序版本与清单不符");
    return stream;
   }catch{stream.Dispose();throw;}
  }
  internal void Download(string dir,CancellationToken token,Action<int> progress){
   string dest=Path.Combine(dir,Name);
   if(!File.Exists(dest)){
    string tmp=dest+"."+Guid.NewGuid().ToString("N")+".download";
    using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
     try{Read(BaseUrl+Name,stream,FileInfo.size,token,progress);stream.Flush(true);}
     catch{stream.Dispose();File.Delete(tmp);throw;}
    }
    try{
     using(Verified(tmp)){}
     token.ThrowIfCancellationRequested();
     File.Move(tmp,dest);
    }finally{if(File.Exists(tmp))File.Delete(tmp);}
   }
   using(Verified(dest)){}
   PathName=dest;
  }
 }
}

namespace CatCursorDesktop {
 internal static class Handoff {
  const string Key=@"HKEY_CURRENT_USER\Software\CatCursorDesktop\Updates";
  internal static Release Pending;
  internal static string Read(string name){
   try{return Registry.GetValue(Key,name,"") as string??"";}catch{return "";}
  }
  internal static void Save(string name,string value){
   try{Registry.SetValue(Key,name,value);}catch(Exception e){Trace.WriteLine(e);}
  }
  internal static string FailedTag{get{return Read("Failed");}}
  static string Signal;
  internal static bool Trial{get{return Signal!=null;}}
  internal static bool Begin(string[] args){
   if(args.Length==2&&args[0]=="--update-trial"&&Regex.IsMatch(args[1],"^[a-f0-9]{32}$")){
    Signal=@"Local\CatCursorReady-"+args[1];return false;
   }
   if(args.Length!=0&&!(args.Length==1&&args[0]=="--settings"))return false;
   try{
    // Never launch an arbitrary path from preferences. Recheck the signed
    // release, the exact file name and the digest even when offline.
    string[] p=Read("Active").Split('|');
    if(p.Length!=5||p[0]==FailedTag||Release.Parse(p[0])<=Release.Current)return false;
    Release r=Release.Signed(Convert.FromBase64String(p[2]),Convert.FromBase64String(p[3]),p[0],p[1]);
    string dir=p[4];
    if(!Regex.IsMatch(dir,@"^[A-Za-z]:[\\/]")||!Directory.Exists(dir))return false;
    string file=Path.Combine(dir,r.Name);
    using(r.Verified(file))using(Start(file,args.Length==0?"":"--settings"))return true;
   }catch(Exception e){Trace.WriteLine(e);return false;}
  }
  static Process Start(string path,string args){
   return Process.Start(new ProcessStartInfo(path,args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)});
  }
  internal static void Ready(){
   if(!Trial)return;
   try{using(var h=EventWaitHandle.OpenExisting(Signal))h.Set();}
   catch(Exception e){Trace.WriteLine(e);}
   Signal=null;
  }
  internal static bool TryStart(Release r){
   string id=Guid.NewGuid().ToString("N");
   using(var h=new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\CatCursorReady-"+id))
   using(var lease=r.Verified(r.PathName))
   using(var child=Start(r.PathName,"--update-trial "+id)){
    for(int i=0;i<350;i++){
     if(h.WaitOne(100))return !child.WaitForExit(700);
     if(child.HasExited)return false;
    }
    // Only the child created for this trial can be stopped on a hang.
    if(!child.HasExited){child.Kill();child.WaitForExit(3000);}
    return false;
   }
  }
  internal static void Finish(){
   var r=Pending;if(r==null)return;
   bool ok=false;
   try{ok=TryStart(r);}catch(Exception e){Trace.WriteLine(e);}
   if(!ok){
    Save("Failed",r.Tag);
    try{using(Start(Application.ExecutablePath,"--rollback")){}}
    catch{MessageBox.Show("新版启动失败，请重新打开原版本。","桌面猫咪");}
    return;
   }
   Save("Active",r.Proof+"|"+Path.GetDirectoryName(r.PathName));Save("Failed","");
   try{
    using(var run=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)){
     if(run!=null&&run.GetValue("CatCursorDesktop")!=null)
      run.SetValue("CatCursorDesktop","\""+r.PathName+"\"");
    }
   }catch(Exception e){Trace.WriteLine(e);}
  }
 }
 partial class CatAppContext {
  readonly System.Collections.Concurrent.ConcurrentQueue<Action> updateEvents=new System.Collections.Concurrent.ConcurrentQueue<Action>();
  Release release;
  bool standalone=Handoff.Read("Standalone")=="1";
  bool busy,chooseFolder,updateDialog;
  CancellationTokenSource request;
  string updateText="尚未检查",folder=Path.GetDirectoryName(Application.ExecutablePath);
  int progress=-1;
  long checkDue=2000,installDue;
  void Background(int seconds,Action<CancellationToken> work,Action done){
   if(busy)return;
   busy=true;progress=-1;
   var cts=request=new CancellationTokenSource(TimeSpan.FromSeconds(seconds));
   ThreadPool.QueueUserWorkItem(delegate{
    try{
     work(cts.Token);
     updateEvents.Enqueue(()=>{busy=false;progress=-1;request=null;cts.Dispose();done();});
    }catch(Exception ex){
     bool timeout=cts.IsCancellationRequested;
     updateEvents.Enqueue(()=>{
      busy=false;progress=-1;request=null;cts.Dispose();
      chooseFolder=ex is UnauthorizedAccessException||ex is IOException&&release!=null;
      updateText=timeout?"连接超时，请稍后重试":chooseFolder?"文件夹不可写或文件被占用，请选择其他位置":
       ex is InvalidDataException||ex is InvalidOperationException?ex.Message:"更新失败，请检查网络后重试";
     });
    }
   });
  }
  void CheckUpdates(){
   if(busy)return;
   checkDue=clock.ElapsedMilliseconds+43200000;
   updateText="正在检查更新…";chooseFolder=false;
   Release next=null;bool full=standalone;
   Background(8,token=>next=Release.Latest(full,token),()=>{
    if(full!=standalone){checkDue=0;return;}
    release=next;
    if(next==null){updateText="已是最新正式版";return;}
    bool failed=next.Tag==Handoff.FailedTag;
    updateText=failed?"此版本上次启动失败，可手动重试":"发现新版本 "+next.Tag;
    if(!failed)DownloadUpdate();
   });
  }
  void DownloadUpdate(){
   if(busy||release==null)return;
   if(folder.StartsWith(@"\\")||folder.Contains("|"))chooseFolder=true;
   if(chooseFolder){
    using(var dialog=new FolderBrowserDialog{Description="请选择保存新版桌面猫咪的本地文件夹",SelectedPath=folder}){
     if(dialog.ShowDialog()!=DialogResult.OK)return;
     if(dialog.SelectedPath.StartsWith(@"\\")||dialog.SelectedPath.Contains("|"))return;
     folder=dialog.SelectedPath;
    }
   }
   chooseFolder=false;updateText="正在下载并校验…";
   var current=release;
   Background(300,token=>current.Download(folder,token,n=>Interlocked.Exchange(ref progress,n)),()=>{
    updateText="校验通过，可以更新";installDue=clock.ElapsedMilliseconds+10000;
   });
  }
  void InstallUpdate(){
   if(release==null||release.PathName==null||busy)return;
   if(dragging||(yarn!=null&&yarn.Capture))return;
   try{using(release.Verified(release.PathName)){}}
   catch{updateText="新版文件已变更，请重新下载";release.PathName=null;chooseFolder=true;return;}
   Handoff.Pending=release;
   Running=false;
  }
  [System.Runtime.InteropServices.DllImport("user32.dll")]
  static extern bool GetLastInputInfo(ref InputStamp stamp);
  struct InputStamp{public int size;public uint time;}
  static bool Quiet(){
   var i=new InputStamp{size=8};
   return GetLastInputInfo(ref i)&&unchecked((uint)Environment.TickCount-i.time)>=10000;
  }
  void TickUpdates(){
   if(Handoff.Trial){
    if(_web==null){Running=false;return;}
    if(_web.Started&&_web.Count>=5)Handoff.Ready();
    return;
   }
   Action callback;
   while(updateEvents.TryDequeue(out callback))callback();
   long now=clock.ElapsedMilliseconds;
   if(!busy&&now>=checkDue)CheckUpdates();
   if(dashboard!=null&&dashboard.Visible)dashboard.UpdateBadge();
   if(release==null||busy||release.PathName==null||
      now<installDue||updateDialog||
      dashboard!=null&&dashboard.Visible||dragging||Control.MouseButtons!=MouseButtons.None)return;
   installDue=now+1200;
   if(Quiet()&&release.Tag!=Handoff.FailedTag&&!MediaGuard.Fullscreen())InstallUpdate();
  }
 }
}
