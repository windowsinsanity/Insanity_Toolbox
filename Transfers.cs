using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Forms=System.Windows.Forms;
using System.Globalization;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Web.Script.Serialization;
using System.Net.Http;
using System.Windows.Automation;

partial class Toolbox {

 static bool WebSource(Uri u){return u!=null&&u.IsAbsoluteUri&&u.Scheme==Uri.UriSchemeHttps&&u.UserInfo==""&&!string.IsNullOrWhiteSpace(u.Host);}
 static async Task SaveTransfer(Stream source,long? length,string target,CancellationToken cancel,Action<long> report){
  string temp=Path.Combine(Path.GetDirectoryName(target),Guid.NewGuid().ToString("N")+".part");bool own=false;
  try{
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true)){
    own=true;byte[] bytes=new byte[81920];int n;long total=0;
    while((n=await source.ReadAsync(bytes,0,bytes.Length,cancel))>0){
     await file.WriteAsync(bytes,0,n,cancel);total+=n;report(total);
    }
    if(total==0||(length.HasValue&&length.Value!=total))throw new IOException("Incomplete download.");
   }
   cancel.ThrowIfCancellationRequested();
   using(var handle=CreateFile(temp+":Zone.Identifier",0x40000000,0,IntPtr.Zero,1,0x80,IntPtr.Zero)){
    if(handle.IsInvalid)throw new IOException("The folder must support Windows download zone information. Use an NTFS Documents folder.");
    using(var stream=new FileStream(handle,FileAccess.Write)){
     byte[] mark=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");stream.Write(mark,0,mark.Length);
    }
   }
   cancel.ThrowIfCancellationRequested();File.Move(temp,target);own=false;
  }finally{if(own)try{File.Delete(temp);}catch{}}
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
}
