using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;

public partial class Item {
 internal string Snapshot;
}

// Files and explicitly reviewed, empty TEMP subdirectories only. Never recursive.
// Capture identity at scan time. Recheck and delete through the same exclusive handle.
internal static partial class Removal {
 [StructLayout(LayoutKind.Sequential)]
 struct FileData {
  public FileAttributes Attributes;
  public System.Runtime.InteropServices.ComTypes.FILETIME Created,Accessed,Written;
  public uint Volume,SizeHigh,SizeLow,Links,IndexHigh,IndexLow;
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileData data);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern uint GetFinalPathNameByHandle(SafeFileHandle handle,StringBuilder path,uint length,uint flags);
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool SetFileInformationByHandle(SafeFileHandle handle,int kind,ref byte deleteFile,uint size);
 static SafeFileHandle Open(string path,bool deleting,bool directory){
  const uint read=0x80000000,delete=0x10000,openExisting=3,openReparsePoint=0x00200000;
  return CreateFile(path,read|(deleting?delete:0),0,IntPtr.Zero,openExisting,openReparsePoint|(directory?0x02000000u:0u),IntPtr.Zero);
 }
 static bool Inside(string path,string root){
  return !String.IsNullOrEmpty(root)&&path.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
 }
 static bool SafePath(string p){return Scan.Allowed(p)&&!Regex.IsMatch(p,@"(?i)\\(\.ssh|\.aws|\.gnupg|\.git|\.workbuddy|system32|windowsapps|onedrive[^\\]*|dropbox|saves?|saved ?games|savegames|steamapps|userdata|backups?|recovery|vault|history|credentials|cookies|unsavedfiles|network|windows|wallet|secrets|sessions?|passwords|profile backups)(\\|$)");}
 static bool Policy(Item f){
  if(f==null||f.Info||f.Grade<0||f.Grade>2||f.Saved||Scan.Elevated)return false;
  var p=f.Location;
  if(f.Block!=null||!SafePath(p)||(f.Cold==null&&Item.IsReusable(p)))return false;
  if(f.Cold!=null)return f.Cold.Matches(f,false);
  if(f.EmptyFolder)return Scan.DisposableTemp(p,f.Stamp,true)&&Directory.Exists(p);
  if(Scan.InTemp(p))return f.Kind=="临时文件"&&Scan.DisposableTemp(p,f.Stamp,false);
  bool app=Inside(p,Scan.Local)||Inside(p,Scan.Roam)||Inside(p,Path.Combine(Scan.Home,@"AppData\LocalLow"));
  bool log=Regex.IsMatch(p,@"(?i)\.(log(\.\d+)?(\.gz)?|trace|etl|wer|dmp|mdmp|hdmp)$");
  switch(f.Kind){
   case "重复安装包":case "重复程序":case "重复归档":return f.PackagePair();
   case "安装副本":case "地图副本":return app&&!String.IsNullOrEmpty(f.Other);
   case "下载残片":return Scan.DownloadRoot(Path.GetDirectoryName(p))&&Regex.IsMatch(p,@"(?i)\.(crdownload|part)$");
   case "临时痕迹":if(f.Grade==2)return false;goto case "临时文件";
   case "临时文件":return app&&(log||Regex.IsMatch(p,@"(?i)\.(tmp|temp)$"));
   case "转储文件":case "扩展诊断":case "旧日志":case "旧诊断":case "软件残留":return app&&log;
   case "AI 中间文件":return log&&Regex.IsMatch(p,@"(?i)\\(\.codex|\.claude|\.cursor)\\(logs?|tmp)\\");
   default:return false;
  }
 }
 static string Identity(SafeFileHandle h,Item f){
  FileData d;
  if(h.IsInvalid||!GetFileInformationByHandle(h,out d)||d.Links!=1||(d.IndexLow==0&&d.IndexHigh==0))return null;
  if(((d.Attributes&FileAttributes.Directory)!=0)!=f.EmptyFolder)return null;
  if((d.Attributes&(FileAttributes.Hidden|FileAttributes.ReadOnly|FileAttributes.System|FileAttributes.ReparsePoint|FileAttributes.Offline|FileAttributes.Encrypted))!=0)return null;
  long stamp=((long)d.Written.dwHighDateTime<<32)|(uint)d.Written.dwLowDateTime;
  if(stamp!=f.Stamp.ToFileTimeUtc()||(!f.EmptyFolder&&(((long)d.SizeHigh<<32)|d.SizeLow)!=f.Bytes))return null;
  var final=new StringBuilder(1024);
  uint n=GetFinalPathNameByHandle(h,final,1024,0);
  if(n==0||n>=1024||!String.Equals(final.ToString(),@"\\?\"+f.Location,StringComparison.OrdinalIgnoreCase))return null;
  return String.Join("/",d.Volume,d.IndexHigh,d.IndexLow,d.Created.dwHighDateTime,d.Created.dwLowDateTime,f.Location);
 }
 static Item Survivor(Item f){
  var info=new FileInfo(f.Other);
  if(!info.Exists||info.Length!=f.Bytes||!SafePath(f.Other))return null;
  return new Item{Kind=f.Kind,Location=f.Other,Stamp=info.LastWriteTimeUtc,Bytes=info.Length};
 }
 internal static bool Capture(Item f){
  try{
   if(!Policy(f)||(f.EmptyFolder&&System.Linq.Enumerable.Any(Directory.EnumerateFileSystemEntries(f.Location))))return false;
   if(f.Duplicate){
    var other=Survivor(f);if(other==null)return false;
    using(var kept=Open(f.Other,false,false)){
     f.KeepSnapshot=Identity(kept,other);if(f.KeepSnapshot==null)return false;
    }
   }
   using(var h=Open(f.Location,false,f.EmptyFolder)){
    string id=Identity(h,f);
    if(id==null||f.Cold!=null&&!CacheProof.HasHeader(h))return false;
    f.Snapshot=id;return true;
   }
  }catch{return false;}
 }
 internal static bool Eligible(Item f){return f.Snapshot!=null&&Policy(f);}
 static bool SamePackage(Item f,SafeFileHandle keep,SafeFileHandle target){
  var survivor=Survivor(f);
  if(survivor==null||f.KeepSnapshot==null||Identity(keep,survivor)!=f.KeepSnapshot)return false;
  // Borrow both exclusive handles. Keep the survivor open until disposition is set.
  using(var a=new FileStream(new SafeFileHandle(keep.DangerousGetHandle(),false),FileAccess.Read))
  using(var b=new FileStream(new SafeFileHandle(target.DangerousGetHandle(),false),FileAccess.Read))
  using(var hash=SHA256.Create()){
   return a.Length==f.Bytes&&b.Length==f.Bytes&&Convert.ToBase64String(hash.ComputeHash(a))==f.PackageHash&&Convert.ToBase64String(hash.ComputeHash(b))==f.PackageHash;
  }
 }
 internal static bool DeleteVerified(Item f){
  if(!Eligible(f))return false;
  using(var keep=f.Duplicate?Open(f.Other,false,false):null)
  using(var h=Open(f.Location,true,f.EmptyFolder)){
   if(Identity(h,f)!=f.Snapshot||!Policy(f))return false;
   if(f.Cold!=null&&(!f.Cold.Matches(f,true)||!CacheProof.HasHeader(h)))return false;
   if(keep!=null&&!SamePackage(f,keep,h))return false;
   // Windows refuses FileDispositionInfo on a nonempty directory, even on a concurrent write.
   byte remove=1;
   if(!SetFileInformationByHandle(h,4,ref remove,1)){
    int error=Marshal.GetLastWin32Error();
    if(f.EmptyFolder&&error==145)return false; // ERROR_DIR_NOT_EMPTY
    throw new Win32Exception(error);
   }
  }
  f.Snapshot=null;return true;
 }
}