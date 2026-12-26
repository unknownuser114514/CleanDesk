using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
public partial class Scan{
 public bool Deep;
 public string Mode {get{return Deep?"深度扫描":"快速扫描";}}
 public readonly Stopwatch Clock=new Stopwatch();
 public long Elapsed{get{return Clock.ElapsedMilliseconds;}}
 readonly HashSet<string> verifiedParents=Set();
 readonly HashSet<string> workRoots=Set();
 int workFiles=0;long workSize=0;
 bool CheckPreview(string p){
  string parent=Path.GetDirectoryName(p);
  if(!verifiedParents.Contains(parent)){
   if(!Allowed(parent))return false;
   verifiedParents.Add(parent);
  }
  return Eq(Path.GetFullPath(p),p)&&p.IndexOf(':',2)<0&&!p.StartsWith(@"\\");
 }
 void InspectWorkBuddy(string user){
  var root=Join(user,".workbuddy");
  if(!Directory.Exists(root)||!workRoots.Add(root))return;
  try{
   if(!Allowed(user)||!Normal(root))return;
   foreach(var name in new[]{"tmp","temp","logs","cache","editor-sdk-static-cache","knowledge-upload-tmp"}){
    var path=Join(root,name);if(!Directory.Exists(path))continue;
    var q=new Stack<string>();q.Push(path);
    while(q.Count>0&&!Cancel){
     var dir=q.Pop();if(!Normal(dir))continue;
     try{foreach(var x in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
      if((x.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)continue;
      if(x is DirectoryInfo)q.Push(x.FullName);else{workSize+=((FileInfo)x).Length;workFiles++;}
     }}catch(Exception e){Gap(dir,e);}
    }
   }
  }catch(Exception e){Gap(user,e);}
 }
 static bool CacheOrLog(string p){
  return Regex.IsMatch(Leaf(p),@"(?i)^(cache|crash(es|pad|dumps?)?|temp|tmp|logs?|reports|diagnostics|debug|dumps|traces|squirreltemp)$");
 }
 void InventoryApps(string root,int depth){
  if(Cancel||!Directory.Exists(root)||!Normal(root))return;
  foreach(var app in Children(root,true)){
   if(!Normal(app)||Cancel||Eq(Leaf(app),".workbuddy")||Eq(Leaf(app),"WindowsApps"))continue;
   var fs=Children(app,false);TrackExecutables(app,fs);
   if(Directory.Exists(Join(app,Leaf(app)))&&Normal(Join(app,Leaf(app))))TrackExecutables(Join(app,Leaf(app)),Children(Join(app,Leaf(app)),false));
   if(fs.Any(x=>Eq(Path.GetExtension(x),".exe")))apps.Add(Norm(Leaf(app)));
   if(Directory.Exists(Join(app,"steamapps"))){steam.Add(app);libraries.Add(Join(app,"steamapps"));continue;}
   if(depth>1)InventoryApps(app,depth-1);
   if(CacheOrLog(app)){Walk(app);}
  }
 }
 void SmartWalk(){
  Status="定位系统、应用和游戏目录";
  foreach(string app in installRoots)if(Normal(app))TrackExecutables(app,Children(app,false));
  foreach(string s in steam)libraries.Add(Join(s,"steamapps"));
  foreach(string root in roots){
   foreach(string lib in new[]{"SteamLibrary","Steam","Games\\Steam","download\\steam","Program Files (x86)\\Steam"}){
    var p=Join(root,lib);var steamapps=Join(p,"steamapps");
    if(Directory.Exists(steamapps)&&Normal(p)){libraries.Add(steamapps);if(Directory.Exists(Join(p,"userdata")))steam.Add(p);}
   }
   foreach(string dir in new[]{"Program Files","Program Files (x86)","Games","XboxGames","download"}){
    var baseDir=Join(root,dir);
    if(Directory.Exists(baseDir)&&Normal(baseDir)){
     InventoryApps(baseDir,Eq(dir,"download")?1:2);
     if(Eq(dir,"download"))foreach(string d in Children(baseDir,true)){
      if(!Normal(d)||Eq(Leaf(d),".workbuddy"))continue;
      if(File.Exists(Join(d,"Update.exe"))||Children(d,false).Any(f=>Eq(Path.GetExtension(f),".exe")))
       foreach(string child in Children(d,true))if(Normal(child)&&CacheOrLog(child)){Walk(child);}
     }
    }
   }
  }
  foreach(var p in new[]{Local,Roam,Join(Home,@"AppData\LocalLow")})if(Directory.Exists(p))Walk(p);
  foreach(string p in new[]{Join(Home,@".codex\tmp"),Join(Home,@".codex\.tmp"),Join(Home,@".cursor\tmp"),Join(Home,@".claude\tmp")}){
   if(Directory.Exists(p)&&Normal(p)){Walk(p);}
  }
  string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),pf86=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
  foreach(string p in ruleMap.Keys.OrderBy(p=>p.Length)){
   if(Cancel)return;
   if(seen.Contains(p)||Eq(p,pf)||Eq(p,pf86)||Eq(p,Common)||Eq(p,Home)||Eq(p,Local)||Eq(p,Roam)||Under(p,Windir))continue;
   if(Under(p,Home)&&!Under(p,Local)&&!Under(p,Roam)&&!Under(p,Join(Home,@"AppData\LocalLow")))continue;
   if(!(Under(p,pf)||Under(p,pf86)||Under(p,Common)||steam.Any(s=>Under(p,s))||Under(p,Join(Home,"AppData"))))continue;
   if(libraries.Any(z=>Under(p,z))||steam.Contains(p))continue;
   try{if(Allowed(p))Walk(p);}catch(Exception e){Gap(p,e);}
  }
  foreach(var s in steam)foreach(var n in new[]{"logs","appcache\\httpcache","config\\htmlcache","dumps"}){
   var p=Join(s,n);if(Directory.Exists(p))Walk(p);
  }
 }
 bool SkipBranch(string p,string n){
  if(Deep)return false;
  if(n=="node_modules"||n==".venv"||n=="__pycache__"||n==".git"||n=="vendor"||n=="windowsapps"||n=="steamapps"||n=="system volume information"||n=="driverstore"||n=="winsxs")return true;
  if(tempRoots.Contains(p))return true;
  if(Under(p,Local)||Under(p,Roam)){
   if(n=="indexeddb"||n=="service worker"||n=="file system"||n=="extension state"||n=="local storage"||n=="session storage"||n=="extensions"||n=="gpucache-backup")return true;
   if(Regex.IsMatch(p,@"(?i)\\(WeChat Files|WeChat File|xwechat_files|FileStorage|MsgAttach|msgfile|steamapps|Package Cache|NuGet\\packages|Microsoft\\Windows\\(INetCache|Explorer)|Microsoft\\Edge\\User Data\\[^\\]+\\Extension Rules)(\\|$)"))return true;
  }
  return false;
 }
 public string ScopeText{get{return Deep?"深度模式遍历已就绪的固定磁盘，并核对桌面顶层和下载目录内的重复安装包及归档。":"快速模式只遍历应用数据、系统临时位置、规则目录和游戏残留。跳过普通下载、图库、影音和个人项目正文。自动定位 Steam 库、用户存档和标准软件位置。";}}
}
