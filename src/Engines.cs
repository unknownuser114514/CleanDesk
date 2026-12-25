using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using System.Security.Principal;

public partial class Scan {
 public static bool Elevated{get{return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);}}
 public static void Verify(string path,string digest){
  using(var file=File.OpenRead(path))using(var sha=SHA256.Create())
   if(!Eq(BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""),digest))throw new InvalidDataException("文件校验不匹配 "+Leaf(path));
 }
 public List<string> EngineLines=new List<string>();public int Failed;
 public void TryEngine(string name,Action action){
  if(Cancel)return; Status="调用 "+name+" · 只读扫描";
  try{action();}catch(Exception ex){Failed++;EngineLines.Add(name+" 未完成 · "+ex.GetBaseException().Message);}
 }
 class Hit{public string Source,Path,App,Reason,Kind,Keep;}
 Dictionary<string,List<Hit>> hits=new Dictionary<string,List<Hit>>(CI);
 Dictionary<string,HashSet<string>> byEngine=new Dictionary<string,HashSet<string>>(CI);
 void Observe(string source,string path,string app,string reason,string kind=null,string keep=null){
  if(Cancel||String.IsNullOrEmpty(path))return;
  if(!byEngine.ContainsKey(source))byEngine[source]=Set();
  if(!byEngine[source].Add(path))return;
  if(!hits.ContainsKey(path))hits[path]=new List<Hit>();
  hits[path].Add(new Hit{Source=source,Path=path,App=app,Reason=reason,Kind=kind,Keep=keep});
 }
 void LocalDiagnostics(string dir,IEnumerable<string> filesInDir){
  if(!(Under(dir,Local)||Under(dir,Roam)||Under(dir,Join(Home,@"AppData\LocalLow"))))return;
  if(!CacheHint.IsMatch(dir)&&!Regex.IsMatch(dir,@"(?i)\\(crashes|crashreports|reports|diagnostics|crashdumps|dumps)(\\|$)"))return;
  foreach(string f in filesInDir){
   if(!Diagnostic.IsMatch(Leaf(f))||Sensitive.IsMatch(f))continue;
   Observe("CleanDesk",f,Item.Owner(f),"匹配本地应用诊断或临时目录及文件类型。","临时痕迹");
  }
 }
 void ExternalResults(){
  Status="正在合并本地规则";
  var index=new Dictionary<string,Item>(CI);
  foreach(var g in Rows)foreach(var f in g.Files)index[f.Location]=f;
  var buckets=new Dictionary<string,Item>(CI);
  var merged=new Dictionary<string,int>(CI);var added=new Dictionary<string,int>(CI);
  foreach(var kv in hits){
   if(Cancel)return;
   string p=kv.Key;var sources=kv.Value;
   var top=sources.FirstOrDefault(h=>h.Source=="CleanDesk")??sources[0];
   try{
    Item file;bool existing=index.TryGetValue(p,out file);
    if(!existing){
     if(!CheckPreview(p))continue;
     var fi=new FileInfo(p);
     if(!fi.Exists||(fi.Attributes&(FileAttributes.Hidden|FileAttributes.Offline|FileAttributes.ReparsePoint|FileAttributes.ReadOnly|FileAttributes.System))!=0)continue;
     string kind=top.Kind??(Diagnostic.IsMatch(p)?"扩展诊断":"扩展缓存");
     string baseDir=Path.GetDirectoryName(p);
     string app=top.App;
     if(kind=="扩展缓存")baseDir=CacheRoot(p);
     string reason=top.Reason;
     var key=kind+"\t"+app+"\t"+baseDir;
     Item row;if(!buckets.TryGetValue(key,out row)){
      row=new Item{Kind=kind,Name=app,Location=baseDir,Reason=reason};
      buckets.Add(key,row);
     }
     file=new Item{Kind=kind,Name=fi.Name,Location=p,Stamp=fi.LastWriteTimeUtc,Bytes=fi.Length,Reason=reason,Other=top.Keep};
     row.Files.Add(file);row.Bytes+=fi.Length;index[p]=file;files.Add(p);
    }
    file.Origin=String.Join(" + ",sources.Select(h=>h.Source).OrderBy(x=>x));
    foreach(var h in sources){
     if(!merged.ContainsKey(h.Source)){merged[h.Source]=0;added[h.Source]=0;}
     merged[h.Source]++;if(!existing&&h==top)added[h.Source]++;
    }
   }catch(Exception e){Gap(p,e);}
  }
  Rows.AddRange(buckets.Values);
  EngineLines.Add("Winapp2 261121   ·   "+sections+" 个规则组中筛入 "+accepted+" 条 FileKey，展开 "+expanded+" 个本机路径规则，命中 "+winMatches.Count+" 组。超时 "+ruleTimeouts+" 次");

  foreach(var key in new[]{"Winapp2","CleanDesk"}){
   int n=merged.ContainsKey(key)?merged[key]:0;int fresh=added.ContainsKey(key)?added[key]:0;
   EngineLines.Add(key+"   ·   匹配并收录 "+n+" 个文件，去重后新增 "+fresh+" 个");
  }
 }
 static string CacheRoot(string p){
  var path=Path.GetDirectoryName(p);
  var m=Regex.Match(path,@"^(.+?\\(?:Cache|Code Cache|GPUCache|Cache_Data|Crashpad|CacheStorage))(?:\\|$)",RegexOptions.IgnoreCase);
  return m.Success?m.Groups[1].Value:path;
 }
}
