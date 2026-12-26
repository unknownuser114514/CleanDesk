using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

public partial class Scan {
 internal const string Edition="公开版";
 internal static string ProfileFile{get{return Join(Base,"CleanDesk.settings.txt");}}
 internal static bool HasSettings{get{return File.Exists(ProfileFile);}}
 static readonly HashSet<string> extraDownloads=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> extraApps=Set(),extraWork=Set(),extraTemp=Set();
 internal void ReadProfile(){
  extraDownloads.Clear();
  if(!HasSettings)return;
  try{
   var f=new FileInfo(ProfileFile);
   if(f.Length>32768||(f.Attributes&(FileAttributes.ReparsePoint|FileAttributes.Offline))!=0)throw new InvalidDataException();
   foreach(var line in File.ReadLines(f.FullName).Take(100)){
    var parts=line.Split('|');if(parts.Length!=2)continue;
    if(ReadLimit(parts[0],parts[1].Trim()))continue;
    string p=parts[1].Trim().TrimEnd('\\');
    try{
     if(!LocalFixed(p)||p.Length<=3||!Directory.Exists(p)||!Allowed(p)||new[]{Home,DesktopPath,Docs,Windir,Common,Local,Roam}.Any(x=>Eq(x,p)))continue;
     switch(parts[0]){
      case "apps":extraApps.Add(p);break;
      case "workspace":extraWork.Add(p);break;
      case "temp":extraTemp.Add(p);break;
      case "downloads":extraDownloads.Add(p);break;
      case "steam":if(Directory.Exists(Join(p,"steamapps")))steam.Add(p);break;
     }
    }catch(Exception e){Gap(p,e);}
   }
   EngineLines.Add("本机配置  ·  软件位置 "+extraApps.Count+"，下载位置 "+extraDownloads.Count+"，工作区 "+extraWork.Count+"，额外临时区 "+extraTemp.Count);
  }catch{EngineLines.Add("未能读取本机配置，使用通用规则。");}
 }
 void InspectProfile(){
  foreach(var root in extraWork)InspectWorkBuddy(root);
  foreach(var dir in extraTemp){
   if(Cancel)return;
   Add(dir,"个人临时区",Leaf(dir),"额外配置位置，仅供检查。",0,true,p=>Regex.IsMatch(p,@"(?i)\.(tmp|temp|dmp|log|trace|part|crdownload)$"));
  }
  // Walk collects all configured downloads in deep mode; no second directory pass.
 }
}