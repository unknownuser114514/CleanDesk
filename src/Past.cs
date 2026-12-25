using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Collections.Generic;

public partial class Scan {
 string hubSummary="";
 public static bool MapMatch(string path,string other){
  if(!Allowed(path)||!Allowed(other)||!Eq(Path.GetExtension(other),".vpk"))return false;
  using(var s=File.OpenRead(path))using(var zip=new ZipArchive(s,ZipArchiveMode.Read)){
   if(zip.Entries.Count!=1)return false;
   var entry=zip.Entries[0];
   if(!Eq(entry.FullName,Leaf(other))||entry.Length<=0||entry.Length>1073741824)return false;
   using(var a=entry.Open())using(var b=File.OpenRead(other)){
    if(b.Length!=entry.Length)return false;
    byte[] x=new byte[65536],y=new byte[x.Length];long left=b.Length;
    while(left>0){
     int n=a.Read(x,0,(int)Math.Min(left,x.Length));if(n<=0||b.Read(y,0,n)!=n)return false;
     for(int i=0;i<n;i++)if(x[i]!=y[i])return false;
     left-=n;
    }
    return a.ReadByte()==-1;
   }
  }
 }
 static string VersionOf(string p){
  var info=FileVersionInfo.GetVersionInfo(p);
  string v=info.ProductVersion??"";
  if(!Regex.IsMatch(v,@"^\d+(\.\d+){2,3}$")||String.IsNullOrWhiteSpace(info.ProductName))return "";
  if(v.Split('.').Length==4&&v.EndsWith(".0"))v=v.Substring(0,v.Length-2);
  return Norm(info.ProductName)+" "+v;
 }
 static bool SameVersion(string p,string other){
  if(!Allowed(p)||!Allowed(other))return false;
  string a=VersionOf(p);return a!=""&&a==VersionOf(other);
 }
 public static bool PastValid(Item f){
  if(f.Kind=="旧诊断")return Available(f.Location);
  if(f.Kind!="安装副本"&&f.Kind!="地图副本"&&f.Kind!="更新副本")return true;
  if(!Available(f.Location)||String.IsNullOrEmpty(f.Other)||!Allowed(f.Other)||Eq(f.Location,f.Other))return false;
  if(f.Kind=="地图副本")return MapMatch(f.Location,f.Other);
  if(f.Kind=="安装副本")return SameVersion(f.Location,f.Other)&&!Directory.Exists(Join(Path.GetDirectoryName(f.Location),"pending"));
  return false;
 }
 void Specific(string file,string kind,string title,string reason,string other=null){
  if(Cancel||!File.Exists(file))return;
  int count=Rows.Count;Add(file,kind,title,reason,-1,true);
  if(Rows.Count>count)Rows.Last().Files[0].Other=other;
 }
 void Past(){
  Status="核对更新器、安装副本和地图";
  string root=Join(Windir,"SystemTemp");
  int errors;var groups=Hub.Find(root,out errors);hubSummary=Hub.Summary(groups,errors);
  foreach(var pair in groups){
   foreach(var f in pair.Value)
    Specific(f.FullName,"更新副本","G HUB · 系统暂存包",pair.Value.Count+" 份内容一致，保留系统更新状态。");
  }
  foreach(string line in Updaters()){
   var a=line.Split('|');string dir=Join(Local,a[0]),p=Join(dir,"installer.exe");
   try{
    if(!File.Exists(p)||!Allowed(p))continue;
    bool ok=File.Exists(a[1])&&SameVersion(p,a[1])&&File.GetLastWriteTimeUtc(p)<DateTime.UtcNow.AddDays(-7)&&!Directory.Exists(Join(dir,"pending"))&&Available(p);
    Specific(p,"安装副本",a[0]+" · 安装包",ok?"已装程序与安装包产品、版本相同，超过 7 天，未见 pending。":"近期更新、有待处理目录或无法核对当前版本，保留。",ok?a[1]:null);
   }catch(Exception e){Gap(p,e);}
  }
  string maps=Join(Roam,@"5E对战平台\maps");
  if(Directory.Exists(maps)&&Normal(maps))foreach(string p in Children(maps,false)){
   if(Cancel)return;
   if(!Eq(Path.GetExtension(p),".zip"))continue;
   string match=null;
   try{
    if(File.GetLastWriteTimeUtc(p)<DateTime.UtcNow.AddDays(-7)&&Available(p))
    foreach(string lib in steam.Select(z=>Join(z,"steamapps")).Concat(libraries).Distinct(CI)){
     string installed=Join(lib,@"common\Counter-Strike Global Offensive\game\csgo\maps\"+Path.GetFileNameWithoutExtension(p)+".vpk");
     if(File.Exists(installed)&&MapMatch(p,installed)){match=installed;break;}
    }
   }catch(Exception e){Gap(p,e);}
   Specific(p,"地图副本","5E · "+Leaf(p),match==null?"近期下载或无法核实唯一地图副本，保留。":"已超过 7 天。压缩包仅含一个 VPK，与已安装地图逐字节相同。",match);
  }
  foreach(string n in new[]{"Player.log","Player-prev.log"}){
   var p=Join(Home,@"AppData\LocalLow\Curve Animation\Liar's Bar\"+n);
   if(File.Exists(p)&&File.GetLastWriteTimeUtc(p)<DateTime.UtcNow.AddDays(-30)&&Available(p))Specific(p,"旧诊断","Liar’s Bar · "+n,"游戏专用日志，至少 30 天未改动。");
  }
  string old=Join(Local,@"Google\Chrome\User Data\Default\Cache\old_Cache_Data_000");
  if(Directory.Exists(old))Add(old,"历史缓存","Chrome · 已轮换缓存","只核对旧目录，保留正在使用的 Cache_Data。",30,true);
 }
}
