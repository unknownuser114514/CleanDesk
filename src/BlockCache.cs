using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32.SafeHandles;

public partial class Item {
 internal BlockGroup Block;
 internal static bool ProtectedPath(string path){return protectedLocation.IsMatch(path);}
 internal bool Duplicate {get{return !String.IsNullOrEmpty(PackageHash);}}
 internal static Item BlockRow(BlockGroup set){
  var group=new Item{Block=set,Name=Owner(set.Dir)+" · 旧网页缓存",Location=set.Dir,
   Kind=BlockGroup.Title,Label=Owner(set.Dir),Origin="清屿",Files=set.Items,Bytes=set.Items.Sum(x=>x.Bytes)};
  group.Classify(group,2,"共享索引，须整组核对","请退出对应应用。删除后需要重新下载网页资源，离线内容可能失效。",
   "全组至少 "+set.Days+" 天未修改，共 "+group.Files.Count+" 个文件。仅删除列出的整组缓存，保留目录。");
  foreach(var f in set.Items){
   f.Block=set;f.Kind=group.Kind;f.Label=group.Label;f.Origin=group.Origin;
   f.Classify(group,2,group.Use,group.Impact,group.Reason);
  }
  return group;
 }
}

// Chromium blockfile caches have shared metadata. Never offer a subset.
// https://www.chromium.org/developers/design-documents/network-stack/disk-cache/
internal sealed class BlockGroup {
 internal const string Title="旧网页缓存";
 internal string Dir;
 internal int Days;
 internal List<Item> Items;
 internal DateTime DirStamp;
 static readonly Regex name=new Regex(@"^(?:index|data_[0-9]{1,4}|f_[0-9a-f]{6,8})$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly string[] markers={"index","data_0","data_1","data_2","data_3"};
 internal bool Whole(){
  try{
   if(Days<90||Days>365||Items.Count<5||Items.Count>4096||!CacheProof.Shape(Dir)||
      !Dir.EndsWith(@"\Cache\Cache_Data",StringComparison.OrdinalIgnoreCase)||
      !Scan.Allowed(Dir)||Scan.InTemp(Dir)||Item.ProtectedPath(Dir))return false;
   if(Directory.GetLastWriteTimeUtc(Dir)!=DirStamp||DirStamp>DateTime.UtcNow.AddDays(-7))return false;
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   foreach(var f in Items){
    if(f.Saved||f.Pick&&f.Block==null||f.Stamp>DateTime.UtcNow.AddDays(-Days)||f.Cold!=null||
      !name.IsMatch(f.Name)||!String.Equals(f.Location,Path.Combine(Dir,f.Name),StringComparison.OrdinalIgnoreCase)||
      !seen.Add(f.Name))return false;
   }
   if(!markers.All(seen.Contains))return false;
   foreach(var path in Directory.EnumerateFileSystemEntries(Dir))
    if(!seen.Remove(Path.GetFileName(path)))return false;
   return seen.Count==0;
  }catch{return false;}
 }
 internal static bool FormatOK(Item f,SafeFileHandle h){
  // External data files have no independent format signature. The index
  // and all shared blocks must have the supported Chromium magic/version.
  if(f.Name.StartsWith("f_",StringComparison.OrdinalIgnoreCase))return true;
  ulong header;
  if(!CacheProof.ReadHeader(h,out header))return false;
  if(f.Name.Equals("index",StringComparison.OrdinalIgnoreCase))return f.Bytes>=262144&&header==0x00030000C103CAC3UL;
  return f.Bytes>=8192&&header==0x00020000C104CAC3UL;
 }
}

internal static partial class Removal {
 internal static bool CaptureBlock(BlockGroup group){
  if(!group.Whole())return false;
  try{
   foreach(var f in group.Items){
    if(!SafePath(f.Location)||f.Saved)return false;
    using(var h=Open(f.Location,false,false)){
     string id=Identity(h,f);
     if(id==null||!BlockGroup.FormatOK(f,h))return false;
     f.Snapshot=id;
    }
   }
   return group.Whole();
  }catch{return false;}
 }

 internal static bool DeleteBlock(BlockGroup group,Scan scan){
  if(group==null||Scan.Elevated||scan.Cancel||scan.InUse(group.Dir)||!group.Whole())return false;
  var handles=new List<SafeFileHandle>();
  try{
   foreach(var f in group.Items){
    if(f.Block!=group||!f.Pick||f.Info||f.Saved||f.Kind!=BlockGroup.Title||f.Grade!=2||
       f.Snapshot==null||!SafePath(f.Location))return false;
    var h=Open(f.Location,true,false);handles.Add(h);
    if(Identity(h,f)!=f.Snapshot||!BlockGroup.FormatOK(f,h))return false;
   }
   if(!group.Whole()||scan.Cancel)return false;
   // No deletion request until the entire set is open, exclusive and verified.
   // If Windows rejects a disposition, undo pending requests before closing.
   int marked=0;
   try{
    byte yes=1;
    foreach(var h in handles){
     if(!SetFileInformationByHandle(h,4,ref yes,1))throw new System.ComponentModel.Win32Exception();
     marked++;
    }
   }finally{
    if(marked!=handles.Count){
     byte no=0;bool reset=true;
     for(int i=0;i<marked;i++)reset&=SetFileInformationByHandle(handles[i],4,ref no,1);
     if(!reset)throw new IOException("清理未完整执行，请重新扫描。");
    }
   }
   foreach(var f in group.Items)f.Snapshot=null;
   return true;
  }finally{foreach(var h in handles)h.Dispose();}
 }
}

public partial class Scan {
 static readonly Regex blockFolder=new Regex(@"\\Cache\\Cache_Data$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex blockLeaf=new Regex(@"^(?:index|data_\d+|f_[a-f\d]{6,8})$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 static readonly Regex browserPath=new Regex(@"\\(cache_data|code cache)\\",RegexOptions.IgnoreCase|RegexOptions.Compiled);
 readonly Dictionary<string,string> blockReasons=new Dictionary<string,string>(CI);
 internal void CollectBlocks(){
  if(CacheDays==0||Cancel)return;
  var found=new List<Item>();
  var sets=Rows.Where(g=>g.Info&&(g.Kind=="应用缓存"||g.Kind=="扩展缓存"))
   .SelectMany(g=>g.Files).Where(f=>!f.Saved&&f.Info&&blockLeaf.IsMatch(f.Name))
   .GroupBy(f=>Path.GetDirectoryName(f.Location),CI);
  foreach(var g in sets){
   if(Cancel)return;
   string dir=g.Key;
   if(!blockFolder.IsMatch(dir)||!g.Any(f=>!Eq(f.Name,"index")))continue;
   string reason="组不完整或无法核实";
   try{
    var group=new BlockGroup{Dir=dir,Items=g.ToList(),Days=Math.Max(90,CacheDays),DirStamp=Directory.GetLastWriteTimeUtc(dir)};
    if(InUse(dir))reason="检测到相关程序运行或进程状态未知";
    else if(!CacheProof.Shape(dir)||Item.ProtectedPath(dir))reason="位置受保护";
    else if(group.Whole()){
     if(Removal.CaptureBlock(group)){found.Add(Item.BlockRow(group));continue;}
     reason="格式、独占访问或身份核验未通过";
    }else reason=ExplainBlock(dir,group.Days);
   }catch{reason="无法完整读取缓存组";}
   blockReasons[dir]=reason;
  }
  if(found.Count==0)return;
  foreach(var row in Rows.Where(g=>g.Info&&g.Files.Any(f=>f.Block!=null)).ToList()){
   row.Files.RemoveAll(f=>f.Block!=null);
   if(row.Files.Count==0)Rows.Remove(row);else row.Bytes=row.Files.Sum(f=>f.Bytes);
  }
  Rows.AddRange(found);
 }
 // Read directory metadata only. The outcome cannot authorize deletion.
 internal const string Mixed="同组仍有近期文件";
 internal string ExplainBlock(string dir,int days){
  if(!Allowed(dir)||!CacheProof.Shape(dir)||Item.ProtectedPath(dir))return "位置受保护";
  DateTime now=DateTime.UtcNow,last=DateTime.MinValue;int n=0;
  var markers=Set();
  foreach(var e in new DirectoryInfo(dir).EnumerateFileSystemInfos()){
   if(Cancel||++n>4096)return "组过大或复核中止";
   if((e.Attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint|FileAttributes.Offline))!=0||!blockLeaf.IsMatch(e.Name))return "含子目录、链接或未知条目";
   if(e.LastWriteTimeUtc>last)last=e.LastWriteTimeUtc;
   markers.Add(e.Name);
  }
  if(!new[]{"index","data_0","data_1","data_2","data_3"}.All(markers.Contains))return "共享组结构不完整";
  if(last>now.AddDays(-days)){
   DateTime changed=Directory.GetLastWriteTimeUtc(dir);
   if(last<=now&&changed<=now){
    var first=last.AddDays(days)>changed.AddDays(7)?last.AddDays(days):changed.AddDays(7);
    nextReview[dir]=first.AddMinutes(1).ToLocalTime().ToString("yyyy-MM-dd HH:mm");
   }
   return Mixed;
  }
  return Directory.GetLastWriteTimeUtc(dir)>now.AddDays(-7)?"共享目录近期变动":"组不完整或无法核实";
 }
 readonly Dictionary<string,string> nextReview=new Dictionary<string,string>(CI);
 internal static string NativeHint(string dir){
  if(dir.StartsWith(Join(Local,@"Google\Chrome\User Data")+"\\",StringComparison.OrdinalIgnoreCase)||
     dir.StartsWith(Join(Local,@"Microsoft\Edge\User Data")+"\\",StringComparison.OrdinalIgnoreCase))
   return "浏览器内按 Ctrl+Shift+Del，仅勾选缓存的图片和文件。可能同时清除近期缓存。";
  if(Eq(Item.Owner(dir),"BaiduNetdisk"))return "仅核对网盘应用内的网页缓存，不要清空同步目录、下载或传输任务。";
  if(Eq(Item.Owner(dir),"Tencent"))return "只检查对应应用内的网页缓存，保留聊天记录、附件和离线文件。";
  if(Eq(Item.Owner(dir),"Steam"))return "网页缓存与游戏下载缓存不同，请勿删除游戏库或下载任务。";
  return "优先使用应用自带的清缓存功能，勿拆删索引。";
 }
 internal void CacheBreakdown(){
  if(CacheDays==0)return;
  var sizes=new Dictionary<string,long>();long eligible=0;
  var directoryReasons=new Dictionary<string,string>(CI);
  var busySizes=new Dictionary<string,long>(CI);
  var mixedSizes=new Dictionary<string,long>(CI);
  var busyNames=new Dictionary<string,string>(CI);
  var cold=DateTime.UtcNow.AddDays(-CacheDays);
  foreach(var g in Rows)foreach(var f in g.Files){
   if(f.Stamp>cold||!(f.Cold!=null||f.Block!=null||f.Kind=="应用缓存"||f.Kind=="扩展缓存")||!browserPath.IsMatch(f.Location))continue;
   if(f.Block!=null||f.Cold!=null)eligible+=f.Bytes;
   string dir=Path.GetDirectoryName(f.Location),reason;
   if(f.Block!=null)reason="可核对 · 整组网页缓存";
   else if(f.Cold!=null)reason="可核对 · "+f.Kind;
   else if(blockReasons.TryGetValue(dir,out reason))reason="保护 · "+reason;
   else {
    if(!directoryReasons.TryGetValue(dir,out reason)){
     if(InUse(dir))reason="保护 · 检测到相关程序运行或进程状态未知";
     else if(!CacheProof.Shape(dir)||Item.ProtectedPath(dir))reason="保护 · 特殊位置或索引";
     directoryReasons[dir]=reason;
    }
    if(reason==null){
     CacheProof p;
     if(!CacheProof.Entry.IsMatch(f.Name))reason="保护 · 非独立条目";
     else reason=cacheChecks.TryGetValue(dir,out p)&&p!=null?"保护 · 成对数据、格式或占用核验未通过":"保护 · 目录或索引较新、缺失或被占用";
    }
   }
   long bytes;sizes.TryGetValue(reason,out bytes);sizes[reason]=bytes+f.Bytes;
   if(reason=="保护 · 检测到相关程序运行或进程状态未知"){
    string owner;
    if(!busyNames.TryGetValue(dir,out owner)){
     string proc=ProcessMatch(dir)??"状态未知";
     owner=Item.Owner(dir)+"  ·  "+proc+(Eq(proc,"msedgewebview2.exe")?"（共享组件，无法确定具体应用是否占用）":"");busyNames[dir]=owner;
    }
    busySizes.TryGetValue(owner,out bytes);busySizes[owner]=bytes+f.Bytes;
   }else if(reason=="保护 · "+Mixed){
    mixedSizes.TryGetValue(dir,out bytes);mixedSizes[dir]=bytes+f.Bytes;
   }
  }
  long total=sizes.Values.Sum();
  EngineLines.Add("网页和代码缓存  ·  扫描结果中 "+CacheDays+" 天未修改的文件，共 "+Item.Format(total)+"，可手动核对 "+Item.Format(eligible)+"，保护 "+Item.Format(total-eligible)+"。按首个判断条件统计，已包含在前面的结果中。");
  foreach(var pair in sizes.OrderByDescending(p=>p.Value))EngineLines.Add("    "+pair.Key+"    "+Item.Format(pair.Value));
  if(busySizes.Count>0){
   EngineLines.Add("运行中的应用  ·  按名称匹配，非占用证明。正常退出对应应用后重新扫描，勿强制结束系统进程。下列容量已计入保护项。");
   foreach(var pair in busySizes.OrderByDescending(x=>x.Value))EngineLines.Add("    关联  "+pair.Key+"    "+Item.Format(pair.Value));
  }
  if(mixedSizes.Count>0){
   EngineLines.Add("新旧混合缓存  ·  仅统计旧条目。以下时间假设整组不再写入，届时仍需重新核验。");
   foreach(var pair in mixedSizes.OrderByDescending(x=>x.Value)){
    string when;bool known=nextReview.TryGetValue(pair.Key,out when);
    EngineLines.Add("    混合  "+Item.Owner(pair.Key)+"    "+Item.Format(pair.Value)+(known?"    最早复查 "+when:"    时间异常")+"    "+NativeHint(pair.Key));
   }
  }
 }
}
