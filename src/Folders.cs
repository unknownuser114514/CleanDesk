using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public partial class Scan {
 [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id,uint flags,IntPtr token,out IntPtr result);
 static string Known(string guid,string leaf){
  Guid id=new Guid(guid);IntPtr memory=IntPtr.Zero;
  try{
   if(SHGetKnownFolderPath(ref id,0,IntPtr.Zero,out memory)==0)return Marshal.PtrToStringUni(memory);
  }finally{if(memory!=IntPtr.Zero)Marshal.FreeCoTaskMem(memory);}
  return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),leaf);
 }
 internal static readonly string Downloads=Known("374DE290-123F-4565-9164-39C4925E467B","Downloads"),
  KnownSaved=Known("4C5C32FF-BB9D-43b0-B5B4-2D72E54EAAA4","Saved Games"),
  DesktopPath=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
 static readonly HashSet<string> fixedRoots=new HashSet<string>(DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed&&x.IsReady).Select(x=>x.Name),StringComparer.OrdinalIgnoreCase);
 internal static bool LocalFixed(string p){
  return !String.IsNullOrEmpty(p)&&p.Length>=3&&p[1]==':'&&p[2]=='\\'&&fixedRoots.Contains(p.Substring(0,3));
 }
 internal static bool DownloadRoot(string dir){
  return LocalFixed(dir)&&(Eq(dir,Downloads)||Eq(dir,DesktopPath)||extraDownloads.Contains(dir));
 }
 readonly HashSet<string> installRoots=Set();
 IEnumerable<string> Updaters(){
  var standard=new[]{Join(Local,"Programs"),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)};
  foreach(var item in new[]{
   new[]{"@genieworkbuddy-desktop-updater","WorkBuddy","WorkBuddy.exe"},
   new[]{"perfectworldarena-updater","perfectworldarena","完美世界竞技平台.exe"},
   new[]{"5eclient-updater","5EClient","5EClient.exe"},
   new[]{"ocs desktop-updater","OCS Desktop","OCS Desktop.exe"},
   new[]{"qoder-cn-updater","Qoder CN","Qoder CN.exe"},
   new[]{"qwen-updater","Qwen","Qwen.exe"}}){
   if(!File.Exists(Join(Join(Local,item[0]),"installer.exe")))continue;
   var dirs=installRoots.Concat(extraApps.Select(x=>Join(x,item[1]))).Concat(standard.Where(LocalFixed).Select(x=>Join(x,item[1]))).Distinct(CI);
   string exePath=dirs.Select(x=>Join(x,item[2])).FirstOrDefault(File.Exists);
   yield return item[0]+"|"+(exePath??"");
  }
 }
}