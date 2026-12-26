using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

public partial class Item {
 internal CacheProof Cold;
}

// An old file is insufficient. Require a dedicated cache with a quiet index.
internal sealed class CacheProof {
 internal string Dir,Kind;
 internal DateTime Index,Real;
 internal int Days;
 static readonly Regex pathShape=new Regex(@"(?i)\\(?:cache\\cache_data|code cache\\(?:js|wasm))$",RegexOptions.Compiled);
 static readonly Regex excluded=new Regex(@"(?i)\\(service worker|cacheStorage|indexeddb|network|cookies|history|local storage|session storage|webstorage|extensions|extension state|packages|credentials|wallet|backups?|saves?|saved|savegames|restore|steamapps|userdata|\.git|\.aws|\.codex|\.workbuddy|onedrive[^\\]*|dropbox|recovery|windows|offline|temp|tmp|sessions?|unsavedfiles|vault|documents|projects|file system)(\\|$)",RegexOptions.Compiled);
 internal static readonly Regex Entry=new Regex("^[0-9a-fA-F]{16}_0$",RegexOptions.Compiled);
 internal static bool Shape(string d){
  return d!=null&&pathShape.IsMatch(d)&&!excluded.IsMatch(d)&&
   new[]{Scan.Local,Scan.Roam}.Any(r=>!String.IsNullOrEmpty(r)&&d.StartsWith(r.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase));
 }
 static DateTime Marker(string p){
  var info=new FileInfo(p);
  if(!info.Exists||!Scan.Allowed(p)||info.Length<8||(info.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReadOnly))!=0)
   throw new IOException();
  return info.LastWriteTimeUtc;
 }
 internal static CacheProof Probe(string d,int days){
  if(!Shape(d)||days<30||days>365)return null;
  try{
   var stamp=DateTime.UtcNow.AddDays(-7);
   if(Scan.InTemp(d))return null;
   var index=Path.Combine(d,"index");var real=Path.Combine(d,@"index-dir\the-real-index");
   if(!Scan.Allowed(d)||Directory.GetLastWriteTimeUtc(d)>stamp)return null;
   DateTime a=Marker(index),b=Marker(real);
   if(a>stamp||b>stamp||!Scan.Available(index)||!Scan.Available(real))return null;
   return new CacheProof{Dir=d,Days=days,Index=a,Real=b,Kind=d.EndsWith("cache_data",StringComparison.OrdinalIgnoreCase)?"旧网页缓存":"旧代码缓存"};
  }catch{return null;}
 }
 internal bool Matches(Item f,bool final){
  try{
   if(!Entry.IsMatch(f.Name)||!String.Equals(Path.Combine(Dir,f.Name),f.Location,StringComparison.OrdinalIgnoreCase)
       ||f.Bytes<48||f.Stamp>DateTime.UtcNow.AddDays(-Days)||f.Saved||f.Info||f.Grade!=2||f.Kind!=Kind)return false;
   string stem=f.Location.Substring(0,f.Location.Length-1);
   if(File.Exists(stem+"1")||File.Exists(stem+"s"))return false;
   if(!final)return true;
   var index=Path.Combine(Dir,"index");var real=Path.Combine(Dir,@"index-dir\the-real-index");
   return Shape(Dir)&&Marker(index)==Index&&Marker(real)==Real&&Scan.Available(index)&&Scan.Available(real);
  }catch{return false;}
 }
 // Only the eight-byte Chromium simple-cache signature is inspected.
 [DllImport("kernel32.dll",SetLastError=true)]
 static extern bool ReadFile(SafeFileHandle handle,out ulong data,uint bytes,out uint read,IntPtr overlap);
 internal static bool ReadHeader(SafeFileHandle handle,out ulong value){
  uint count;return ReadFile(handle,out value,8,out count,IntPtr.Zero)&&count==8;
 }
 internal static bool HasHeader(SafeFileHandle handle){
  uint count;ulong data;
  return ReadFile(handle,out data,8,out count,IntPtr.Zero)&&count==8&&data==0xfcfb6d1ba7725c30UL;
 }
}

public partial class Scan {
 internal int CacheDays=90,ShaderLimit=20,DownloadDepth=3;
 readonly Dictionary<string,CacheProof> cacheChecks=new Dictionary<string,CacheProof>(CI);
 readonly HashSet<string> running=Set();
 readonly Dictionary<string,string> processLabels=new Dictionary<string,string>(CI);
 bool processCheck;
 internal void ProcessEvidence(){
  processCheck=false;running.Clear();processLabels.Clear();
  try{
   foreach(var p in Process.GetProcesses())using(p){
    try{string name=p.ProcessName,n=Norm(name);if(n.Length>=3){running.Add(n);processLabels[n]=name;}}catch{}
   }
   processCheck=true;
  }catch{EngineLines.Add("无法核对正在运行的程序，旧缓存只读。");}
 }
 internal bool InUse(string d){return ProcessMatch(d)!=null;}
 internal string ProcessMatch(string d){
  if(!processCheck)return "进程状态未知";
  foreach(string part in d.Split('\\')){
   var key=Norm(part);
   if(key.Length<3||key=="cache"||key=="user"||key=="local"||key=="appdata")continue;
   string match=running.Contains(key)?key:key=="edge"&&running.Contains("msedge")?"msedge":key=="ebwebview"&&running.Contains("msedgewebview2")?"msedgewebview2":null;
   if(match!=null){
    string label;
    return (processLabels.TryGetValue(match,out label)?label:match)+".exe";
   }
  }
  return null;
 }
 internal CacheProof ColdEntry(Item f){
  if(CacheDays==0||f.Stamp>DateTime.UtcNow.AddDays(-CacheDays)||!CacheProof.Entry.IsMatch(f.Name))return null;
  string dir=Path.GetDirectoryName(f.Location);
  CacheProof proof;
  if(!cacheChecks.TryGetValue(dir,out proof)){
   proof=CacheProof.Shape(dir)&&!InUse(dir)?CacheProof.Probe(dir,CacheDays):null;
   cacheChecks[dir]=proof;
  }
  return proof;
 }
 internal bool ReadLimit(string role,string value){
  int n;
  if(role=="cacheDays"){CacheDays=Int32.TryParse(value,out n)&&n>=30&&n<=365?n:0;return true;}
  if(role=="shaderGiB"){if(Int32.TryParse(value,out n)&&n>=1&&n<=256)ShaderLimit=n;return true;}
  if(role=="downloadDepth"){if(Int32.TryParse(value,out n)&&n>=0&&n<=5)DownloadDepth=n;return true;}
  return false;
 }
}
