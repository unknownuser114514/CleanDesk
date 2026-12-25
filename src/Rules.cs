using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

public partial class Scan {
 class Rule {
  internal string App,Pattern;
  internal Regex Folder,File;
 }
 Dictionary<string,List<Rule>> ruleMap=new Dictionary<string,List<Rule>>(CI);
 int sections,accepted,expanded; HashSet<string> winMatches=Set();
 const string WinKey="Winapp2";
 static string Glob(string s){
  return Regex.Escape(s).Replace(@"\*",@"[^\\]*").Replace(@"\?",@"[^\\]");
 }
 static Regex FilterRegex(string pattern){return new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(80));}
 static Regex HotPattern(string pattern){return new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled,TimeSpan.FromMilliseconds(100));}
 static Regex Sensitive=HotPattern(@"(?i)(^|\\)(auth|backup|backups|sessions?|storage|local storage|session storage|indexeddb|passwords?|password manager|web storage|user data\\[^\\]+\\extensions|history|cookies?|credentials|recovery|workspaceStorage|wallet|identity|secrets|downloads?|autosave|databases?|profile backups|saves?|cache2\\doomed|keyring|service worker|mod[s]?|vault|accounts?|transactions?)(\\|$)|\.(sqlite\d*|sav|save|db|mdb|key|pem|pfx|docx?|xlsx?|pptx?|pdf|py|ps1|exe|dll|sys|iso|wav|mp4|jpe?g|gif|svg|png|bat|cmd|ini|cfg|vdf|js|xml|json|ldb|dat|bak|kdbx|crdownload)$");
 static Regex Diagnostic=HotPattern(@"\.(log(?:\.\d+)?(?:\.gz)?|tmp|temp|dmp|mdmp|hdmp|etl|wer|trace)$|[_.-]log\.txt$");
 static Regex CacheHint=HotPattern(@"cache|crashpad|crashreports|\\(temp|tmp|dump|logs?|crashdumps|reports|diagnostics|traces)(\\|$)");
 void ReadRules(){
  string[] lines;
  var path=Join(Base,"Winapp2.ini");
  using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
   if(stream.Length!=1829879)throw new InvalidDataException("Winapp2 规则大小异常");
   using(var sha=System.Security.Cryptography.SHA256.Create()){
    if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!="BF106CA3B4205E6B1B18F802CBAAE430B67A5CD6591CF64DC293757EC78F60E9")
     throw new InvalidDataException("Winapp2 规则校验失败");
   }
   stream.Position=0;
   using(var reader=new StreamReader(stream,Encoding.UTF8,true))lines=reader.ReadToEnd().Split('\n');
  }
  string title=null;var specs=new List<string>();bool skip=false;
  foreach(string raw in lines.Concat(new[]{"[end]"})){
   string l=raw.Trim();
   if(l.StartsWith("[")&&l.EndsWith("]")){
    if(title!=null){
     sections++;
     if(!skip&&!Regex.IsMatch(title,@"(?i)password|autofill|cookies?|form data|bookmark|credentials?|recovery|backup|history|privacy|profiles?|session|tokens?|saved data|usernames?|chat log|recent files|recent documents|clipboard|sync data|license|wallet|restore|windows update|saved games|registry|event log|game saves|installer cache"))
      foreach(string spec in specs)Register(title,spec);
    }
    specs.Clear();skip=false;title=l.Trim('[',']',' ','*');continue;
   }
   if(Regex.IsMatch(l,@"(?i)^(Warning|ExcludeKey\d*|ExcludeKey|NotDetect\w*)="))skip=true;
   if(Regex.IsMatch(l,@"(?i)^FileKey\d+="))specs.Add(l.Substring(l.IndexOf('=')+1));
  }
 }
 void Register(string title,string specification){
  string[] a=specification.Split('|');
  if(a.Length<2||a.Length>3||a[0].Contains("..")||a[0].Contains(":")||a[0].Contains("/")||a[0].Contains("\t")||a[1].IndexOfAny(new[]{'\\','/',':','%'})>=0)return;
  if(a.Length==3&&!Regex.IsMatch(a[2],"^(REMOVESELF|RECURSE)$",RegexOptions.IgnoreCase))return;
  var m=Regex.Match(a[0],@"^%(\w+)%\\(.+)$");if(!m.Success)return;
  var rel=m.Groups[2].Value.TrimEnd('\\');var scope=m.Groups[1].Value.ToLowerInvariant();
  if(rel.Length==0||rel.Contains("%")||rel.Contains(@"\\")||rel.IndexOfAny(new[]{'\n','\r','"'})>=0)return;
  if(!(CacheHint.IsMatch("\\"+rel+"\\")||a[1].Split(';').Any(x=>Diagnostic.IsMatch(x))))return;
  var bases=new List<string>();
  switch(scope){
   case "appdata":bases.Add(Roam);break;
   case "localappdata":bases.Add(Local);break;
   case "locallowappdata":bases.Add(Join(Home,@"AppData\LocalLow"));break;
   case "programdata":bases.Add(Common);break;
   case "userprofile":if(!rel.StartsWith("."))return;bases.Add(Home);break;
   case "programfiles":
    if(rel.StartsWith("Steam\\",StringComparison.OrdinalIgnoreCase)&&steam.Count>0){bases.AddRange(steam);rel=rel.Substring(6);}
    else {bases.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));bases.Add(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));}break;
   default:return;
  }
  if(Regex.IsMatch(rel,@"(?i)(^|\\)(\.workbuddy|\.git|\.ssh|\.aws|\.codex|\.gnupg|WindowsApps|winsxs|Microsoft\\(Protect|Vault|Credentials|Crypto)|Windows Defender[^\\]*|DriverStore|System32|Package Cache)(\\|$)"))return;
  var masks=a[1].Split(';').Where(x=>x.Length>0).Select(x=>x=="*.*"?"*":x).ToArray();
  if(masks.Length==0)return;
  accepted++;
  foreach(string root in bases.Distinct(CI)){
   if(String.IsNullOrEmpty(root))continue;
   var start=root;foreach(string part in rel.Split('\\')){
    if(part.Contains("*")||part.Contains("?"))break;
    start=Join(start,part);
   }
   if(!Directory.Exists(start))continue;
   if(!ruleMap.ContainsKey(start))ruleMap[start]=new List<Rule>();
   ruleMap[start].Add(new Rule{App=title,Pattern=specification,Folder=FilterRegex("^"+Glob(Join(root,rel))+(a.Length==3?@"(?:\\.*)?":"")+"$"),File=FilterRegex("^(?:"+String.Join("|",masks.Select(x=>Glob(x)))+")$")});
   expanded++;
  }
 }
 void MatchRules(string dir,string[] fs){
  if(fs.Length==0||ruleMap.Count==0)return;
  for(string start=dir;start!=null;start=Path.GetDirectoryName(start)){
   List<Rule> found;if(!ruleMap.TryGetValue(start,out found))continue;
   foreach(var r in found){
    try{
     if(!r.Folder.IsMatch(dir))continue;
     bool cacheFolder=CacheHint.IsMatch(dir);
     foreach(var f in fs){
      if(Cancel)return;
      if(!r.File.IsMatch(Leaf(f))||Sensitive.IsMatch(f)||(!cacheFolder&&!Diagnostic.IsMatch(f)))continue;
      winMatches.Add(r.App);
      Observe(WinKey,f,r.App,"Winapp2 · "+r.App);
     }
    }catch(RegexMatchTimeoutException){ruleTimeouts++;}
   }
  }
 }
 int ruleTimeouts;
}
