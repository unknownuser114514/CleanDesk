using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

public partial class Item {
 public bool TempGroup {get{return Kind=="临时文件"&&Name=="%TEMP%"&&Files.Count!=0;}}
 public long SelectableBytes {get{return Info?0:TempGroup?Files.Where(f=>!f.Info).Sum(f=>f.Bytes):Bytes;}}
 void GroupTemp(){
  Label="Windows 临时区";Origin="清屿";
  foreach(var f in Files){
   f.Label=Label;
   bool ready=!f.Saved&&!f.Info&&!protectedLocation.IsMatch(f.Location)&&Removal.Capture(f);
   f.Classify(this,ready?0:3,"用户临时文件",ready?"请先关闭应用、完成安装和更新，永久删除无法撤销。":"此项无法勾选，将留在原处。",
      ready?"位于 %TEMP% 内，扫描时可独占读取并核验文件身份。":"文件正在使用、可能含重要数据或未通过安全检查。");
  }
  int available=Files.Count(f=>!f.Info);
  Classify(this,0,"用户临时文件 · 可选 "+available+" 项","先关闭程序并完成安装和更新。永久删除无法撤销。",
    "含子目录，共 "+Count+" 项，保护 "+(Count-available)+" 项。大小仅统计可选文件，保留根目录。");
 }
 public bool EmptyFolder {get{return Kind=="空临时目录";}}
}

public partial class Scan {
 // Win+R expands TEMP, while GetTempPath may prefer TMP.
 internal static string UserTemp {
  get {
   try{
    string raw=Environment.GetEnvironmentVariable("TEMP");
    if(String.IsNullOrWhiteSpace(raw))return null;
    string p=Environment.ExpandEnvironmentVariables(raw).TrimEnd('\\');
    if(!LocalFixed(p)||p.Length<=3||!Eq(Path.GetFullPath(p),p)||!Directory.Exists(p))return null;
    if(!Regex.IsMatch(Leaf(p),@"(?i)^(temp|tmp|temporary files|[a-z0-9._-]+[_-]temp)$"))return null;
    if(new[]{Home,Local,Roam,Docs,DesktopPath,Downloads,KnownSaved,Common,Windir}.Any(x=>Eq(x,p)))return null;
    if(Under(p,Windir)||Under(p,Common)||!Allowed(p))return null;
    return p;
   }catch{return null;}
  }
 }
 internal static bool InTemp(string path){
  string root=UserTemp;
  return root!=null&&!Eq(path,root)&&Under(path,root);
 }
 internal static bool DisposableTemp(string p,DateTime stamp,bool folder){
  if(!InTemp(p))return false;
  string rel=p.Substring(UserTemp.Length+1);
  if(Regex.IsMatch(rel,@"(?i)(^|\\)(autosave|autorecover|backup|recovery|restore|saved|saves|session(s)?|pending|updates?|installer|unsavedfiles|\.git|\.ssh|\.aws|\.workbuddy|\.codex|\.gnupg|\.claude|\.cursor)(\\|$)"))return false;
  if(Regex.IsMatch(Leaf(p),@"(?i)(^~\$|autosav|recover|unsaved|backup|pending|\.part\.|\.crdownload\.)"))return false;
  double days=(DateTime.UtcNow-stamp).TotalDays;
  if(folder)return days>=7&&Regex.IsMatch(Leaf(p),@"(?i)^(?:\{?[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\}?|(?:tmp|scoped_dir)[_.-]?[0-9a-f_-]{6,}|[0-9a-f]{6,}\.tmp)$");
  // No minimum age or extension allow-list for ordinary files in the user's TEMP.
  return !Regex.IsMatch(Leaf(p),@"(?i)(^\.env($|\.)|^id_(rsa|ed25519)|\.(docx?|docm|xlsx?|xlsm|pptx?|pptm|pdf|od[ts]|rtf|asd|wbk|bak|backup|sav|save|srm|db|sqlite3?|kdbx|pem|key|pfx|p12|part|crdownload|download|partial|sys)$)");
 }
 void EmptyTempCandidate(string path){
  // Only expose an explicitly listed, already empty temporary child directory.
  // Never prune ancestors or directories that become empty during this run.
  try{
   if(!InTemp(path))return;
   var d=new DirectoryInfo(path);
   var stamp=d.LastWriteTimeUtc;
   if(!DisposableTemp(path,stamp,true)||!Allowed(path)||d.EnumerateFileSystemInfos().Any())return;
   var row=new Item{Kind="空临时目录",Name="%TEMP% · 空临时目录",Location=path,Reason="已空置的临时子目录，至少 7 天未修改，名称符合临时目录格式。"};
   row.Files.Add(new Item{Kind=row.Kind,Location=path,Name=d.Name,Stamp=stamp,Reason=row.Reason});
   Rows.Add(row);
  }catch(Exception e){Gap(path,e);}
 }
 internal void UserTempArea(){
  string root=UserTemp;
  if(root==null){EngineLines.Add("%TEMP% 未设置、无法访问或指向非标准目录，跳过该目录。");return;}
  Inventory(root,"临时文件","%TEMP%","用户临时区。保留根目录、恢复数据及仍在使用的文件。");
  EngineLines.Add("%TEMP%  ·  "+root+"  ·  文件合并至建议清理。占用与受保护文件不可选，始终保留根目录。");
 }
}
