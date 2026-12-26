using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Threading;

public partial class Item : INotifyPropertyChanged {
 public string Kind{get;set;} public string Name{get;set;} public string Location{get;set;} public string Reason{get;set;}
 public long Bytes{get;set;} public DateTime Stamp; public bool Risk, Info, Saved; public string Origin{get;set;}
 public bool CanPick {get{return !Info&&(!TempGroup||Files.Any(f=>!f.Info));}}
 List<Item> members;
 public List<Item> Files{get{return members??(members=new List<Item>());}set{members=value;}}
 public int Count{get{return members==null?0:members.Count;}}
 public string CountLabel{get{if(Count==0)return "0";int n=Files.Count(f=>f.Pick);return n==0||n==Count?Count.ToString():n+"/"+Count;}}
 public string Size{get{return Info&&Bytes==0?"—":Format(TempGroup?SelectableBytes:Bytes);}}
 public static string Format(long b){double v=b;int i=0;while(v>=1024 && i<4){v/=1024;i++;}return v.ToString(i==0?"0":"0.##")+" "+new[]{"B","KiB","MiB","GiB","TiB"}[i];}
 public event PropertyChangedEventHandler PropertyChanged;
 bool pick;
 public bool Pick{get{return pick;}set{if(!CanPick)return;pick=value;if(PropertyChanged!=null){PropertyChanged(this,new PropertyChangedEventArgs("Pick")); PropertyChanged(this,new PropertyChangedEventArgs("CountLabel"));}}}
 public void Set(bool val){if(!CanPick)return;foreach(var f in Files) f.Pick=val; Pick=val;}
}
public partial class Scan {
 public static string Base=AppDomain.CurrentDomain.BaseDirectory;
 public static string Home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Roam=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),Docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
 static StringComparer CI=StringComparer.OrdinalIgnoreCase;
 static HashSet<string> Set(){return new HashSet<string>(CI);}
 public List<Item> Rows=new List<Item>(); public volatile bool Cancel;public volatile string Status="准备扫描";public int Errors,Dirs;
 HashSet<string> files=Set(),apps=Set(),ids=Set(),roots=Set(),exe=Set(),seen=Set(),libraries=Set(),steam=Set();
 List<string> versions=new List<string>();List<FileInfo> downloads=new List<FileInfo>();
 static string Join(string p,string q){return Path.Combine(p,q);}
 static string Leaf(string p){return Path.GetFileName(p);}
 static bool Eq(string a,string b){return CI.Equals(a,b);}
 static bool Under(string a,string b){
  if(String.IsNullOrEmpty(a)||String.IsNullOrEmpty(b))return false;
  int n=b.Length;while(n>0&&b[n-1]=='\\')n--;
  return Eq(a,b)||(a.Length>n&&a[n]=='\\'&&String.Compare(a,0,b,0,n,StringComparison.OrdinalIgnoreCase)==0);
 }
 static string Norm(string x){return Regex.Replace(x.ToLowerInvariant(),@"[^\p{L}\d]","");}
 public static bool Allowed(string p){
  if(!LocalFixed(p)||!Path.IsPathRooted(p)||!Eq(Path.GetFullPath(p),p)||Under(p,Base.TrimEnd('\\'))||p.StartsWith(@"\\")||p.IndexOf(':',2)>=0)return false;
  for(string k=p;k!=null;k=Path.GetDirectoryName(k)){
   string n=Leaf(k);
   if(Eq(n,".ssh")||Eq(n,".gnupg")||Eq(n,".aws")||Eq(n,".workbuddy")||Eq(n,".git")||Eq(n,"$Recycle.Bin")||Eq(n,"WindowsApps")||Eq(n,"System Volume Information")||Eq(n,"WinSxS")||Eq(n,"DriverStore"))return false;
   if((File.GetAttributes(k)&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)return false;
  } return true;
 }
 string[] Children(string path,bool dirs){
  if(inaccessible.Contains(path)&&causes[path]=="访问被拒绝")return new string[0];
  return EnumerateOnceMore(path,()=>dirs?Directory.GetDirectories(path):Directory.GetFiles(path));
 }
 FileInfo[] FileEntries(string path){
  return EnumerateOnceMore(path,()=>new DirectoryInfo(path).GetFiles());
 }
 static bool Normal(string path){try{return (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0;}catch{return false;}}
 public void Add(string path,string kind,string name,string reason,int age,bool risk,Func<string,bool> match=null){
  if(Cancel||(!Directory.Exists(path)&&!File.Exists(path)))return;
  try{if(!Allowed(path))return;}catch(Exception e){Gap(path,e);return;}
  var row=new Item{Kind=kind,Name=name,Location=path,Reason=reason,Risk=risk};
  var cutoff=DateTime.UtcNow.AddDays(-age);var pending=new Stack<string>();pending.Push(path);
  while(pending.Count>0&&!Cancel){
   var p=pending.Pop();bool dir=Directory.Exists(p);
   if(dir&&name=="%TEMP%")EmptyTempCandidate(p);
   if(dir&&!Eq(p,Windir))foreach(string d in Children(p,true))if(Normal(d)&&!Eq(Leaf(d),".ssh")&&!Eq(Leaf(d),".gnupg")&&!Eq(Leaf(d),".aws")&&!Eq(Leaf(d),".git")&&!Eq(Leaf(d),".workbuddy"))pending.Push(d);
   foreach(var fi in dir?FileEntries(p):new[]{new FileInfo(p)}){
    var f=fi.FullName;
    if(Cancel)break;
    try{
     if((match!=null&&!match(f))||files.Contains(f))continue;
     bool locked=(fi.Attributes&(FileAttributes.System|FileAttributes.ReadOnly))!=0;
     if((fi.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0||(locked&&age>=0)||(name!="%TEMP%"&&fi.LastWriteTimeUtc>cutoff))continue;
     var it=new Item{Info=locked,Location=f,Name=fi.Name,Bytes=fi.Length,Stamp=fi.LastWriteTimeUtc,Kind=kind,Reason=reason,Risk=risk};
     files.Add(f);row.Files.Add(it);row.Bytes+=it.Bytes;
    }catch(Exception e){Gap(f,e);}
   }
  }
  if(row.Count>0)Rows.Add(row);
 }
 void Note(string kind,string name,string path,string reason){Rows.Add(new Item{Kind=kind,Name=name,Location=path,Reason=reason,Info=true});}
 void Catalog(){
  foreach(var h in new[]{Registry.CurrentUser,Registry.LocalMachine})
   foreach(string sub in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"})
    try{using(var k=h.OpenSubKey(sub)){if(k==null)continue;foreach(string n in k.GetSubKeyNames())using(var u=k.OpenSubKey(n)){
     if(u==null)continue;
     string install=Convert.ToString(u.GetValue("InstallLocation")).Trim().Trim('"').TrimEnd('\\');if(install.Length>3&&install.Length<248&&install[1]==':'&&install.IndexOfAny(Path.GetInvalidPathChars())<0&&Directory.Exists(install)){apps.Add(Norm(Leaf(install)));if(LocalFixed(install))installRoots.Add(install);}
     apps.Add(Norm(""+u.GetValue("DisplayName"))); if(n.StartsWith("Steam App "))ids.Add(n.Substring(10));
    }}}catch{Errors++;}
  foreach(string p in new[]{""+Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",""),Join(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam")})
   if(LocalFixed(p)&&Directory.Exists(Join(p,"steamapps"))&&Normal(p))steam.Add(Path.GetFullPath(p));
 }
 static Regex aiTemp=new Regex(@"^(?:page[-_]?\d+(?:[-_]crop)?|crop[-_]?\d+|debug[-_]\d+|ocr[-_]?\d+|screenshot[-_]\d+)\.(png|jpe?g|txt)$",RegexOptions.IgnoreCase);
 static Regex ver=new Regex(@"^app-(\d+\.\d+(?:\.\d+){0,2})$",RegexOptions.IgnoreCase);
 void Walk(string root){
  Stack<string> todo=new Stack<string>();todo.Push(root);
  var fs=new List<string>();var subdirs=new List<string>();
  while(todo.Count>0&&!Cancel){
   string p=todo.Pop(),n=Leaf(p).ToLowerInvariant();
   if(!LocalFixed(p)||!seen.Add(p)||!Normal(p)||Eq(p,Base.TrimEnd('\\'))||SkipBranch(p,n))continue;
   if(++Dirs%100==0)Status=Dirs.ToString("N0")+" 个目录  ·  "+p;
   if(n==".ssh"||n==".aws"||n==".gnupg"||n=="$recycle.bin"||n==".workbuddy"||n==".git"||n=="system volume information"||n=="windowsapps"||n=="winsxs"||n=="driverstore"||n=="installer"&&Eq(Path.GetDirectoryName(p),Environment.GetFolderPath(Environment.SpecialFolder.Windows)))continue;
   if(n=="steamapps"){libraries.Add(p);if(Directory.Exists(Join(Path.GetDirectoryName(p),"userdata")))steam.Add(Path.GetDirectoryName(p));}
   for(int attempt=0;attempt<2;attempt++)try{
    ReadNames(p,fs,subdirs,false);
    if(Cancel)return;
    if(attempt==1)recovered++;
    break;
   }catch(Exception e){
    if(attempt==0&&CanRetry(p,e))continue;
    Gap(p,e);break;
   }
   TrackExecutables(p,fs);GameFolder(p,n,fs);MatchRules(p,fs);LocalDiagnostics(p,fs);
   if((Under(p,Local)||Under(p,Roam)||Under(p,low))&&
      (n=="savegames"||n=="savedgames"||n=="saves"||n=="saved games")){
    Add(p,"游戏存档",Leaf(Path.GetDirectoryName(p))+" · "+Leaf(p),
        "按目录名识别的存档线索，可能含个人数据。仅统计，不删除。",0,true);
   }
   if(ver.IsMatch(n))versions.Add(Path.GetDirectoryName(p));
   if(n=="node_modules"||n==".venv"||n=="__pycache__"||n=="vendor")continue;
   if(Deep)IndexDownloads(p,fs);
   if((n=="tmp"||n=="temp"||n=="intermediate"||n==".tmp"||n=="scratch"||n=="_tmp"||n=="debug"||n=="renders")&&Regex.IsMatch(p,@"(?i)\\(codexwork|\.codex|workbuddy-workspace|ai-work|\.claude|\.cursor|codex)(\\|$)"))
     Add(p,"AI 中间文件","任务草稿 · "+Leaf(Path.GetDirectoryName(p)),"AI 工作区的临时输出超过 7 天，按文件名推测，需核对",7,true,f=>aiTemp.IsMatch(Leaf(f))||Regex.IsMatch(Leaf(f),@"(?i)^(draft|debug|preview|render|test|page|ocr)[-_.\d]+\.(pdf|html|py|png|jpg|txt|log)$"));
   if(Under(p,Local)||Under(p,Roam)){
    if((n=="cache_data"||n=="gpucache"||n=="code cache"||n=="dawncache"||n=="grshadercache")&&!Under(p,Join(Local,"Packages")))
      Add(p,"应用缓存",Leaf(Path.GetDirectoryName(p))+" · "+Leaf(p),"浏览器或应用渲染缓存，7 天未更新，可重新生成",7,false);
    if(n=="logs"||n=="log")Add(p,"旧日志",Leaf(Path.GetDirectoryName(p)),"应用日志超过 30 天，删除后无法追溯",30,true,f=>Regex.IsMatch(f,@"\.log(?:\.\d+)?(?:\.gz)?$",RegexOptions.IgnoreCase));
   }
   if(fs.Any(f=>f.EndsWith(".crdownload",StringComparison.OrdinalIgnoreCase)||f.EndsWith(".part",StringComparison.OrdinalIgnoreCase)))
     Add(p,"下载残片","未完成的下载","超过 30 天，可能仍可续传",30,true,f=>Eq(Path.GetDirectoryName(f),p)&&(Eq(Path.GetExtension(f),".crdownload")||Eq(Path.GetExtension(f),".part")));
   if(Regex.IsMatch(p,@"(?i)\\(\.codex\\tmp|\.claude\\tmp|\.ai-tmp|codex-tmp|ai-temp|\.ai-work|\.codex-temp|\.artifacts\\tmp|workbuddy-workspace\\[^\\]+\\tmp)(\\|$)")&&fs.Any(f=>aiTemp.IsMatch(Leaf(f))))
     Add(p,"AI 中间文件","分页、截图或 OCR 草稿","任务临时目录中的已知命名，超过 7 天，需检查是否还要使用",7,true,f=>Eq(Path.GetDirectoryName(f),p)&&aiTemp.IsMatch(Leaf(f)));
   foreach(string d in subdirs)todo.Push(d);
  }
 }
 void Extras(){
  Status="核实重复安装包与历史程序记录";
  if(Deep)ComparePackages();
  var gone=Set();
  try{
   using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Compatibility Assistant\Store")){
    if(key!=null)foreach(var f in key.GetValueNames()){
     if(!Regex.IsMatch(f,@"^[A-Za-z]:\\")||!Eq(Path.GetExtension(f),".exe")||File.Exists(f))continue;
     string name=Norm(Path.GetFileNameWithoutExtension(f));
     if(name.Length>=5&&!Regex.IsMatch(name,"setup|update|install|helper|service|launch|crash|unins|windows|microsoft|driver|system|runtime|steam|google|nvidia"))gone.Add(name);
    }
   }
  }catch{Errors++;}
  foreach(var root in new[]{Local,Roam,Join(Home,@"AppData\LocalLow")}){
   foreach(var dir in Children(root,true)){
    string name=Norm(Leaf(dir));
    if(!gone.Contains(name)||LiveEvidence(name)||SeenApp(name)||apps.Any(x=>x.Contains(name))||exe.Contains(name)||!Normal(dir))continue;
    foreach(string sub in new[]{"Cache","Logs","GPUCache","Code Cache","Crashpad","Temp","CacheStorage"})
     Add(Join(dir,sub),"软件残留",Leaf(dir)+" · "+sub,"同名程序的历史路径已失效，未匹配到安装项。仅列出超过 30 天的缓存或日志",30,true);
    Note("软件残留",Leaf(dir),dir,"历史程序路径失效，可能已迁移或卸载。目录本身只作线索，不会整目录删除");
   }
  }
 }
 void Games(){
  Status="核对游戏库与存档";bool missing=false;
  foreach(string s in steam){
   string v=Join(s,@"steamapps\libraryfolders.vdf");
   try{if(File.Exists(v)&&Allowed(v)&&new FileInfo(v).Length<4194304)foreach(Match m in Regex.Matches(File.ReadAllText(v),"\"path\"\\s+\"([^\"]+)\"")){
    string p=Join(m.Groups[1].Value.Replace(@"\\",@"\"),"steamapps");if(LocalFixed(p)&&Directory.Exists(p)&&Allowed(p))libraries.Add(p);else missing=true;
   }}catch(Exception ex){Gap(v,ex);missing=true;}
  }
  foreach(string p in libraries){
   string common=Join(p,"common");var installed=Set();bool complete=true;
   foreach(var f in Children(p,false)){
    var m=Regex.Match(Leaf(f),@"^appmanifest_(\d+)\.acf$",RegexOptions.IgnoreCase);if(!m.Success)continue;
    ids.Add(m.Groups[1].Value);
    try{
     if(!Allowed(f)||new FileInfo(f).Length>8000000){complete=false;continue;}
     string manifest=File.ReadAllText(f);RecordSteamGame(m.Groups[1].Value,manifest);
     var entry=Regex.Match(manifest,"\"installdir\"\\s+\"([^\"]+)\"",RegexOptions.IgnoreCase);
     if(!entry.Success){complete=false;continue;}
     string n=entry.Groups[1].Value;installed.Add(n);apps.Add(Norm(n));
    }catch(Exception e){Gap(f,e);complete=false;}
   }
   if(!Directory.Exists(common)||!Normal(common))continue;
   foreach(var d in Children(common,true)){
    string n=Leaf(d);
    if(!Normal(d)||installed.Contains(n)||Regex.IsMatch(n,"^(Steam|Proton|Valve|Steamworks|common redistributables)",RegexOptions.IgnoreCase))continue;
    if(!Deep&&complete&&installed.Count>0&&!missing&&!seen.Contains(d))Walk(d);
    bool unknown=!complete||installed.Count==0||missing||!seen.Contains(d)||Gaps.Any(x=>Under(x,d))||binaryFolders.Any(x=>Under(x,d));
    if(unknown){apps.Add(Norm(n));continue;}
    string why="Steam 库未找到对应安装清单，目录下也没有发现 EXE。可能是移库、旧版本或卸载遗留。";
    obsoleteSteam.Add(Norm(n));
    Add(d,"游戏回放",n+" · 回放",why,0,true,f=>Regex.IsMatch(f,@"(?i)\.(rec|dem|replay|repl)$"));
    Add(d,"游戏存档",n+" · 用户数据",why,0,true,f=>Regex.IsMatch(f,@"(?i)\.(sav|save|majset|cfg|ini|json|vdf|xml|jpe?g|png|bmp|mp4|webm|mp3)$"));
    Add(d,"游戏残留",n+" · 安装目录",why,0,true);
   }
  }
  if(missing)Note("游戏提示","有 Steam 游戏库离线","libraryfolders.vdf","无法判断卸载状态，游戏文件全部只读。");
  foreach(string lib in libraries)foreach(var sub in new[]{@"workshop\content","shadercache","downloading"}){
   string p=Join(lib,sub);if(!Directory.Exists(p))continue;
   foreach(string d in Children(p,true))GameDir(d,sub);
  }
  SteamProfiles();
  foreach(string folder in new[]{KnownSaved,String.IsNullOrEmpty(Docs)?null:Join(Docs,"My Games")}){
   if(String.IsNullOrEmpty(folder)||!LocalFixed(folder)||!Directory.Exists(folder))continue;
   foreach(string game in Children(folder,true).Where(Normal))
    GameData(game,Leaf(game),"系统游戏目录");
  }
 }
 void GameDir(string p,string kind){
  string id=Leaf(p);
  if(!Regex.IsMatch(id,@"^\d+$")||ids.Contains(id)||!Normal(p))return;
  Add(p,"残留线索","Steam · "+id,"没有找到对应的安装清单。可能是云存档或暂停的下载，保留。",0,true);
 }
 void DropDiscoveryIndexes(){
  // Results and per-file verification records remain available to the review window.
  foreach(var set in new[]{seen,files,verifiedParents,binaryFolders,binaries,installedNames,packageNames,winMatches,gamePaths}){
   set.Clear();set.TrimExcess();
  }
  hits=new Dictionary<string,Hit>(CI);
  ruleMap=new Dictionary<string,List<Rule>>(CI);
  downloads.Clear();downloads.TrimExcess();versions.Clear();versions.TrimExcess();
 }
 public void Run(){
  try{RunCore();}finally{DropDiscoveryIndexes();}
  if(Cancel)return;
  Item.Apply(this);
  if(Cancel)return;
  CollectBlocks();Overview();Clock.Stop();Summary();
 }
 void RunCore(){
  Regex.CacheSize=Math.Max(Regex.CacheSize,96);
  Clock.Start();ReadStatus();ProcessEvidence();
  // Claim TEMP paths before other rules can split them across results.
  UserTempArea();if(Cancel)return;
  Catalog();ReadProfile();Past();SystemAreas();TryEngine("Winapp2",ReadRules);
  foreach(var d in DriveInfo.GetDrives())if(d.DriveType==DriveType.Fixed&&d.IsReady)roots.Add(d.RootDirectory.FullName);
  if(Deep){foreach(var p in roots)Walk(p);}else SmartWalk();if(Cancel)return;
  InspectWorkBuddy(Home);InspectProfile();
  foreach(string n in new[]{"D3DSCache",@"NVIDIA\DXCache",@"NVIDIA\GLCache",@"AMD\DxCache",@"AMD\GLCache"})
   Add(Join(Local,n),"应用缓存",n,"显卡缓存，只读统计，保留以减少重新编译",-1,false);
  foreach(string n in new[]{@"pip\Cache",@"npm-cache\_cacache",@"uv\cache"})
   Add(Join(Local,n),"应用缓存",n,"开发依赖缓存，至少 7 天未修改，只读统计",7,false);
  foreach(var dir in new[]{".codex",".claude",".cursor"})foreach(var sub in new[]{"log","logs","tmp","cache"})
   Add(Join(Join(Home,dir),sub),"AI 中间文件",dir+" · "+sub,"30 天前的日志或临时文件，不含会话和项目数据目录",30,true,f=>Regex.IsMatch(f,@"(?i)\.(log|tmp|dmp|trace)$"));
  foreach(var p in versions.Distinct(CI)){
   var ds=Children(p,true).Where(d=>ver.IsMatch(Leaf(d))).OrderByDescending(d=>new Version(Leaf(d).Substring(4))).ToList();
   if(!File.Exists(Join(p,"Update.exe")))continue;
   foreach(var d in ds.Skip(1))Add(d,"旧版本",Leaf(p)+" · "+Leaf(d),"检测到更新器和更高版本 "+Leaf(ds[0])+"，可能用于回滚，请核实",30,true);
  }
  if(!Cancel)DiscoverGameData();if(!Cancel)Games();if(!Cancel)Remnants();
  if(!Cancel)ExternalResults();
  if(!Cancel){Extras();GroupGameData();}
 }
}
