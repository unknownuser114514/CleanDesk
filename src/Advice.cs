using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
public partial class Item {
 static readonly Regex protectedLocation=new Regex(@"(?i)\\(OneAuth|IdentityCache|TokenBroker|WebCache|Network|Session Storage|Local Storage|WebStorage|IndexedDB|AutoRecover|UnsavedFiles|JumpListIcons[^\\]*|CredentialManager|Credentials|DPAPI|Microsoft\\(Office|PowerPoint|Excel|Word)|BaiduNetdiskTmp|SystemCertificates|Protect|OneDrive|sensitive)(\\|$)",RegexOptions.Compiled);
 public int Grade {get;set;}
 public string Use {get;set;}
 public string Impact {get;set;}
 public string Other;
 public string Level{get{return new[]{"建议清理","核对再删","谨慎处理","已保护"}[Grade];}}
 public string Tint{get{return new[]{"#D7F2E7","#FFF0C9","#FCE2DC","#DFE9F7"}[Grade];}}
 public string Ink{get{return new[]{"#075E46","#805000","#9A3124","#274872"}[Grade];}}
 public string Guide{get{return ("来源  "+Label)+"   ·   "+Level+"  ·  "+Use+"\n删除影响    "+Impact+"\n判断依据    "+DisplayReason;}}
 public string FullPath{get{return Location+(Stamp==DateTime.MinValue?"":"    ·    修改于 "+Stamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));}}
 public static bool IsReusable(string p){return Regex.IsMatch(p,@"(?i)\\(D3DSCache|DXCache|GLCache|DxCache|VkCache|GPUCache|DawnCache|GrShaderCache|Code Cache|Cache_Data|shadercache|npm-cache|pip\\cache|uv\\cache)(\\|$)");}
 public static string Owner(string path){
  foreach(var root in new[]{Scan.Local,Scan.Roam}){
   if(path.StartsWith(root+"\\",StringComparison.OrdinalIgnoreCase)){
    var a=path.Substring(root.Length+1).Split('\\');
    if(a.Length>1&&Regex.IsMatch(a[0],"^(Google|Microsoft|Packages|Programs|LocalLow)$",RegexOptions.IgnoreCase))return a[0]+" "+a[1];
    return a[0];
   }
  }
  return Path.GetFileName(Path.GetDirectoryName(path));
 }
 static string CacheUse(string p){
  if(Regex.IsMatch(p,@"(?i)\\(D3DSCache|DXCache|GLCache|VkCache|shadercache|GrShaderCache)(\\|$)"))return "保存游戏和图形程序编译好的着色器";
  if(Regex.IsMatch(p,@"(?i)\\(pip|uv|npm-cache)\\") )return "复用已下载的依赖包或本地构建结果";
  if(Regex.IsMatch(p,@"(?i)\\(GPUCache|DawnCache)(\\|$)"))return "加速应用界面和网页的图形渲染";
  if(p.IndexOf("Code Cache",StringComparison.OrdinalIgnoreCase)>=0)return "复用已编译的网页脚本，加快启动";
  return "缓存网页和应用资源，减少重复加载";
 }
 static string LogUse(string owner,string path){
  string key=(owner+" "+path).ToLowerInvariant();
  if(key.Contains("g_overlay"))return "记录游戏叠加层的运行和异常，供排障";
  if(key.Contains("workbuddy")||key.Contains("codex")||key.Contains("claude"))return "记录 AI 客户端运行状态和任务报错";
  if(key.Contains("electronic arts"))return "记录 EA 相关程序的运行与故障信息";
  if(key.Contains("riot games"))return "记录拳头游戏或客户端的运行与报错";
  if(key.Contains("valorant"))return "记录无畏契约运行情况，帮助排查闪退";
  if(key.Contains("roblox"))return "记录 Roblox 运行和异常情况";
  if(key.Contains("adobe"))return "记录 Adobe 组件运行与故障信息";
  if(key.Contains("nvidia"))return "记录 NVIDIA 组件运行与报错，非着色器";
  if(key.Contains("crash"))return "记录程序崩溃信息，用于定位故障";
  return owner+" 的运行日志，用于追查报错";
 }
 void Classify(Item group,int grade,string use,string impact,string note=null){
  Grade=grade;Use=use;Impact=impact;Risk=grade==1||grade==2;Info=grade==3;Reason=note??group.Reason;
 }
 public static void Apply(Scan scan){
  var revised=new List<Item>();var now=DateTime.UtcNow;
  foreach(Item g in scan.Rows){
   if(scan.Cancel)return;
   if(g.TempGroup){g.GroupTemp();revised.Add(g);continue;}
   if(g.Info){g.Label=Infer(g,g);g.Classify(g,3,g.Kind=="注册表"?"可能保存游戏设置、进度或授权信息":"安装状态线索，供手动检查","无法确认是否共享或仍被使用，禁止勾选。");revised.Add(g);continue;}
   string owner=Owner(g.Location);
   foreach(var f in g.Files){
    if(scan.Cancel)return;
    f.Label=Infer(g,f);
    int days=(int)(now-f.Stamp).TotalDays;
    if(g.Kind=="空临时目录"){
     f.Label="Windows 临时区";f.Classify(g,1,"仅删除列出的空子目录","根目录始终保留。有任何内容、发生变更或无法核验时均跳过。");continue;
    }
    if(g.Kind=="游戏关联数据"||g.Kind=="游戏配置"||g.Kind=="游戏诊断"||g.Kind=="游戏运行缓存"){
     f.Saved=true;f.Classify(g,3,g.Kind+"，仅按目录和文件类型识别","该项可能仍被游戏使用，不进行删除。");continue;
    }
    if(f.Saved||g.Kind=="游戏存档"||g.Kind=="游戏回放"||g.Kind=="创意工坊"||g.Kind=="游戏残留"){f.Saved=true;f.Classify(g,3,"游戏存档、回放或其他可能无法重建的文件","可能包含唯一副本或云端同步数据，禁止清理。","保留游戏进度及配置。");continue;}
    if(protectedLocation.IsMatch(f.Location)){
     f.Classify(g,3,"可能涉及登录状态、应用恢复、网络或同步数据","可能影响身份验证、同步或未保存的工作。已排除。","文件位于需要保留的应用数据目录。");continue;
    }
    if(f.Info){f.Classify(g,3,"系统或只读属性文件","清理器不修改文件属性，自动保护。");continue;}
    if(g.Kind=="应用缓存"||g.Kind=="扩展缓存"){
     var proof=scan.ColdEntry(f);
     if(proof!=null){
      f.Cold=proof;f.Kind=proof.Kind;
      f.Classify(g,2,proof.Kind+"，可重新下载或编译","关闭对应软件后再操作。离线访问可能受影响，首次加载可能变慢。",scan.CacheDays+" 天未修改，缓存索引近期未变。使用时间无法确定，须单独勾选。");
      continue;
     }
    }
    if(g.Kind=="系统管理"){f.Classify(g,3,g.Name.Contains("缩略")?"加快图标和预览图显示":g.Name.Contains("Download")||g.Name.Contains("DeliveryOptimization")?"系统下载、分发和安装更新的工作文件":g.Name.Contains("网络缓存")?"缓存应用和网页资源":"系统服务的诊断、转储或日志文件","部分文件可能正在使用或依赖系统维护流程，请用 Windows 存储设置核查。");continue;}
    if(g.Kind=="游戏组件"||g.Kind=="更新补丁"||g.Kind=="残留线索"){
     f.Classify(g,3,g.Kind=="更新补丁"?"保存启动器更新包及其解压组件":g.Kind=="游戏组件"?"游戏启动、更新或运行依赖":"可能含账户、偏好、词库或应用数据","缺少足够证据，保留。请先核实软件是否仍使用这些文件。");continue;
    }
    if(g.Kind=="游戏缓存"){
     f.Classify(g,days>=180?1:3,"单个游戏的着色器编译结果","如仍在玩，清理后需要重新编译。仅在确认已卸载时考虑。",g.Reason+(days>=180?" 至少 180 天未修改。":" 距上次修改不足 180 天。"));continue;
    }
    if(g.Kind=="着色器"&&days>=180){
     f.Classify(g,1,"复用该游戏的着色器编译结果","重装后可能重新编译并卡顿。仅在确定已卸载且不再玩时考虑。","Steam 未找到安装记录，文件至少 180 天未修改，仍不能证明未被读取。");continue;
    }
    if(g.Kind=="应用缓存"||g.Kind=="着色器"||IsReusable(f.Location)){
     string use=CacheUse(f.Location);
     string effect=use.Contains("着色器")?"下次运行可能重新编译、延长加载并造成卡顿。":use.Contains("依赖")?"后续安装可能重新下载或构建，离线环境可能无法恢复。":use.Contains("加载")?"下次启动可能重新下载，部分离线内容可能失效。":"下次启动可能重新编译或渲染，界面短时变慢。";
     f.Classify(g,3,use,effect,g.Kind=="着色器"?"距上次修改不足 180 天，保留。":"仍有加速价值，无法根据修改时间断定已停用。");continue;
    }
    switch(g.Kind){
     case "更新副本":f.Classify(g,f.Other==null?3:2,"用于安装或更新罗技 G HUB","清理可能中断更新。退出 G HUB 并核对更新服务，至少保留一份。");break;
     case "安装副本":f.Classify(g,f.Other==null?3:1,"更新器留下的本地安装程序","离线重装或修复可能需要重新下载。退出应用，确认更新已经完成。");break;
     case "地图副本":f.Classify(g,f.Other==null?3:1,"5E 下载后解压到 CS2 的地图包","只处理 ZIP。保留已安装地图，修复或同步时可能重新下载。");break;
     case "旧诊断":f.Classify(g,1,"游戏运行及异常退出日志","删除会失去旧故障记录，不涉及游戏存档。");break;
     case "历史缓存":f.Classify(g,3,"Chrome 轮换下来的网页缓存","无法确认离线页面是否仍需要这些资源。");break;
     case "临时痕迹":
      bool appCrash=Regex.IsMatch(f.Location,@"(?i)\\(Crashpad\\reports|CrashDumps|Saved\\Crashes|CrashReports)(\\|$)")&&Regex.IsMatch(f.Name,@"(?i)\.(dmp|mdmp|hdmp)$");
      if(appCrash){
       bool unlocked=Scan.Available(f.Location);
       f.Classify(g,!unlocked||days<7?3:days>=90?0:1,"程序异常退出时保存的内存转储，用于排查闪退","清理后无法用这份转储分析故障。仍在排查时请保留。","本地规则匹配专用崩溃目录及转储扩展名。"+(!unlocked?"文件占用或无法读取。":days>=90?"至少 90 天未修改。":days>=7?"7 至 89 天前修改。":"最近一周产生。"));break;
      }
      bool ordinary=Regex.IsMatch(f.Name,@"(?i)\.(tmp|temp|dmp|mdmp|etl|wer|trace|log)$");
      bool idle=ordinary&&days>=30&&Regex.IsMatch(f.Location,@"(?i)\\(logs?|temp|tmp|tempfiles|crashes|diagnostics|crashpad|crashreports|reports)(\\|$)")&&Scan.Available(f.Location)&&!Regex.IsMatch(f.Location,@"(?i)\\(packages|programs|steamapps|userdata|backups?|recovery|saves?|user data|sync|\.idea|OneDrive|archive|restore|node_modules|\.venv|\.git)(\\|$)");
      f.Classify(g,idle?2:3,"应用工作副本、临时输出或故障记录","可能仍用于续传、编辑恢复或回退。确认相关应用已退出、原件已保存。",g.Reason+(idle?" 已至少 30 天未修改且当前可独占读取。":" 近期使用、来源不明或需要保护。"));break;
     case "扩展诊断":
      bool safeLog=Regex.IsMatch(f.Name,@"(?i)\.(log(\.\d+)?(\.gz)?|dmp|mdmp|hdmp|etl|wer|trace)$")&&Regex.IsMatch(f.Location,@"(?i)\\(logs?|crashdumps|crashpad|reports|diagnostics|traces|dumps?)\\");
      bool userPath=f.Location.StartsWith(Scan.Local+"\\",StringComparison.OrdinalIgnoreCase)||f.Location.StartsWith(Scan.Roam+"\\",StringComparison.OrdinalIgnoreCase);
      bool can=safeLog&&userPath&&days>=30&&Scan.Available(f.Location);
      f.Classify(g,can?1:3,"应用运行、更新或异常退出的诊断记录",can?"清理会丢失排障信息。确认应用正常后再处理。":"近期文件、受占用、系统位置或用途未核实，保持只读。",g.Reason+(can?" · 至少 30 天未修改。":" · 不满足清理条件。"));break;
     case "扩展缓存":f.Classify(g,3,"软件保存的临时资源或运行缓存","可能仍用于加速、离线访问或恢复。仅展示外部规则命中。");break;
     case "旧日志":
      bool dump=g.Name=="崩溃转储";
      f.Classify(g,days>=90?0:1,dump?"保存崩溃现场，供开发者定位故障":LogUse(owner,g.Location),
        "通常不影响运行，但会丢失历史诊断证据。仍在排查问题就保留。",days>=90?"至少 90 天未修改的诊断文件。":"30 至 89 天未修改，先确认故障已经解决。");break;
     case "游戏回放":f.Classify(g,2,"记录比赛或游戏过程，供本地回看","个人回放可能无法重新获取，想留作纪念或复盘时请保留。");break;
     case "游戏残留":f.Classify(g,2,"疑似留在原安装目录的组件、日志或模组","可能包括自行安装的模组或共用资源。请检查文件列表。");break;
     case "游戏存档":f.Classify(g,2,"保存进度、配置、截图或云同步副本","可能永久丢失进度，删除也可能同步到云端。核对其他平台并备份。");break;
     case "创意工坊":f.Classify(g,2,"保存订阅的模组、地图或创作素材","可能要重新下载，已下架或自行修改的内容可能找不回。");break;
     case "游戏下载":f.Classify(g,1,"暂存 Steam 下载或更新的游戏数据","继续安装时可能需要重下，先检查下载队列。");break;
     case "旧版本":f.Classify(g,3,"应用的旧程序文件和回滚资源","可能破坏启动或回滚。请用应用自身的更新工具处理。","发现更高版本，但无法证明当前启动路径和更新器已脱离旧版。");break;
     case "AI 中间文件":
      if(Regex.IsMatch(f.Location,@"(?i)\.(log|trace|dmp)$"))f.Classify(g,days>=90?0:1,"记录 AI 工具运行、报错或崩溃现场","会失去排障依据。排查问题时保留。",days>=90?"至少 90 天未修改的诊断记录。":"至少 30 天未修改，仍可能用于排查问题。");
      else f.Classify(g,2,"可能是任务预览、识别文本或处理草稿","可能是唯一副本。先打开文件核实，保留原件和可复用素材。");break;
     case "下载残片":f.Classify(g,1,"保存尚未完成的下载进度","将无法从当前进度续传。确认放弃下载后再清理。");break;
     case "重复安装包":f.Classify(g,0,"保留一份相同内容的安装包","仅删除列出的副本。删除前重新核对两份文件的身份和完整内容。");break;
     case "重复程序":case "重复归档":f.Classify(g,2,"内容相同的程序或归档，未确认为安装包","可能由快捷方式、脚本或其他项目引用。请核对两个位置。");break;
     case "转储文件":
     case "临时文件":
      string ext=Path.GetExtension(f.Name).ToLowerInvariant();
      bool dumpFile=ext==".dmp"||ext==".mdmp"||ext==".hdmp";
      bool trace=ext==".etl"||ext==".log"||ext==".wer"||Regex.IsMatch(f.Name,@"(?i)^(perftrack_summary|sys_perf_input_delays).*\.json$");
      bool tmp=ext==".tmp"||ext==".temp";
      string purpose=dumpFile?"软件崩溃时留下的内存转储":trace?"运行和性能跟踪，用于诊断故障":tmp?"程序安装、运行或恢复时写入的临时数据":"临时目录内的其他数据，具体用途未核实";
      bool held=Scan.Available(f.Location)==false;
      bool hot=f.Stamp>now.AddHours(-1);
      string why=g.Reason+" · "+(held?"正在使用或无法独占读取。":hot?"1 小时内有改动，暂时保留。":days<1?"过去 24 小时内修改。":days<7?"过去 7 天内修改。":days<30?"7 至 29 天前修改。":"至少 30 天未修改。");
      int level=held||hot||(!dumpFile&&!trace&&!tmp)?3:dumpFile||trace?(days>=30?0:days>=1?1:2):days>=7?1:2;
      f.Classify(g,level,purpose,held?"不强制解锁，请退出相关应用后再扫描。":trace||dumpFile?"删除会失去排障证据，正在查故障请保留。":"可能影响未完成的安装或文件恢复。确认任务结束后再处理。",why);break;
     case "软件残留":f.Classify(g,2,"疑似已卸载程序留下的缓存或日志","可能还被其他程序使用。确认主体已卸载后再勾选，其他数据另行保护。");break;
     default:f.Classify(g,3,"用途暂无法核实","没有可靠依据，保留。");break;
    }
   }
   Action<Item> verify=file=>{
    if(!scan.Cancel&&!file.Info&&!Removal.Capture(file)){
     if(file.Cold!=null){file.Kind=g.Kind;file.Cold=null;}
     file.Classify(g,3,file.Use,"文件状态、类型或位置不满足安全删除条件，仅供查看。","未通过身份、占用或格式复核。");
    }
   };
   // Parallelize only independent cache probes. Deletion stays serial.
   if(g.Files.Count>=256&&g.Files.Count(f=>f.Cold!=null)>=128)
    System.Threading.Tasks.Parallel.ForEach(g.Files,new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=2},verify);
   else foreach(var file in g.Files){if(scan.Cancel)return;verify(file);}
   if(scan.Cancel)return;
   foreach(var parts in g.Files.GroupBy(f=>new{Dir=f.Cold==null?null:f.Cold.Dir,f.Kind,f.Grade,f.Use,f.Reason,f.Impact,f.Origin,f.Label})){
    var sample=parts.First();var name=g.Name;
    if(g.Kind=="应用缓存"||g.Kind=="旧日志"&&g.Name!="崩溃转储")name=owner+" · "+Path.GetFileName(g.Location);
    var row=new Item{Label=sample.Label,Origin=sample.Origin??"清屿",Kind=sample.Kind,Location=sample.Cold!=null?sample.Cold.Dir:g.Location,Name=sample.Cold!=null?sample.Label+" · "+sample.Kind:name,Files=parts.ToList(),Bytes=parts.Sum(f=>f.Bytes)};
    row.Classify(sample,sample.Grade,sample.Use,sample.Impact);revised.Add(row);
   }
  }
  scan.Rows=revised;
 }
}
