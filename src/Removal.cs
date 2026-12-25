using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32.SafeHandles;

public partial class Item {
 internal string Snapshot;
}

// Files and explicitly reviewed, empty TEMP subdirectories only. Never recursive.
// Capture identity at scan time. Recheck and delete through the same exclusive handle.
internal static class Removal {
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
 static bool Policy(Item f){
  if(f==null||f.Info||f.Grade<0||f.Grade>2||f.Saved||Scan.Elevated)return false;
  var p=f.Location;
  if(!Scan.Allowed(p)||Item.IsReusable(p)||Regex.IsMatch(p,@"(?i)\\(\.ssh|\.aws|\.gnupg|\.git|\.workbuddy|system32|windowsapps|onedrive[^\\]*|dropbox|saves?|saved ?games|savegames|steamapps|userdata|backups?|recovery|vault|history|credentials|cookies|unsavedfiles|network|windows|wallet|secrets|sessions?|passwords|profile backups)(\\|$)"))return false;
  if(f.EmptyFolder)return Scan.DisposableTemp(p,f.Stamp,true)&&Directory.Exists(p);
  if(Scan.InTemp(p))return f.Kind=="临时文件"&&Scan.DisposableTemp(p,f.Stamp,false);
  bool app=Inside(p,Scan.Local)||Inside(p,Scan.Roam)||Inside(p,Path.Combine(Scan.Home,@"AppData\LocalLow"));
  bool log=Regex.IsMatch(p,@"(?i)\.(log(\.\d+)?(\.gz)?|trace|etl|wer|dmp|mdmp|hdmp)$");
  switch(f.Kind){
   case "重复安装包":return Scan.DownloadRoot(Path.GetDirectoryName(p))&&!String.IsNullOrEmpty(f.Other)&&!String.Equals(p,f.Other,StringComparison.OrdinalIgnoreCase);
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
 internal static bool Capture(Item f){
  try{
   if(!Policy(f)||(f.EmptyFolder&&System.Linq.Enumerable.Any(Directory.EnumerateFileSystemEntries(f.Location))))return false;
   using(var h=Open(f.Location,false,f.EmptyFolder))return (f.Snapshot=Identity(h,f))!=null;
  }catch{return false;}
 }
 internal static bool Eligible(Item f){return f.Snapshot!=null&&Policy(f);}
 internal static bool DeleteVerified(Item f){
  if(!Eligible(f))return false;
  using(var h=Open(f.Location,true,f.EmptyFolder)){
   if(Identity(h,f)!=f.Snapshot||!Policy(f))return false;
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