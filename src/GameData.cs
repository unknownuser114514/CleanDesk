using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;

// Derive evidence from the local installation. No global launch arguments or account database.
public partial class Scan {
 readonly Dictionary<string,string> steamNames=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> gamePaths=Set();
 static readonly Regex saveExt=new Regex(@"(?i)\.(sav|save|saves|es3|rpgsave|sl2|hoi4|ck3|eu4|v3|fos|ess|xcomsave|autosave|slot|savegame|sgd|profile|savebackup)$");
 static readonly Regex segment=new Regex(@"(?i)\\(save games|saved games|savegames|saves|savegame|savedgames|user_data|worlds)(\\|$)");
 static readonly Regex configExt=new Regex(@"(?i)\.(cfg|config|vcfg|vcfg_last|ini|vdf|xml|settings|input|profileoptions)$");
 static readonly Regex lowFiles=new Regex(@"(?i)(\.(sav|dat|es3|json|cfg|bin|ini|xml|txt|prefs|log|data|save|db|bak|vdf)$|^player(-prev)?\.log$|^[^.]{1,80}$)");
 static readonly string low=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@"AppData\LocalLow");
 static string GameClass(string p){
  if(Regex.IsMatch(p,@"(?i)\.(scache|shadercache)$|\\(shadercache|shader_cache|gfx|cache|caches|httpcache|gpuCache|shadercachepc|shaders)(\\|$)"))return "游戏运行缓存";
  if(Regex.IsMatch(p,@"(?i)\.(log|dmp|mdmp|trace|etl)$|\\(logs?|crashes|crashreports)(\\|$)"))return "游戏诊断";
  if(configExt.IsMatch(p)||Regex.IsMatch(p,@"(?i)\\(config|settings|cfg)(\\|$)"))return "游戏配置";
  if(saveExt.IsMatch(p)||segment.IsMatch(p))return "游戏存档";
  return "游戏关联数据";
 }
 void GameData(string dir,string title,string evidence,Func<string,bool> filter=null){
  if(Cancel||!LocalFixed(dir)||!Directory.Exists(dir)||!Normal(dir)||!gamePaths.Add(dir))return;
  Add(dir,"游戏关联数据",title+" · 游戏数据",evidence+"。仅表示游戏相关，不据此判断已卸载。",0,true,filter);
 }
 void RecordSteamGame(string id,string text){
  var m=Regex.Match(text,"\"name\"\\s+\"([^\"\\r\\n]{1,120})\"",RegexOptions.IgnoreCase);
  if(m.Success)steamNames[id]=m.Groups[1].Value;
 }
 void SteamProfiles(){
  foreach(string s in steam){
   string root=Join(s,"userdata");
   if(!Directory.Exists(root)||!Normal(root))continue;
   foreach(string account in Children(root,true).Where(Normal))
    foreach(string game in Children(account,true).Where(Normal)){
     string id=Leaf(game);if(!Regex.IsMatch(id,@"^\d+$")||id=="0"||id=="760"||id=="7")continue;
     string title;if(!steamNames.TryGetValue(id,out title))title="Steam · "+id;
     GameData(game,title,"Steam 用户配置或云同步副本",p=>!Regex.IsMatch(p,@"(?i)\\(screenshots|webcache|ugc)(\\|$)"));
    }
  }
  foreach(string lib in libraries){
   string common=Join(lib,"common");if(!Directory.Exists(common)||!Normal(common))continue;
   foreach(string app in Children(common,true).Where(Normal)){
    foreach(var suffix in new[]{"SaveGames","Saves","SaveData","UserData","Profiles",@"Saved\SaveGames",@"Saved\Config"})
     GameData(Join(app,suffix),Leaf(app),"本机游戏库中的存档或设置");
    var game=Join(app,"game");
    if(Directory.Exists(game)&&Normal(game))
     foreach(string module in Children(game,true).Where(Normal))
      GameData(Join(module,"cfg"),Leaf(app),"游戏模块配置",p=>configExt.IsMatch(p));
   }
  }
 }
 void GameFolder(string path,string leaf,IList<string> fs){
  if(leaf=="saved"&&(Under(path,Local)||Under(path,Roam))){
   var title=Leaf(Path.GetDirectoryName(path));
   foreach(var sub in new[]{"SaveGames","Config","SaveData","Profiles"})
    GameData(Join(path,sub),title,"Unreal Engine 本地游戏数据");
  }
  if(leaf=="localstorage_shared"&&Under(path,Local))GameData(path,Leaf(Path.GetDirectoryName(path)),"本地游戏用户设置");
  if(leaf=="settings"&&Under(path,Local)&&Regex.IsMatch(Leaf(Path.GetDirectoryName(path)),@"(?i)^(EA SPORTS|FIFA|Battlefield)"))
   GameData(Path.GetDirectoryName(path),Leaf(Path.GetDirectoryName(path)),"本地游戏设置",p=>lowFiles.IsMatch(Leaf(p))||Path.GetDirectoryName(p)==path);
  if(Under(path,low)&&!Eq(path,low)){
   var parts=path.Substring(low.Length+1).Split('\\');
   if(parts.Length==2&&(!Regex.IsMatch(parts[0],@"(?i)^(Microsoft|Packages|Google|Sun|NVIDIA|Adobe)$"))&&
      (fs.Any(f=>Regex.IsMatch(Leaf(f),@"(?i)^player(-prev)?\.log$")||saveExt.IsMatch(f))||Directory.Exists(Join(path,"Unity"))||Directory.Exists(Join(path,"user_data"))))
    GameData(path,parts[1],"Unity 用户数据目录",p=>lowFiles.IsMatch(Leaf(p))||segment.IsMatch(p));
  }
  if(leaf=="roblox"&&Under(path,Local))GameData(path,"Roblox","玩家设置",p=>Regex.IsMatch(Leaf(p),@"(?i)^GlobalBasicSettings.*\.xml$"));
 }
 void DiscoverGameData(){
  if(String.IsNullOrEmpty(Docs)||!LocalFixed(Docs)||!Directory.Exists(Docs)||!Normal(Docs))return;
  var publisher=Join(Docs,"Paradox Interactive");
  if(Directory.Exists(publisher)&&Normal(publisher))
   foreach(string game in Children(publisher,true).Where(Normal))
    if(!Leaf(game).StartsWith("launcher",StringComparison.OrdinalIgnoreCase))
     GameData(game,Leaf(game),"游戏文档、进度和运行缓存",p=>!Regex.IsMatch(p,@"(?i)\\(mod|mods|workshop|screenshots|music|dlc)(\\|$)"));
  foreach(var game in Children(Docs,true).Where(Normal)){
   if(Cancel)return;
   if(Regex.IsMatch(Leaf(game),@"(?i)^(Battlefield|EA SPORTS|FIFA|Need for Speed|The Witcher|Rockstar Games|Ubisoft|Square Enix|CAPCOM|Larian Studios|Klei|BioWare|Assassin.s Creed|SEGA|BANDAI NAMCO)(\b|$)"))
    GameData(game,Leaf(game),"游戏文档位置",p=>lowFiles.IsMatch(Leaf(p))||segment.IsMatch(p)||Regex.IsMatch(p,@"(?i)\\(profiles|settings)(\\|$)"));
   else if(!Eq(Leaf(game),"My Games")){
    foreach(string part in new[]{"SaveGames","Save Games","Saved Games"})GameData(Join(game,part),Leaf(game),"文档目录内的存档线索");
   }
  }
 }
 void GroupGameData(){
  var revised=new List<Item>();int total=0,saves=0;
  foreach(var g in Rows){
   if(g.Kind!="游戏关联数据"&&g.Kind!="游戏存档"){revised.Add(g);continue;}
   foreach(var group in g.Files.GroupBy(x=>GameClass(x.Location))){
    string label=g.Name.EndsWith(" · 游戏数据")?g.Name.Substring(0,g.Name.Length-" · 游戏数据".Length):g.Name;
    var list=group.ToList();
    foreach(var f in list){f.Kind=group.Key;f.Saved=true;f.Label=label;f.Origin="本地游戏识别";}
    total+=list.Count;if(group.Key=="游戏存档")saves+=list.Count;
    revised.Add(new Item{Kind=group.Key,Location=g.Location,Name=label+" · "+group.Key,Reason=g.Reason,Files=list,Bytes=list.Sum(f=>f.Bytes)});
   }
  }
  Rows=revised;
  EngineLines.Add("游戏识别  ·  "+total+" 个关联文件，其中 "+saves+" 个符合存档特征。进度、配置、缓存和日志分别统计，均禁止删除。");
 }
}