using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#if CHILD
[assembly:System.Reflection.AssemblyVersion("1.8.1.0")]
class Child{
 static void Main(string[] args){
  if(File.Exists("fail"))return;
  if(args.Length==2&&args[0]=="--update-trial"){
   using(var h=EventWaitHandle.OpenExisting(@"Local\CatCursorReady-"+args[1]))h.Set();
   Thread.Sleep(1000);
  }
 }
}
#else
[assembly:System.Reflection.AssemblyVersion("1.8.0.0")]
namespace CatCursorDesktop {
 static class UpdateKey{public static string Xml;}
 class Mock:HttpMessageHandler{
  public static byte[] meta,sig,exe;
  public static string tag="v1.8.1";
  public static bool missing,redirect;
  public static int calls;
  protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel){
   calls++;
   string name=req.RequestUri.Segments[req.RequestUri.Segments.Length-1];
   var resp=new HttpResponseMessage(missing?HttpStatusCode.NotFound:HttpStatusCode.OK);
   if(redirect){
    resp.StatusCode=HttpStatusCode.Redirect;
    resp.Headers.Location=new Uri("https://example.com/data");
   }
   byte[] json=Encoding.UTF8.GetBytes("{\"tag_name\":\""+tag+"\",\"body\":\"test\"}");
   resp.Content=new ByteArrayContent(name=="latest"?json:name=="update.json"?meta:name=="update.json.sig"?sig:exe);
   return Task.FromResult(resp);
  }
 }
 class Test{
  static void Require(bool ok){if(!ok)throw new Exception("assertion failed");}
  static void Reject(Action f){try{f();}catch{return;}throw new Exception("expected rejection");}
  static void Main(string[] args){
   if(args.Length==1&&args[0]=="--rollback"){File.WriteAllText("restored","OK");return;}
   var token=CancellationToken.None;
   Require(Release.Parse("v1.10.0")>Release.Parse("v1.9.9"));
   Reject(()=>Release.Parse("v1.9.0-beta"));
   Mock.exe=File.ReadAllBytes("child.exe");
   string sha=BitConverter.ToString(SHA256.Create().ComputeHash(Mock.exe)).Replace("-","");
   string asset="{\"size\":"+Mock.exe.Length+",\"sha256\":\""+sha+"\"}";
   Mock.meta=Encoding.UTF8.GetBytes("{\"version\":\"v1.8.1\",\"System\":"+asset+",\"Standalone\":"+asset+"}");
   using(var rsa=new RSACryptoServiceProvider(3072,new CspParameters(24))){
    rsa.PersistKeyInCsp=false;
    UpdateKey.Xml=rsa.ToXmlString(false);Mock.sig=rsa.SignData(Mock.meta,"SHA256");
   }
   Mock.missing=true;Reject(()=>Release.Latest(false,token));Mock.missing=false;
   Mock.redirect=true;Reject(()=>Release.Latest(false,token));Mock.redirect=false;
   Mock.tag="v1.7.5";Require(Release.Latest(false,token)==null);
   Mock.tag="v1.8.0";Require(Release.Latest(false,token)==null);
   Mock.tag="v1.8.1";Mock.sig[0]^=1;Reject(()=>Release.Latest(false,token));Mock.sig[0]^=1;
   var r=Release.Latest(false,token);
   Require(r.Notes=="test"&&r.Flavor==(Release.HasWebView()?"System":"Standalone"));
   Require(Release.Latest(true,token).Flavor=="Standalone");
   string dir=Directory.GetCurrentDirectory();
   Mock.exe[0]^=1;Reject(()=>r.Download(dir,token,null));Mock.exe[0]^=1;
   Require(Directory.GetFiles(dir,"*.download").Length==0&&!File.Exists(r.Name));
   int percent=0;r.Download(dir,token,n=>percent=n);
   Require(percent==100&&File.Exists(r.PathName));
   int calls=Mock.calls;r.Download(dir,token,null);Require(Mock.calls==calls);
   Handoff.Pending=r;Handoff.Finish();
   Require(Handoff.Read("Active").StartsWith(r.Proof));
   Thread.Sleep(450);
   Require(Handoff.Begin(new string[0]));
   Thread.Sleep(1150);
   File.WriteAllText("fail","test");
   Handoff.Finish();
   for(int i=0;i<80&&!File.Exists("restored");i++)Thread.Sleep(50);
   Require(File.Exists("restored")&&Handoff.FailedTag=="v1.8.1"&&!Handoff.Begin(new string[0]));
   File.AppendAllText(r.Name,"bad");
   Reject(()=>Handoff.TryStart(r));
   Console.WriteLine("PASS 404, redirect, versions, signatures, flavor, tampering, download, cache, health, offline redirect and rollback");
  }
 }
}
#endif
