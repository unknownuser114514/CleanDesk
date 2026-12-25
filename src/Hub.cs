using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;

public static class Hub {
 public static bool Plain(string path){
  for(string p=path;p!=null;p=Path.GetDirectoryName(p))
   if((File.GetAttributes(p)&(FileAttributes.Offline|FileAttributes.ReparsePoint))!=0)return false;
  return true;
 }
 public static string Digest(Stream stream){
  using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
 }
 public static string Identify(FileInfo f){
  if(!Regex.IsMatch(f.Name,@"(?i)^[a-f0-9]{4}(-[a-f0-9]{4}){3}$")||f.Length<8||!Plain(f.FullName))return null;
  using(var s=f.Open(FileMode.Open,FileAccess.Read,FileShare.Read)){
   {
    var r=new BinaryReader(s);
    if(r.ReadUInt32()!=0x20170110)return null;
    int n=r.ReadInt32();if(n<=0||n>1048576||n>s.Length-8)return null;
    string m=Encoding.UTF8.GetString(r.ReadBytes(n));
    if(!m.Contains("LGHUB/lghub_updater.exe")||!m.Contains("LGHUB/version"))return null;
    s.Position=0;
    return Digest(s);
   }
  }
 }
 public static Dictionary<string,List<FileInfo>> Find(string root,out int issues){
  var groups=new Dictionary<string,List<FileInfo>>();issues=0;
  try{
   if(!Plain(root))throw new IOException();
   foreach(var f in new DirectoryInfo(root).EnumerateFiles()){
    try{
     var hash=Identify(f);if(hash==null)continue;
     if(!groups.ContainsKey(hash))groups.Add(hash,new List<FileInfo>());
     groups[hash].Add(f);
    }catch{issues++;}
   }
  }catch{issues++;}
  return groups;
 }
 public static string Summary(Dictionary<string,List<FileInfo>> groups,int issues){
  int n=0,dup=0;long bytes=0;
  foreach(var group in groups.Values){n+=group.Count;dup+=group.Count-1;bytes+=group[0].Length*(group.Count-1);}
  return "G HUB · SystemTemp 已识别 "+n+" 份安装包，其中相同内容的额外副本 "+dup+" 份，共 "+(bytes/1048576.0).ToString("N2")+" MiB。"+(issues>0?"有 "+issues+" 处无法核验，结果不完整。":"")+"已含在系统临时目录中。";
 }
}
