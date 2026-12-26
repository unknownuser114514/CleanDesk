using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public partial class Scan {
 public List<string> Gaps=new List<string>();
 public string Report="";
 static readonly string Windir=Environment.GetFolderPath(Environment.SpecialFolder.Windows), Common=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
 HashSet<string> binaryFolders=Set(),obsoleteSteam=Set(),binaries=Set(),installedNames=Set(),inaccessible=Set();
 Dictionary<string,string> targets=new Dictionary<string,string>(CI);
 HashSet<string> tempRoots=Set();
 Dictionary<string,string> causes=new Dictionary<string,string>(CI);
 public int Denied{get{return causes.Values.Count(x=>x=="访问被拒绝");}}
 void Gap(string p,Exception e=null){
  causes[p]=Busy(e)?"文件占用":e is UnauthorizedAccessException?"访问被拒绝":e is PathTooLongException?"路径过长":e is DirectoryNotFoundException||e is FileNotFoundException?"文件已变动":e==null?"无法读取":e.GetType().Name;
  Errors++;
  if(inaccessible.Add(p))Gaps.Add(p);
 }
 public static bool Available(string p){
  try{using(var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.None)){return true;}}catch{return false;}
 }
 void Inventory(string path,string kind,string title,string reason,Func<string,bool> match=null){
  if(String.IsNullOrEmpty(path)||Cancel)return;
  try{path=Path.GetFullPath(path).TrimEnd('\\');if(path.Length<=3)return;
   if(!Allowed(path))return;
  }catch(DirectoryNotFoundException){return;}catch(FileNotFoundException){return;}catch(Exception e){Gap(path,e);return;}
  targets[path]=title;
  if(kind=="临时文件")tempRoots.Add(path);
  Add(path,kind,title,reason,-1,true,match);
 }
 void SystemAreas(){
  Status="核对用户临时目录与系统清理位置";
  string fallback=Join(Local,"Temp");
  if(!tempRoots.Contains(fallback))Inventory(fallback,"临时文件","本地临时区","应用临时目录");
  string t=Path.GetTempPath().TrimEnd('\\');
  if(!tempRoots.Contains(t)&&Regex.IsMatch(Leaf(t),"^(temp|tmp)$",RegexOptions.IgnoreCase))Inventory(t,"临时文件","应用 TMP","应用临时目录");
  Inventory(Join(Windir,"Temp"),"临时文件","Windows Temp","Windows 系统临时目录");
  Inventory(Join(Windir,"SystemTemp"),"临时文件","Windows SystemTemp","系统服务临时目录");
  Inventory(Join(Local,"SquirrelTemp"),"临时文件","SquirrelTemp","应用更新器临时目录");
  foreach(string d in new[]{@"Logs",@"System32\LogFiles",@"Minidump",@"LiveKernelReports",@"Panther",@"SoftwareDistribution\Download",@"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache"})
   Inventory(Join(Windir,d),"系统管理","Windows · "+d,"系统管理的安装、更新或诊断目录。这里统计可读文件的逻辑大小，不等同于 Windows 建议清理量。");
  Inventory(Windir,"系统管理","系统转储和安装日志","系统根目录中的崩溃转储与安装记录",f=>Eq(Path.GetDirectoryName(f),Windir)&&Regex.IsMatch(Leaf(f),@"(?i)^(.*\.dmp|setup.*\.(log|old)|setuplog\.txt|winnt32\.log)$"));
  foreach(string d in new[]{@"Microsoft\Windows\WER",@"Microsoft\WDF",@"Microsoft\Windows\DeliveryOptimization\Cache"})
   Inventory(Join(Common,d),"系统管理",d,"Windows 诊断或更新服务管理的位置");
  Inventory(Join(Local,@"Microsoft\Windows\TaskManager\LiveKernelDumps"),"系统管理","任务管理器内核转储","系统诊断快照");
  Inventory(Join(Local,@"Microsoft\Windows\Explorer"),"系统管理","缩略图与图标索引","Windows 资源管理器缓存",f=>Regex.IsMatch(Leaf(f),@"(?i)^(thumbcache|iconcache).*\.db$"));
  Inventory(Join(Local,@"Microsoft\Windows\INetCache"),"系统管理","Windows 网络缓存","供系统和应用复用的网络资源");
  Inventory(Join(Local,"CrashDumps"),"转储文件","用户崩溃转储","软件异常退出时生成的故障现场",f=>Eq(Path.GetExtension(f),".dmp"));
  string packages=Join(Local,"Packages");
  if(Directory.Exists(packages))foreach(string d in Children(packages,true))if(Normal(d)){
   var p=Join(d,"TempState");if(Directory.Exists(p))Inventory(p,"临时文件","应用临时区 · "+Leaf(d).Split('_')[0],"商店应用 TempState");
  }
 }
 void TrackExecutables(string p,IList<string> fs){
  foreach(string f in fs)if(f.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
   string leaf=Norm(Path.GetFileNameWithoutExtension(f));
   if(leaf.Length>2)binaries.Add(leaf);
   binaryFolders.Add(p);exe.Add(Norm(Leaf(p)));
  }
 }
 void InstalledEvidence(){
  foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Join(Local,"Programs"),Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),Join(Local,"Packages")}){
   if(!Directory.Exists(root))continue;
   foreach(string x in Children(root,true))installedNames.Add(Norm(Leaf(x)));
  }
  foreach(var a in apps)installedNames.Add(a);
  foreach(var a in exe)installedNames.Add(a);
  foreach(var a in binaries)installedNames.Add(a);
 }
 bool SeenApp(params string[] tags){
  foreach(string tag in tags){
   var k=Norm(tag);if(k.Length<3)continue;
   if(installedNames.Contains(k)||installedNames.Any(v=>v.StartsWith(k)&&k.Length>=4))return true;
  }
  return false;
 }
 void GameExtras(){
  foreach(string dir in Children(Local,true)){
   if(!Normal(dir))continue;
   string title=Leaf(dir),n=Norm(title);
   if(n.Length<4||!obsoleteSteam.Contains(n))continue;
   bool present=installedNames.Contains(n)||(n=="battlefieldv"&&(ids.Contains("1238810")||binaries.Contains("bfv")||installedNames.Contains("battlefield5")));
   foreach(string sub in new[]{"shaders","shadercache","shader_cache","PipelineCaches"}){
    string p=Join(dir,sub);if(!Directory.Exists(p))continue;
    Add(p,present?"游戏组件":"游戏缓存",title+" · 专属着色器",present?"仍有其他安装证据，保留该游戏的着色器。":"同名 Steam 目录缺少安装清单和 EXE，未匹配其他同名安装项。可能还存在另一平台的版本。",-1,true,f=>Regex.IsMatch(f,@"(?i)\.(cache|shadercache|bin|upipelinecache|shaders)$"));
   }
  }
  foreach(string sub in new[]{@"r6s",@"r6siege",@"Rainbow Six - Siege"})
   Add(Join(Local,@"Ubisoft\"+sub),"游戏组件","彩虹六号 · "+sub,"即使 Steam 已卸载，本地还有独立运行组件。未能排除 Ubisoft Connect 仍在使用。",0,true);
  string patch=Join(Common,@"Ubisoft\Ubisoft Game Launcher\patch");
  if(Directory.Exists(patch)&&Normal(patch)){
   int current=0;
   foreach(string root in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)}){
    string v=Join(root,@"Ubisoft\Ubisoft Game Launcher\version.txt");
    try{if(File.Exists(v)&&Allowed(v)&&new FileInfo(v).Length<128&&Int32.TryParse(File.ReadAllText(v).Trim(),out current)&&current>0)break;}catch(Exception e){Gap(v,e);}
   }
   var batches=new Dictionary<string,int>(CI);
   foreach(string p in Children(patch,true)){
    int b;if(Int32.TryParse(Leaf(p),out b)&&b>0&&Normal(p))batches[p]=b;
   }
   highestPatch=batches.Values.DefaultIfEmpty(0).Max();
   foreach(var entry in batches.OrderByDescending(x=>x.Value))PatchHint(entry.Key,entry.Value,current);
  }
 }
 void Remnants(){
  Status="核对卸载记录、主程序、应用数据与注册表";
  LoadEvidence();InstalledEvidence();
  GameExtras();
  string low=Join(Home,@"AppData\LocalLow");
  var areas=new[]{Local,Roam,low,Common};
  var groups=new Dictionary<string,List<string>>(CI);
  foreach(var root in areas)if(Directory.Exists(root))foreach(var dir in Children(root,true)){
   string k=Norm(Leaf(dir));if(k.Length<4||!Normal(dir)||Leaf(dir).StartsWith("."))continue;
   if(!groups.ContainsKey(k))groups[k]=new List<string>();
   groups[k].Add(dir);
  }
  var userKeys=Set();
  try{using(var k=Registry.CurrentUser.OpenSubKey("Software"))foreach(string n in k.GetSubKeyNames())userKeys.Add(Norm(n));}catch{Errors++;}
  foreach(var kv in groups){
   if(Cancel)return;
   string k=kv.Key;var dirs=kv.Value;
   bool known=k=="pcappstore"||k=="sogoupy"||k=="sogoupyusers"||k=="fastpdfsogou"||k=="comccswitchdesktop";
   if(k.StartsWith("sogoupy")&&SeenApp("搜狗输入法","搜狗拼音","sogouinput","sogoupy","sogoucloud"))continue;
   if(k=="comccswitchdesktop"&&SeenApp("ccswitch"))continue;
   if(k=="pcappstore"&&SeenApp("pcappstore","联想应用商店","lenovopcstore"))continue;
   if(!known&&(dirs.Count<2&&!userKeys.Contains(k)||Regex.IsMatch(k,@"^(microsoft|windows|intel|nvidia|amd|apple|adobe|asus|logi|realtek|google|wegame|unity|unreal|epic|ubisoft|valve|steam|eaapp|directx|vulkan|vmware|packages|temp|cache|comms|connecteddevices|crash|programs|data|sentry|tencent|baidu|netease|miho|openai|codex|workbuddy|github|python|pip|conda|anaconda|nuget|node|yarn|font|dotnet|origin|jetbrains|android|msbuild|discord|mozilla|local|d3d|squirrel|common|system|application|history|office|drivers|desktop|default|webview|plugin|virtualstore|onedrive|acrobat|audio|huorong|security|defender)")))continue;
   if(SeenApp(k)||LiveEvidence(k))continue;
   var cacheDirs=new List<string>();bool skip=false;
   foreach(var dir in dirs){
    foreach(var d in new[]{"Cache","Code Cache","GPUCache","logs","log","temp","Crashpad","storecache","EBWebView","DawnCache","cache_data","SCDIcon","Popup","sdk"}){
     var p=Join(dir,d);if(Directory.Exists(p)&&Normal(p))cacheDirs.Add(p);
    }
    if(Children(dir,false).Any(x=>Eq(Path.GetExtension(x),".exe")))skip=true;
   }
   if(skip||cacheDirs.Count==0)continue;
   var stack=new Stack<string>(dirs);int count=0;DateTime latest=DateTime.MinValue;
   while(stack.Count>0&&!skip&&!Cancel){
    string d=stack.Pop();if(++count>1200){skip=true;break;}
    try{
     foreach(var f in Directory.GetFiles(d)){
      if(!Normal(f))continue;
      if(Eq(Path.GetExtension(f),".exe")){skip=true;break;}
      DateTime z=File.GetLastWriteTimeUtc(f);if(z>latest)latest=z;
      if(z>DateTime.UtcNow.AddDays(-90)){skip=true;break;}
     }
     foreach(var sub in Directory.GetDirectories(d))if(Normal(sub)&&!Eq(Leaf(sub),".workbuddy")&&!Eq(Leaf(sub),".git"))stack.Push(sub);
    }catch(Exception e){skip=true;Gap(d,e);}
   }
   if(skip||latest==DateTime.MinValue||Cancel)continue;
   string evidence="未匹配安装项或主程序。"+(userKeys.Contains(k)?"仍有同名注册表项。":"")+dirs.Count+" 处应用数据，最近修改 "+latest.ToString("yyyy-MM-dd")+"。可能是便携版或共享组件。";
   foreach(var dir in dirs){
    string name=Leaf(dir);
    foreach(var sub in cacheDirs.Where(p=>Under(p,dir))){
     var clean=sub;
     if(Eq(Leaf(sub),"storecache"))clean=Join(sub,"Cache");
     if(Eq(Leaf(sub),"EBWebView"))clean=Join(sub,"component_crx_cache");
     Add(clean,"软件残留",name+" · "+Leaf(clean),evidence,90,true,f=>!Regex.IsMatch(f,@"(?i)\\(backup|backups|user data|database|local storage|session storage|indexeddb|saves?|profiles?|dictionaries|cookies)(\\|$)|\.(db|sqlite\d*|sav|ini|docx?|pdf|xlsx?|pptx?|dll|sys|exe|zip|7z|rar|key|pem|pfx)$"));
    }
    Add(dir,"残留线索",name+" · 其他数据",evidence,90,true);
   }
   if(userKeys.Contains(k))Note("注册表",Leaf(dirs[0]),@"HKEY_CURRENT_USER\Software\"+Leaf(dirs[0]),evidence);
  }
 }
 internal static string GapArea(string p){
  if(Under(p,Windir))return "Windows 目录";
  if(Under(p,Join(Local,"Packages")))return "商店应用";
  if(Under(p,Home))return "当前用户目录";
  if(Under(p,Common))return "程序公共数据";
  if(Under(p,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))||
     Under(p,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)))return "程序安装区";
  return "其他位置";
 }
 internal string GapSummary(){
  var list=Gaps.GroupBy(p=>causes[p]).OrderByDescending(g=>g.Count())
    .Select(g=>g.Key+" "+g.Count()+" 处（"+String.Join("、",g.GroupBy(GapArea).OrderByDescending(k=>k.Count()).Select(k=>k.Key+" "+k.Count()))+"）");
  return "未读分析  ·  "+(Gaps.Count==0?"无未读位置":String.Join("    ",list))+
    "。占用重试成功 "+recovered+" 次。拒绝访问时保留原权限，路径变化或文件占用可稍后复扫。";
 }
 internal static bool Busy(Exception e){
  return e is IOException&&((e.HResult&65535)==32||(e.HResult&65535)==33);
 }
 int retries,recovered;
 bool CanRetry(string path,Exception e){
  if(!Busy(e)||Cancel||retries>=8)return false;
  retries++;
  System.Threading.Thread.Sleep(15);
  try{return !Cancel&&Allowed(path);}catch{return false;}
 }
 internal T[] EnumerateOnceMore<T>(string p,Func<T[]> read){
  try{return read();}catch(Exception e){
   if(!CanRetry(p,e)){Gap(p,e);return new T[0];}
   try{
    var result=read();recovered++;return result;
   }catch(Exception retry){Gap(p,retry);return new T[0];}
  }
 }
 public void Summary(){
  var b=new StringBuilder();b.AppendLine("本次扫描覆盖    "+DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
  foreach(var line in EngineLines)b.AppendLine(line);b.AppendLine();
  b.AppendLine("读取异常共 "+Errors+" 次，按路径去重 "+Gaps.Count+" 处，其中拒绝访问 "+Denied+" 处。单个目录可因列举文件和子目录重复报错。");
  b.AppendLine(GapSummary());
  b.AppendLine(Mode+"    "+Clock.Elapsed.TotalSeconds.ToString("F1")+" 秒    ·    遍历 "+Dirs.ToString("N0")+" 个目录");
  b.AppendLine(ScopeText);
  b.AppendLine("WorkBuddy 专用缓存、日志和临时区只读统计    "+workFiles+" 个文件，"+Item.Format(workSize)+"。未访问 memory、workspace 或备份。");
  b.AppendLine(hubSummary);b.AppendLine();
  b.AppendLine("清理建议按实际路径去重。下表包含保护项，仅表示当前可见的逻辑大小。");
  b.AppendLine("Windows 组件存储、更新清理和传递优化等由系统判定，请打开「Windows 存储」核对，不能与这里直接相加。");
  b.AppendLine();
  foreach(var pair in targets){
   var list=Rows.Where(i=>Eq(i.Location,pair.Key)||(i.Kind=="更新副本"&&Eq(Path.GetDirectoryName(i.Location),pair.Key))).ToList();
   if(pair.Value.StartsWith("应用临时区")&&list.Count==0&&!Gaps.Any(d=>Under(d,pair.Key)))continue;
   int problems=Gaps.Count(d=>Under(d,pair.Key)&&(!Eq(pair.Key,Windir)||Eq(d,Windir)));
   b.AppendLine(pair.Value+"    "+Item.Format(list.Sum(i=>i.Bytes))+" / "+list.Sum(i=>i.Count)+" 文件    可勾选 "+Item.Format(list.Sum(i=>i.SelectableBytes))+(problems>0?"    ·    "+problems+" 处读取失败":""));
   b.AppendLine("    "+pair.Key);
  }
  b.AppendLine();b.AppendLine("已检查商店应用临时区 "+tempRoots.Count(x=>x.EndsWith("TempState"))+" 个，空目录已折叠。");
  b.AppendLine();b.AppendLine("重点排查  ·  以下包含只读线索，无法仅凭程序缺失确认已卸载");
  foreach(var g in Rows.Where(g=>Regex.IsMatch(g.Kind,"^(软件残留|残留线索|游戏缓存|游戏残留|游戏回放|游戏存档|游戏组件|更新补丁|注册表)$")).OrderByDescending(g=>g.Bytes))
   b.AppendLine(g.Level+"   "+g.Name+"    "+g.Size+"    "+g.Location);
  b.AppendLine();b.AppendLine("读取异常位置（按路径去重）    "+Gaps.Count+" 处。跳过链接、脱机占位、.workbuddy 和部分系统、依赖目录。");
  foreach(var p in Gaps)b.AppendLine(causes[p]+"    "+p);
  Report=b.ToString();
 }
}
