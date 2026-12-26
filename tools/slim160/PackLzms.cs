using System;
using System.IO;
using System.Runtime.InteropServices;
public static class PackLzms {
 [DllImport("cabinet.dll")]static extern bool CreateCompressor(int algorithm,IntPtr allocator,out IntPtr ctx);
 [DllImport("cabinet.dll")]static extern bool Compress(IntPtr ctx,byte[] input,IntPtr n,byte[] output,IntPtr len,out IntPtr written);
 [DllImport("cabinet.dll")]static extern bool CloseCompressor(IntPtr ctx);
 public static void Write(string path,Stream stream){
  IntPtr ctx;
  if(!CreateCompressor(5,IntPtr.Zero,out ctx))throw new IOException("LZMS");
  try{
   var input=File.ReadAllBytes(path);
   var output=new byte[input.Length+65536];
   IntPtr n;
   if(!Compress(ctx,input,(IntPtr)input.Length,output,(IntPtr)output.Length,out n))throw new IOException("Compress");
   stream.Write(BitConverter.GetBytes(input.Length),0,4);
   stream.Write(output,0,n.ToInt32());
  }finally{CloseCompressor(ctx);}
 }
}

