using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Security.Cryptography;

public partial class Scan {
 static readonly Regex package=new Regex(@"(?i)\.(exe|msi|msix|zip|7z|rar|iso|dmg|tar\.gz)$",RegexOptions.Compiled);
 static readonly Regex reserved=new Regex(@"(?i)\\(\.[^\\]+|windows|program files( \(x86\))?|programdata|appdata|onedrive[^\\]*|dropbox|backups?|saves?|saved games|savegames|steamapps|userdata|vault|credentials|recovery|temp|tmp|node_modules|vendor|projects?|source|src|bin|obj|packages|cache|drivers?|windowsapps|tools|games|portable|cleandesk[^\\]*)(\\|$)",RegexOptions.Compiled);
 internal static bool PackageArea(string dir,int depth){
  if(!LocalFixed(dir)||depth<0||depth>5||reserved.IsMatch(dir)||Under(dir,Base.TrimEnd('\\')))return false;
  for(int i=0;i<=depth&&dir!=null;i++,dir=Path.GetDirectoryName(dir)){
   if(Eq(dir,Home)||dir.Length<=3||Directory.Exists(Join(dir,".git")))return false;
   if((i==0&&Eq(dir,DesktopPath))||Eq(dir,Downloads)||extraDownloads.Contains(dir))return true;
  }
  return false;
 }
 internal static bool PackagePath(string path,int depth){
  if(Regex.IsMatch(Leaf(path),@"(?i)(backup|restore|recovery|vault|password|credentials|secrets|wallet|存档|备份|恢复|密码)")||!package.IsMatch(Leaf(path))||!PackageArea(Path.GetDirectoryName(path),depth)||!Allowed(path))return false;
  var a=File.GetAttributes(path);
  return (a&(FileAttributes.System|FileAttributes.Hidden|FileAttributes.Encrypted|FileAttributes.Offline|FileAttributes.ReparsePoint|FileAttributes.Directory))==0;
 }
 readonly HashSet<string> packageNames=Set();
 internal void IndexDownloads(string dir,IEnumerable<string> list){
  if(!Deep||!(Under(dir,Downloads)||Eq(dir,DesktopPath)||extraDownloads.Any(r=>Under(dir,r))))return;
  foreach(var path in list){
   if(Cancel)return;
   if(!package.IsMatch(Leaf(path))||!packageNames.Add(path))continue;
   try{
    var fi=new FileInfo(path);
    if(fi.Length>=1048576&&PackagePath(path,DownloadDepth))downloads.Add(fi);
   }catch(Exception e){Gap(path,e);}
  }
 }
 string ContentId(FileInfo file,bool sample){
  if(Cancel)return null;
  try{
   if(!PackagePath(file.FullName,DownloadDepth))return null;
   using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.Read))
   using(var h=SHA256.Create()){
    if(stream.Length!=file.Length)return null;
    byte[] buf=new byte[65536];
    if(sample){
     if(stream.Read(buf,0,32768)!=32768)return null;
     stream.Seek(-32768,SeekOrigin.End);
     if(stream.Read(buf,32768,32768)!=32768)return null;
     return Convert.ToBase64String(h.ComputeHash(buf));
    }
    int n;
    while((n=stream.Read(buf,0,buf.Length))>0){
     if(Cancel)return null;
     h.TransformBlock(buf,0,n,buf,0);
    }
    h.TransformFinalBlock(buf,0,0);
    return Convert.ToBase64String(h.Hash);
   }
  }catch(Exception e){Gap(file.FullName,e);return null;}
 }
 // Compound files also include documents. Verify the root storage class,
 // without loading, installing or executing the package.
 static bool MsiDatabase(string path){
  using(var stream=File.OpenRead(path))using(var r=new BinaryReader(stream)){
   if(stream.Length<1024||r.ReadUInt64()!=0xe11ab1a1e011cfd0UL)return false;
   stream.Position=26;
   int version=r.ReadUInt16();
   if(r.ReadUInt16()!=0xfffe)return false;
   int shift=r.ReadUInt16();
   if(!(version==3&&shift==9||version==4&&shift==12))return false;
   stream.Position=48;
   long root=((long)r.ReadUInt32()+1)<<shift;
   if(root>stream.Length-128)return false;
   stream.Position=root+66;
   if(r.ReadByte()!=5)return false;
   stream.Position=root+80;
   return new Guid(r.ReadBytes(16))==new Guid("000c1084-0000-0000-c000-000000000046");
  }
 }
 internal static bool InstallerLabel(string label){
  return Regex.IsMatch(label,@"(?i)setup|installer|安装程序|安装包|installshield|bootstrapper")&&
       !Regex.IsMatch(label,@"(?i)uninstall|unins\d|卸载|portable|便携|单文件|repair|修复");
 }
 // Never use a filename alone to recommend removal of a portable executable.
 internal static string DuplicateKind(string path,string kept){
  string ext=Path.GetExtension(path).ToLowerInvariant();
  string fallback=ext==".exe"||ext==".msi"||ext==".msix"?"重复程序":"重复归档";
  if(!Eq(ext,Path.GetExtension(kept)))return fallback;
  try{
   if(ext==".msi"){
    if(MsiDatabase(path))return "重复安装包";
   }else if(ext==".exe"){
    var vi=System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
    string label=vi.FileDescription+" "+vi.ProductName+" "+vi.OriginalFilename+" "+vi.InternalName;
    if(InstallerLabel(label))return "重复安装包";
   }else if(ext==".msix"){
    using(var stream=File.OpenRead(path))
    using(var zip=new System.IO.Compression.ZipArchive(stream,System.IO.Compression.ZipArchiveMode.Read)){
     if(zip.GetEntry("AppxManifest.xml")!=null&&zip.GetEntry("AppxBlockMap.xml")!=null&&zip.GetEntry("[Content_Types].xml")!=null)return "重复安装包";
    }
   }
  }catch{}
  return fallback;
 }
 internal void ComparePackages(){
  int samples=0,full=0,matches=0;
  foreach(var group in downloads.Where(x=>!files.Contains(x.FullName)).GroupBy(x=>x.Length).Where(g=>g.Count()>1)){
   if(Cancel)return;
   var ready=new List<FileInfo>();
   foreach(var block in group.GroupBy(f=>ContentId(f,true))){
    samples+=block.Count();
    if(block.Key!=null&&block.Count()>1)ready.AddRange(block);
   }
   var known=new Dictionary<string,string>();
   foreach(var f in ready.OrderBy(x=>x.CreationTimeUtc).ThenBy(x=>x.FullName,CI)){
    if(Cancel)return;
    string key=ContentId(f,false);full++;if(key==null)continue;
    string keep;
    if(!known.TryGetValue(key,out keep)){known.Add(key,f.FullName);continue;}
    int before=Rows.Count;
    Add(f.FullName,DuplicateKind(f.FullName,keep),f.Name,"完整 SHA-256 一致，保留较早副本 "+keep,0,true);
    if(Rows.Count>before){
     Item dup=Rows[before].Files.Single();
     dup.Other=keep;dup.PackageDepth=DownloadDepth;dup.PackageHash=key;matches++;
    }
   }
  }
  EngineLines.Add("下载查重  ·  下载目录向下 "+DownloadDepth+" 层，桌面仅顶层。收录 "+downloads.Count+" 项，首尾比对 "+samples+" 项，全文校验 "+full+" 项，重复 "+matches+" 项。");
 }
}
public partial class Item {
 internal int PackageDepth;
 internal string PackageHash,KeepSnapshot;
 internal bool PackagePair(){
  try{return Grade==(Kind=="重复安装包"?0:2)&&Bytes>=1048576&&!String.IsNullOrEmpty(PackageHash)&&!String.IsNullOrEmpty(Other)&&
   !String.Equals(Location,Other,StringComparison.OrdinalIgnoreCase)&&Scan.PackagePath(Location,PackageDepth)&&Scan.PackagePath(Other,PackageDepth);}
  catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}catch(System.Security.SecurityException){return false;}
 }
}
