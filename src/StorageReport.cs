using System;
using System.Linq;
using System.IO;
using System.Management;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public partial class Scan {
 [StructLayout(LayoutKind.Sequential)] struct RecycleInfo {public uint Length;public long Bytes,Count;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int SHQueryRecycleBinW(string drive,ref RecycleInfo info);
 Task<string> systemRead;
 internal static string Retention(object limit){
  if(!(limit is int))return "未检测到本机组策略时限";
  uint seconds=unchecked((uint)(int)limit);
  if(seconds==0)return "组策略值 0，未推算过期时间";
  return "组策略时限 "+(seconds%86400==0?seconds/86400+" 天":seconds+" 秒");
 }
 static string DeliveryPolicy(){
  try{return Retention(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization","DOMaxCacheAge",null));}
  catch{return "组策略未读";}
 }
 void ReadStatus(){
  systemRead=Task.Run<string>(()=>{
   var bin=new RecycleInfo{Length=(uint)Marshal.SizeOf(typeof(RecycleInfo))};
   string bins="回收站未读",delivery="传递优化未读";
   try{if(SHQueryRecycleBinW(null,ref bin)==0&&bin.Bytes>=0)bins="回收站 "+Item.Format(bin.Bytes)+"（"+bin.Count+" 项）";}catch{}
   try{
    using(var search=new ManagementObjectSearcher(@"root\Microsoft\Windows\DeliveryOptimization","SELECT * FROM MSFT_DOCurrentStatus")){
     search.Options.Timeout=TimeSpan.FromSeconds(3);
     using(var list=search.Get())foreach(ManagementObject item in list)using(item){
      object value=item["CacheSizeBytes"];
      if(value!=null){
       delivery="传递优化 "+Item.Format(Convert.ToInt64(value))+"，"+DeliveryPolicy();
       try{
        long count=0;
        foreach(var name in new[]{"CacheServerConnections","CdnConnections","LanConnections","GroupConnections","InternetConnections","LinkLocalConnections"}){
         if(item[name]==null)throw new InvalidOperationException();
         count+=Convert.ToInt64(item[name]);
        }
        delivery+="，当前连接 "+count;
       }catch{}
       delivery+="。由 Windows 管理，需立即释放时请用「Windows 存储」核对临时文件。";
      }
      break;
     }
    }
   }catch{}
   return "系统占用  ·  "+bins+"    "+delivery+"    仅作参考，不计入可清理量。";
  });
 }
 readonly HashSet<string> serviceNames=Set(),startup=Set();
 int rejectedRemnants=0;
 void AddProgramHint(string value,HashSet<string> names){
  if(String.IsNullOrWhiteSpace(value))return;
  string name=Norm(value);if(name.Length>=4)names.Add(name);
 }
 void LoadEvidence(){
  try{using(var services=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services")){
   if(services!=null)foreach(var n in services.GetSubKeyNames())AddProgramHint(n,serviceNames);
  }}catch{EngineLines.Add("服务列表未读，卸载线索不可靠。");}
  foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})foreach(var sub in new[]{@"Software\Microsoft\Windows\CurrentVersion\Run",@"Software\Microsoft\Windows\CurrentVersion\RunOnce"}){
   try{using(var run=hive.OpenSubKey(sub)){
    if(run!=null)foreach(string key in run.GetValueNames())AddProgramHint(key,startup);
   }}catch{}
  }
  foreach(var folder in new[]{Environment.SpecialFolder.StartMenu,Environment.SpecialFolder.CommonStartMenu,Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,Environment.SpecialFolder.Startup,Environment.SpecialFolder.CommonStartup}){
   string root=Environment.GetFolderPath(folder);
   if(String.IsNullOrEmpty(root)||!LocalFixed(root)||!Normal(root))continue;
   foreach(string dir in new[]{root,Join(root,"Programs")})try{
    if(Directory.Exists(dir)&&Normal(dir))foreach(var path in Directory.EnumerateFiles(dir,"*.lnk"))AddProgramHint(Path.GetFileNameWithoutExtension(path),startup);
   }catch{}
  }
 }
 internal bool LiveEvidence(string k){
  if(k.Length<4)return false;
  bool matched=running.Contains(k)||startup.Contains(k)||serviceNames.Contains(k)||
   startup.Any(n=>n.StartsWith(k,StringComparison.Ordinal))||serviceNames.Any(n=>n.StartsWith(k,StringComparison.Ordinal));
  if(matched)rejectedRemnants++;return matched;
 }

 int highestPatch,highestNewer,patchCount;
 long highestBytes;
 readonly List<string> patchLines=new List<string>();
 internal static string PatchLabel(int current,int version,int highest){
  if(current<=0)return "未核实安装记录";
  if(version==current)return "与安装记录一致";
  if(version<current)return "低于安装记录，可能用于回退";
  return version==highest?"高于安装记录，当前最高批次":"高于安装记录，另有更高批次";
 }
 long patchBefore,patchAfter,patchOther;
 void PatchHint(string path,int version,int current){
  int before=Rows.Count;
  string evidence=PatchLabel(current,version,highestPatch);
  string v=Join(path,"version.txt");int inside=0;
  try{
   if(File.Exists(v)&&Allowed(v)&&new FileInfo(v).Length<128)Int32.TryParse(File.ReadAllText(v).Trim(),out inside);
  }catch(Exception e){Gap(v,e);}
  string match=inside<=0?"内部版本未读":inside==version?"内部版本一致":"内部版本不符";
  evidence+="，"+match;
  Add(path,"更新补丁","Ubisoft Connect · "+version+" · "+evidence,evidence+"。保留安装和回退文件。",-1,true);
  if(Rows.Count==before)return;
  var row=Rows[before];
  long size=row.Bytes;patchCount++;
  patchLines.Add("    批次 "+version+"    "+Item.Format(size)+"    最近修改 "+row.Files.Max(f=>f.Stamp).ToLocalTime().ToString("yyyy-MM-dd")+"    "+evidence);
  if(current>0&&version>current&&version==highestPatch){highestNewer=version;highestBytes=size;}
  if(current>0&&version<current)patchBefore+=size;else if(current>0&&version>current)patchAfter+=size;else patchOther+=size;
 }
 static readonly Regex shaderFolder=new Regex(@"(?i)\\(dxcache|glcache|d3dscache|vkcache|grshadercache|dawncache|dawnwebgpucache|dawngraphitecache|shadercache)\\",RegexOptions.Compiled);
 internal long CautionBytes;
 internal int CautionFiles;
 internal static int ShaderBin(DateTime now,DateTime stamp){
  if(stamp==DateTime.MinValue||stamp>now)return 5;
  var age=(now-stamp).TotalDays;
  return age<30?0:age<60?1:age<90?2:age<180?3:4;
 }
 void Overview(){
  DateTime now=DateTime.UtcNow;
  long[] ages=new long[6];
  string[] bands={"不足 30 天","30–59 天","60–89 天","90–179 天","180 天及以上","时间异常"};
  long shader=0;
  var values=new Dictionary<string,long>(CI);
  var older=new Dictionary<string,long>(CI);
  foreach(var row in Rows)foreach(var f in row.Files){
   if(!f.Info&&(f.Cold!=null||f.Block!=null)){CautionFiles++;CautionBytes+=f.Bytes;}
   if(f.Kind!="应用缓存"&&f.Kind!="扩展缓存")continue;
   Match match=shaderFolder.Match(f.Location);
   if(!match.Success)continue;
   int band=ShaderBin(now,f.Stamp);ages[band]+=f.Bytes;
   string key=match.Groups[1].Value;
   long total;
   if(band==3||band==4){older.TryGetValue(key,out total);older[key]=total+f.Bytes;}
   values.TryGetValue(key,out total);values[key]=total+f.Bytes;shader+=f.Bytes;
  }
  EngineLines.Insert(0,"本机概览  ·  可勾选 "+Item.Format(Rows.Sum(g=>g.SelectableBytes))+"，其中旧网页及代码缓存 "+Item.Format(CautionBytes)+"（谨慎处理，不参与全选）。");
  EngineLines.Insert(1,"显卡缓存  ·  "+Item.Format(shader)+"   "+String.Join("   ",values.OrderByDescending(v=>v.Value).Select(v=>v.Key+" "+Item.Format(v.Value)))+(shader>=ShaderLimit*1073741824L?"   超过 "+ShaderLimit+" GiB 提醒值。可在显卡驱动设置中检查缓存上限。":"")+"   只读，保留以减少游戏卡顿。");
  EngineLines.Insert(2,systemRead!=null&&systemRead.Status==TaskStatus.RanToCompletion?systemRead.Result:"系统占用  ·  查询暂不可用，未计入可清理量。");
  EngineLines.Insert(2,"    修改时间    "+String.Join("    ",bands.Select((label,i)=>label+" "+Item.Format(ages[i])).Take(ages[5]==0?5:6)));
  EngineLines.Insert(3,"    至少 90 天未修改 "+Item.Format(ages[3]+ages[4])+(older.Count==0?"":"（"+String.Join("、",older.OrderByDescending(v=>v.Value).Select(v=>v.Key+" "+Item.Format(v.Value)))+"）")+"。90 天仅作观察，修改时间不代表上次使用时间。");
  if(patchCount>0){
   var lines=new List<string>{"补丁核对  ·  "+patchCount+" 批。低于安装记录 "+Item.Format(patchBefore)+"，高于记录 "+Item.Format(patchAfter)+"，当前或未知 "+Item.Format(patchOther)+"。版本号不能证明已安装或可删，全部保留。"};
   if(highestNewer>0)lines.Add("    其中最高批次 "+highestNewer+" 占 "+Item.Format(highestBytes)+"，高于安装记录的其他批次共 "+Item.Format(patchAfter-highestBytes)+"。请在 Ubisoft Connect 完成更新后复扫。");
   lines.AddRange(patchLines);
   EngineLines.InsertRange(5,lines);
  }
  EngineLines.Add("缓存复核  ·  "+(CacheDays==0?"已关闭":"独立条目至少 "+CacheDays+" 天未改动、索引至少 7 天未变，共享组全部文件至少 "+Math.Max(90,CacheDays)+" 天未改动。"+CautionFiles+" 项通过核验")+"。永久删除前请退出对应软件。");
  CacheBreakdown();
  var packages=Rows.SelectMany(g=>g.Files).Where(f=>f.Duplicate&&!f.Info).ToArray();
  if(Deep)EngineLines.Add("查重分级  ·  建议清理 "+packages.Count(f=>f.Grade==0)+" 个重复安装包（"+Item.Format(packages.Where(f=>f.Grade==0).Sum(f=>f.Bytes))+"），其他重复程序和归档 "+packages.Count(f=>f.Grade==2)+" 个，须手动核对。");
  EngineLines.Add("残留复核  ·  已比对进程、服务名、自启动项、快捷方式和安装记录。因仍有使用线索跳过 "+rejectedRemnants+" 次。");
 }
}
