using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
public partial class Item {
 public string Label {get;set;}
 public const string Unknown="来源未确定",SystemName="Windows 系统";
 static readonly Dictionary<string,string> Names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
  {"Yodao","网易有道词典"},{"G HUB","Logitech G HUB"},{"leigod-4c84d169","雷神加速器"},{"leigod","雷神加速器"},{"WeMeet","腾讯会议"},{"LarkShell","飞书"},{"baidunetdisk","百度网盘"},{"perfectworldarena","完美世界竞技平台"},{"riot-client-ux","Riot Client"},
  {"Microsoft.ZuneMusic","Windows 媒体播放器"},{"Microsoft.YourPhone","手机连接"},{"Microsoft.XboxGamingOverlay","Xbox Game Bar"},{"Microsoft.Windows.ContentDeliveryManager",SystemName},{"Microsoft.GamingApp","Xbox"},{"Microsoft.GamingServices","Xbox 游戏服务"},{"Clipchamp.Clipchamp","Clipchamp"},{"Microsoft.GetHelp","Windows 获取帮助"},
  {"AdobeSync","Adobe Creative Cloud"},{"ACPLocal","Adobe Creative Cloud"},{"ACPLocal.Next","Adobe Creative Cloud"},{"AcroCef","Adobe Acrobat"},{"Paradox Interactive Launcher","Paradox Launcher"},{"NVIDIA Shader","NVIDIA"},{"Microsoft DirectX Shader","Windows DirectX"},{"Microsoft.PowerPoint","PowerPoint"},{"NVIDIA Overlay","NVIDIA App"},{"Microsoft.OneAuth","微软账户"},{"Tom Clancy's Rainbow Six Siege","彩虹六号"},{"GeoGebra_Calculator","GeoGebra"},
  {"Code","Visual Studio Code"},{"Code - Insiders","VS Code Insiders"},{"Code.exe","Visual Studio Code"},{"Code Cache",Unknown},
  {"OpenAI.Codex","Codex"},{"com.ccswitch.desktop","CC Switch"},{"com.bigpizzav3.codexplusplus.manager","Codex++"},
  {"@genieworkbuddy-desktop-updater","WorkBuddy"},{"5eclient-updater","5E 对战平台"},{"5EClient","5E 对战平台"},{"5E对战平台","5E 对战平台"},
  {"perfectworldarena-updater","完美世界竞技平台"},{"ocs desktop-updater","OCS Desktop"},{"qoder-cn-updater","Qoder CN"},{"qwen-updater","Qwen"},
  {"EscapeTheBackrooms","Escape the Backrooms"},{"VALORANT","无畏契约"},{"LGHUB","Logitech G HUB"},{"Logitech G HUB","Logitech G HUB"},
  {"NVIDIA Corporation","NVIDIA"},{"D3DSCache","Windows DirectX"},{"Microsoft DirectX Shader Cache","Windows DirectX"},
  {"NVIDIA Shader Cache","NVIDIA"},{"NVIDIA Graphics Drivers","NVIDIA"},{"Microsoft.WindowsStore","Microsoft Store"},{"Microsoft.StorePurchaseApp","Microsoft Store"},
  {"Microsoft.WindowsFeedbackHub","反馈中心"},{"Microsoft.Windows.StartMenuExperienceHost",SystemName},{"MicrosoftWindows.Client.CBS",SystemName},
  {"windows.immersivecontrolpanel",SystemName},{"Windows",SystemName},{"Windows Logs",SystemName},{"Windows Settings",SystemName},
  {"Microsoft.Olk","Outlook"},{"Microsoft.OutlookForWindows","Outlook"},{"Microsoft Outlook For Windows","Outlook"},
  {"Microsoft.Edge","Microsoft Edge"},{"Microsoft.EdgeWebView","Edge WebView2"},{"Microsoft.Windows",SystemName},{"Microsoft.Office","Microsoft Office"},
  {"EpicGamesLauncher","Epic Games Launcher"},{"Epic Games","Epic Games Launcher"},{"Ubisoft Game Launcher","Ubisoft Connect"},
  {"Electronic Arts","EA App"},{"EADesktop","EA App"},{"Google.GoogleUpdater","Google Updater"},{"Google.Chrome","Google Chrome"},
  {"Tencent WeChat","微信"},{"WeChat","微信"},{"xwechat","微信"},{"SogouPY","搜狗输入法"},{"fastpdf_sogou","搜狗 PDF"},
  {"npm-cache","npm"},{"pip","Python · pip"},{"uv","Python · uv"},{"msedge","Microsoft Edge"},{"chrome","Google Chrome"},
  {"Steam","Steam"},{"steamwebhelper","Steam"},{"explorer",SystemName},{"svchost",SystemName},{"dwm",SystemName},
  {"SquirrelTemp","Squirrel 更新器"},{"Games",Unknown},{"User Data",Unknown},{"CrashRpt",Unknown},{"CrashDumps",Unknown},
  {"Temp",Unknown},{"tmp",Unknown},{"Logs",Unknown},{"Default",Unknown},{"Packages",Unknown},{"Programs",Unknown},{"Cache",Unknown}
 };
 static string Pretty(string text){
  if(String.IsNullOrWhiteSpace(text)||Regex.IsMatch(text,@"(?i)^[{(]?[\da-f-]{20,}[)}]?$"))return Unknown;
  string value;return Names.TryGetValue(text,out value)?value:text;
 }
 static string Infer(Item g,Item f){
  string title=g.Name.Split(new[]{" · "},StringSplitOptions.None)[0];
  string path=f.Location??"",name=Path.GetFileName(path);
  if(!String.IsNullOrEmpty(f.Label))return Pretty(f.Label);
  switch(g.Kind){
   case "游戏存档":case "游戏回放":case "游戏残留":case "游戏组件":case "游戏缓存":case "游戏下载":case "创意工坊":case "着色器":
   case "注册表":case "软件残留":case "残留线索":case "旧版本":case "安装副本":case "更新补丁":return Pretty(title);
   case "更新副本":return "Logitech G HUB";
   case "地图副本":return "5E 对战平台";
   case "旧诊断":return "Liar’s Bar";
   case "历史缓存":return "Google Chrome";
   case "系统管理":return SystemName;
   case "游戏提示":return "Steam";
  }
  var parts=path.Split('\\');
  if(parts.Length<2)return Unknown;
  int i=Array.FindIndex(parts,a=>a.Equals("AppData",StringComparison.OrdinalIgnoreCase));
  if(i>=0&&i+3<parts.Length&&parts[i+2].Equals("Packages",StringComparison.OrdinalIgnoreCase))
   return Pretty(parts[i+3].Split('_')[0]);
  if(g.Kind=="转储文件"||name.EndsWith(".dmp",StringComparison.OrdinalIgnoreCase)){
   var m=Regex.Match(name,@"(?i)^(.+?)\.exe(?:\.\d+)?\.dmp$");if(m.Success)return Pretty(m.Groups[1].Value);
  }
  if(g.Kind=="临时文件"||g.Kind=="转储文件"){
   if(g.Name=="SquirrelTemp")return "Squirrel 更新器";
   if(Regex.IsMatch(name,@"(?i)^(perftrack_summary|sys_perf_input_delays|WPR_initiated_|WindowsUpdate|CBS\.|DISM\.)"))return SystemName;
   var hint=Regex.Match(path,@"(?i)\\(?:Temp|SystemTemp)\\(NVIDIA|LGHUB|Steam|Discord|WorkBuddy|Codex|VSCode|Chrome|msedge|WeChat|7-Zip|VMware)(?:[\\ ._-]|$)");
   if(hint.Success)return hint.Groups[1].Value.Equals("vscode",StringComparison.OrdinalIgnoreCase)?"Visual Studio Code":Pretty(hint.Groups[1].Value);
   return Unknown;
  }
  if(g.Kind=="AI 中间文件"){
   if(Regex.IsMatch(path,@"(?i)\\(\.codex|codexwork|codex-tmp|\.codex-temp)\\"))return "Codex";
   if(Regex.IsMatch(path,@"(?i)\\\.claude\\"))return "Claude";
   if(Regex.IsMatch(path,@"(?i)\\\.cursor\\"))return "Cursor";
   if(Regex.IsMatch(path,@"(?i)\\workbuddy-workspace\\"))return "WorkBuddy";
   return Unknown;
  }
  if(g.Kind=="重复安装包"||g.Kind=="下载残片")return Unknown;
  if(g.Kind=="扩展缓存"||g.Kind=="扩展诊断"){
   if(f.Origin!=null&&f.Origin.StartsWith("Winapp2"))
    return Pretty(Regex.Replace(title,@"(?i) (Caches?|Telemetry|Logs?)$",""));
  }
  if(i>=0&&i+3<parts.Length){
   string app=parts[i+2],sub=parts[i+3];
   if(app.Equals("Adobe",StringComparison.OrdinalIgnoreCase)&&sub.Equals("webview2",StringComparison.OrdinalIgnoreCase))return path.IndexOf("Creative_Cloud",StringComparison.OrdinalIgnoreCase)>=0?"Adobe Creative Cloud":"Adobe";
   if(app.Equals("com_proximabeta",StringComparison.OrdinalIgnoreCase)&&sub.Equals("NIKKE",StringComparison.OrdinalIgnoreCase))return "NIKKE";
   switch(app.ToLowerInvariant()){
    case "temp":return Unknown;
    case "programs":case "locallow":return Pretty(sub);
    case "microsoft":case "google":return Pretty(app+"."+sub);
    case "ubisoft":case "nvidia corporation":case "riot games":case "tencent":case "adobe":
     return i+4<parts.Length?Pretty(sub):Pretty(app);
    case "paradox interactive":return sub.StartsWith("launcher",StringComparison.OrdinalIgnoreCase)?"Paradox Launcher":Pretty(sub);
   }
   return Pretty(app);
  }
  int steam=Array.FindIndex(parts,a=>a.Equals("steamapps",StringComparison.OrdinalIgnoreCase));
  if(steam>0&&steam+3<parts.Length&&parts[steam+1].Equals("common",StringComparison.OrdinalIgnoreCase))return Pretty(parts[steam+2]);
  if(path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows)+"\\",StringComparison.OrdinalIgnoreCase))return SystemName;
  if(parts.Length>3&&Regex.IsMatch(parts[1],@"(?i)^(Program Files( \(x86\))?|ProgramData|download)$"))return Pretty(parts[2]);
  return Unknown;
 }
 public string DisplayReason{get{return (Reason??"").Replace("Winapp2","软件目录规则");}}
}
