using System;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
class Verification {
 static int count;
 static void Check(bool pass,string title){
  if(!pass)throw new InvalidOperationException(title);
  Console.WriteLine("PASS  "+title);count++;
 }
 static Item Snapshot(string path){
  var f=new FileInfo(path);
  return new Item{Location=path,Name=f.Name,Kind="临时文件",Grade=1,Stamp=f.LastWriteTimeUtc,Bytes=f.Length};
 }
 static string root;
 static string Fixture(string name){
  string p=Path.Combine(root,name);
  using(var h=new FileStream(p,FileMode.CreateNew,FileAccess.Write))h.WriteByte(33);
  File.SetLastWriteTimeUtc(p,DateTime.UtcNow.AddDays(-14));
  return p;
 }
 [STAThread] static int Main(){
  try{
   if(Scan.Elevated)throw new InvalidOperationException("Run tests as a standard user.");
   var app=new Application();
   var desk=new Desk();
   var w=(Window)typeof(Desk).GetField("w",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(desk);
   Check(w!=null&&w.Icon!=null&&w.Title.Contains("1.8.3 Beta 1")&&w.Title.Contains("公开版"),"compiled UI and icon");
   Check(((System.Windows.Media.Imaging.BitmapSource)w.Icon).PixelWidth==256,"icon frame loaded");
   Check(Scan.BuiltInRules().Length==1829879,"embedded rules verified against original SHA-256");
   using(var packed=new MemoryStream()){
    using(var gzip=new System.IO.Compression.GZipStream(packed,System.IO.Compression.CompressionMode.Compress,true)){
     var bytes=Scan.BuiltInRules();bytes[1]^=1;gzip.Write(bytes,0,bytes.Length);
    }
    packed.Position=0;bool refused=false;
    try{Scan.ReadRuleBytes(packed);}catch(InvalidDataException){refused=true;}
    Check(refused,"reject altered rule contents of identical length");
   }
   Check(!((Button)w.FindName("Clean")).IsEnabled&&((Button)w.FindName("Clean")).Content.ToString().Contains("永久删除"),"initial state");
   Check(w.FindName("Geek")==null&&w.FindName("Space")==null,"no external shortcuts");
   Check(((RadioButton)w.FindName("Quick")).IsChecked==true,"default quick scan");
   Check(w.FindName("Admin")==null&&w.FindName("TempMode")==null&&w.FindName("Quick")!=null&&w.FindName("Deep")!=null,"only quick and deep modes");
   var title=(TextBlock)w.FindName("EmptyText");
   var hint=(TextBlock)w.FindName("EmptyHint");
   Check(title.Text=="日常清理，保留常用缓存"&&hint.Text==""&&hint.Visibility==Visibility.Collapsed,"quick heading only, no reserved hint space");
   ((RadioButton)w.FindName("Deep")).IsChecked=true;
   Check(title.Text=="检查所有固定磁盘"&&hint.Text==""&&hint.Visibility==Visibility.Collapsed,"deep heading only, no reserved hint space");
   hint.Text="可随时停止，不会改动文件。";
   Check(hint.Visibility==Visibility.Visible,"scanning message still visible");
   ((RadioButton)w.FindName("Quick")).IsChecked=true;
   Check(title.Text=="日常清理，保留常用缓存"&&hint.Visibility==Visibility.Collapsed,"quick heading restored");
   var many=Enumerable.Range(0,10000).Select(i=>new Item{Location="核对目录 "+i+@"\file.tmp",Kind="临时文件",Grade=0,Bytes=5}).ToList();
   many[0].Other="保留的原件";many[0].PackageHash="synthetic";many[9999].Kind="空临时目录";
   var dialog=ReviewWindow.Create(null,many);
   var panel=(DockPanel)dialog.Content;
   panel.Measure(new Size(720,480));panel.Arrange(new Rect(0,0,720,480));panel.UpdateLayout();
   var box=panel.Children.OfType<ListBox>().Single();
   var buttons=panel.Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
   Check(box.Items.Count==10000&&box.ItemContainerGenerator.ContainerFromIndex(0)!=null&&box.ItemContainerGenerator.ContainerFromIndex(9999)==null,"10k confirmation entries, visible rows rendered only");
   Check(many[0].ReviewLine.Contains(many[0].Other)&&many[0].ReviewLine.Contains(many[0].Location)&&many.Last().ReviewLine.Contains("仅空目录"),"retained path and empty-folder markers");
   Check(buttons.Single(b=>b.IsCancel).IsDefault&&!buttons.Last().IsDefault,"cancel remains default");
   box.ScrollIntoView(many.Last());panel.UpdateLayout();
   Check(box.ItemContainerGenerator.ContainerFromIndex(9999)!=null&&many.All(x=>!x.Pick),"last review entry reachable without changing selection");
   dialog.Close();
   w.Close();
   string parent=Path.Combine(Scan.Local,"Temp");
   string fixtureBase=Path.Combine(parent,"CleanDesk-Tests-"+Guid.NewGuid().ToString("N"));
   if(!Scan.Allowed(parent)||Directory.Exists(fixtureBase))throw new IOException("Unsafe fixture location");
   root=Path.Combine(fixtureBase,"Temp");
   Environment.SetEnvironmentVariable("TEMP",root,EnvironmentVariableTarget.Process);
   if(Directory.Exists(root))throw new IOException("Unsafe fixture location");
   Directory.CreateDirectory(root);
   // Only paths created by this test. No parameters or production scan results accepted.
   string good=Fixture("clean.tmp"),held=Fixture("held.tmp"),changed=Fixture("changed.tmp"),replaced=Fixture("replaced.tmp"),save=Fixture("game.sav"),other=Fixture("report.docx");
   var directoryScan=new Scan();
   var nativeFiles=new System.Collections.Generic.List<string>();var nativeDirs=new System.Collections.Generic.List<string>();
   var ordinaryFiles=new System.Collections.Generic.List<string>();var ordinaryDirs=new System.Collections.Generic.List<string>();
   var unicode=Fixture("空 格.临时");var nestedCase=Path.Combine(root,"图 片.abc");
   Directory.CreateDirectory(nestedCase);
   directoryScan.ReadNames(root,nativeFiles,nativeDirs,false);
   directoryScan.ReadNames(root,ordinaryFiles,ordinaryDirs,true);
   bool parity=nativeFiles.OrderBy(x=>x).SequenceEqual(ordinaryFiles.OrderBy(x=>x))&&nativeDirs.OrderBy(x=>x).SequenceEqual(ordinaryDirs.OrderBy(x=>x))&&nativeFiles.Contains(unicode)&&nativeDirs.Contains(nestedCase);
   File.Delete(unicode);Directory.Delete(nestedCase,false);
   Check(parity&&directoryScan.NativeFolders==1&&directoryScan.ManagedFolders==1,"native and fallback enumerate identical files and directories");
   directoryScan.ReadNames(root,nativeFiles,nativeDirs,false);
   Check(!nativeFiles.Contains(unicode)&&nativeDirs.Count==0,"directory buffer reuse releases prior contents");
   var mergeScan=new Scan();
   mergeScan.CheckMerge(good);
   var merged=mergeScan.Rows.Single().Files.Single();
   Check(merged.Kind=="临时痕迹"&&merged.Origin=="CleanDesk + Winapp2","one result for overlapping rules, built-in rule wins");
   Check(Scan.BoundaryTest(root),"folder equality, trailing separator and sibling checks");
   var scan=new Scan();
   scan.Add(good,"临时文件","%TEMP%","Synthetic data",0,true);
   Item.Apply(scan);
   var row=scan.Rows.Single();var item=row.Files.Single();
   Check(!item.Pick&&!item.Info&&item.Grade==0,"scan synthetic file, no preselection");
   row.Set(true);Check(item.Pick,"select file");
   var valid=typeof(Desk).GetMethod("Valid",BindingFlags.Static|BindingFlags.NonPublic);
   Check((bool)valid.Invoke(null,new object[]{item}),"final validation");
   Check(Removal.DeleteVerified(item)&&!File.Exists(good),"permanent deletion of synthetic file only");
   Check(!Removal.DeleteVerified(item),"cannot replay selection");
   var locked=Snapshot(held);
   Check(Removal.Capture(locked),"capture identity");
   using(var h=File.OpenRead(held))Check(!Removal.DeleteVerified(locked)&&File.Exists(held),"locked file skipped");
   var old=Snapshot(changed);Removal.Capture(old);File.AppendAllText(changed,"different");
   Check(!Removal.DeleteVerified(old)&&File.Exists(changed),"changed file skipped");
   var prior=Snapshot(replaced);Check(Removal.Capture(prior),"capture before replacement");
   File.Move(replaced,Path.Combine(root,"original.tmp"));
   Fixture("replaced.tmp");File.SetLastWriteTimeUtc(replaced,prior.Stamp);
   Check(!Removal.DeleteVerified(prior)&&File.Exists(replaced),"same name, length and timestamp, different file");
   Check(!Removal.Capture(Snapshot(other)),"document blocked");
   var game=Snapshot(save);game.Kind="游戏存档";
   Check(!Removal.Capture(game),"game save blocked");
   var storage=new Scan();
   storage.Add(save,"游戏存档","Test","Synthetic save",0,true);
   Item.Apply(storage);
   var protectedGroup=storage.Rows.Single();
   protectedGroup.Set(true);
   Check(protectedGroup.Info&&protectedGroup.Files.Single().Saved&&!protectedGroup.Files.Single().Pick,"group selection respects protected game data");
   var flagged=Snapshot(held);flagged.Saved=true;
   Check(!Removal.Capture(flagged),"saved flag protected");
   var ro=Snapshot(held);ro.Info=true;ro.Pick=true;
   Check(!ro.Pick&&!Removal.Capture(ro),"read-only result cannot be selected");
   Check(!Scan.Allowed(Path.Combine(root,"..","anything.tmp")),"noncanonical path blocked");
   Check(!Scan.Allowed(@"\\server\share\foo.tmp"),"network target blocked");
   foreach(string name in new[]{"held.tmp","changed.tmp","replaced.tmp","original.tmp","game.sav","report.docx"}){
    string p=Path.Combine(root,name);
    if(!Scan.Allowed(p)||!File.Exists(p))throw new IOException("Fixture changed");
    File.Delete(p);
   }
   var safe=Fixture("old.tmp");
   var doc=Fixture("personal.docx");
   var recent=Fixture("new.tmp");File.SetLastWriteTimeUtc(recent,DateTime.UtcNow);
   var tempScan=new Scan();
   string emptyPath=Path.Combine(root,"tmp_1542567");
   string stable=Path.Combine(root,"important");
   Directory.CreateDirectory(emptyPath);Directory.CreateDirectory(stable);
   Directory.SetLastWriteTimeUtc(emptyPath,DateTime.UtcNow.AddDays(-9));
   Directory.SetLastWriteTimeUtc(stable,DateTime.UtcNow.AddDays(-9));
   var raw=Fixture(Path.Combine("important","noextension"));
   var future=Fixture("fresh.bin");File.SetLastWriteTimeUtc(future,DateTime.UtcNow.AddDays(2));
   var live=Fixture("locked.tmp");
   var recovery=Fixture("autosave.tmp");
   Check(Scan.UserTemp==root,"process TEMP used even if TMP differs");
   using(var h=File.OpenRead(live)){
    tempScan.UserTempArea();Item.Apply(tempScan);
   }
   var group=tempScan.Rows.Single(g=>g.Kind=="临时文件");
   Check(group.TempGroup&&group.Grade==0&&group.Count==7&&group.Location==root,"one recommended TEMP group with nested files");
   Check(group.Files.All(f=>!f.Pick)&&group.SelectableBytes==4,"all unchecked and only actionable bytes counted");
   group.Set(true);
   Check(group.Files.Where(f=>f.Pick).Select(f=>f.Location).OrderBy(p=>p).SequenceEqual(new[]{safe,raw,future,recent}.OrderBy(p=>p)),"bulk selection excludes protected and busy files");
   Check(group.Files.Where(f=>f.Pick).All(f=>(bool)valid.Invoke(null,new object[]{f})),"all selected fixtures pass final validation");
   group.Set(false);
   var tempItems=tempScan.Rows.SelectMany(g=>g.Files).ToArray();
   Check(tempItems.All(f=>f.Location!=root&&f.Location!=stable),"root and ordinary folders never offered");
   Check(tempItems.Single(f=>f.Location==safe).Grade==0,"old temporary content recommended");
   Check(tempItems.Single(f=>f.Location==recent).CanPick&&tempItems.Single(f=>f.Location==doc).Info,"new file selectable, document protected");
   var candidate=tempItems.Single(f=>f.Location==emptyPath);
   Check(candidate.EmptyFolder&&!candidate.Info&&candidate.Grade==1,"empty temporary directory requires review");
   var inside=Fixture(Path.Combine("tmp_1542567","hold.tmp"));
   Directory.SetLastWriteTimeUtc(emptyPath,candidate.Stamp);
   Check(!Removal.DeleteVerified(candidate)&&File.Exists(inside),"nonempty directory cannot be removed even after timestamp reset");
   File.Delete(inside);
   Directory.SetLastWriteTimeUtc(emptyPath,DateTime.UtcNow.AddDays(-9));
   var retry=new Scan{Deep=true};retry.UserTempArea();Item.Apply(retry);
   Check(retry.Rows.Single(g=>g.TempGroup).Files.Single(f=>f.Location==live).CanPick,"released file becomes selectable on rescan");
   var empty=retry.Rows.SelectMany(g=>g.Files).Single(f=>f.Location==emptyPath);
   Check((bool)valid.Invoke(null,new object[]{empty})&&Removal.DeleteVerified(empty)&&!Directory.Exists(emptyPath)&&Directory.Exists(root),"only reviewed empty child removed");
   var docs=Path.Combine(root,"Game","Saved","SaveGames");
   Directory.CreateDirectory(docs);
   var g1=Fixture(Path.Combine("Game","Saved","SaveGames","progress.sav"));
   var g2=Fixture(Path.Combine("Game","Saved","SaveGames","prefs.ini"));
   var g3=Fixture(Path.Combine("Game","Saved","SaveGames","report.log"));
   var g4=Fixture(Path.Combine("Game","Saved","SaveGames","render.scache"));
   var gameScan=new Scan();gameScan.Add(docs,"游戏关联数据","test","test",0,true);
   typeof(Scan).GetMethod("GroupGameData",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(gameScan,null);
   Item.Apply(gameScan);
   Check(gameScan.Rows.Count==4&&gameScan.Rows.All(g=>g.Info&&g.Files.All(f=>f.Saved&&!f.Pick)),"saves, settings, logs and caches kept separate and protected");
   Check(gameScan.Rows.Single(g=>g.Kind=="游戏存档").Files.Single().Location==g1,"save identification");
   foreach(var path in new[]{raw,future,live,recovery,safe,doc,recent,g1,g2,g3,g4})File.Delete(path);
   Directory.Delete(docs,false);Directory.Delete(Path.GetDirectoryName(docs),false);Directory.Delete(Path.Combine(root,"Game"),false);
   Directory.Delete(stable,false);
   Directory.Delete(root,false);Directory.Delete(fixtureBase,false);
   FeatureTests.Run(Check);
   Console.WriteLine(count+" tests passed.");return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}
public partial class Scan {
 internal void CheckMerge(string path){
  Observe(WinKey,path,"test","test");Observe(WinKey,path,"duplicate","duplicate");
  Observe("CleanDesk",path,"test","test","临时痕迹");ExternalResults();
 }
 internal static bool BoundaryTest(string root){
  return Under(root,root)&&Under(Path.Combine(root,"test"),root+"\\")&&!Under(root+"-other",root)&&Under(root,Path.GetPathRoot(root))&&!Under(root,"");
 }
 internal static void TestDownload(string dir,bool on){if(on)extraDownloads.Add(dir);else extraDownloads.Remove(dir);}
 internal void MockRunning(string name){running.Add(Norm(name));}
}
class FeatureTests {
 static string Unique(string parent){
  string p=Path.Combine(parent,"QyTest"+Guid.NewGuid().ToString("N"));
  if(!Scan.Allowed(parent)||Directory.Exists(p))throw new IOException("Fixture parent");
  Directory.CreateDirectory(p);if(!Scan.Allowed(p))throw new IOException("Fixture directory");return p;
 }
 static string Write(string p,byte[] data){
  using(var h=new FileStream(p,FileMode.CreateNew,FileAccess.Write))h.Write(data,0,data.Length);
  File.SetLastWriteTimeUtc(p,DateTime.UtcNow.AddDays(-120));return p;
 }
 static void Remove(string p){
  if(!Scan.Allowed(p))throw new IOException("Changed fixture");
  File.Delete(p);
 }
 public static void Run(Action<bool,string> check){
  string originalLocal=Scan.Local;
  string baseDir=Unique(Scan.Home);
  var originalBase=Scan.Base;
  Scan.Base=baseDir+Path.DirectorySeparatorChar;
  try{
   var legacy=Write(Path.Combine(baseDir,"CleanDesk.local.txt"),Encoding.UTF8.GetBytes("cacheDays|0"));
   var defaults=new Scan();defaults.ReadProfile();
   check(!Scan.HasSettings&&defaults.CacheDays==90&&defaults.DownloadDepth==3&&defaults.ShaderLimit==20,"public defaults ignore sibling private settings");
   var settingsFile=Write(Path.Combine(baseDir,"CleanDesk.settings.txt"),Encoding.UTF8.GetBytes("cacheDays|120\ndownloadDepth|2\nshaderGiB|32"));
   var configured=new Scan();configured.ReadProfile();
   check(configured.CacheDays==120&&configured.DownloadDepth==2&&configured.ShaderLimit==32,"explicit public settings");
   Scan.Base=originalBase;
   Remove(settingsFile);Remove(legacy);
  }finally{Scan.Base=originalBase;}
  Scan.Local=baseDir;
  string cache=Path.Combine(baseDir,@"Cache\Cache_Data"),idx=Path.Combine(cache,"index-dir");
  Directory.CreateDirectory(idx);
  byte[] header=new byte[100];BitConverter.GetBytes(0xfcfb6d1ba7725c30UL).CopyTo(header,0);
  string marker=Write(Path.Combine(idx,"the-real-index"),new byte[64]);
  string index=Write(Path.Combine(cache,"index"),new byte[24]);
  string one=Write(Path.Combine(cache,"1234567890abcdef_0"),header);
  string recent=Write(Path.Combine(cache,"2234567890abcdef_0"),header);
  File.SetLastWriteTimeUtc(recent,DateTime.UtcNow.AddDays(-15));
  string pair=Write(Path.Combine(cache,"3234567890abcdef_0"),header);
  string second=Write(Path.Combine(cache,"3234567890abcdef_1"),header);
  string bad=Write(Path.Combine(cache,"4234567890abcdef_0"),new byte[80]);
  string secret=Write(Path.Combine(cache,"report.docx"),header);
  Directory.SetLastWriteTimeUtc(cache,DateTime.UtcNow.AddDays(-10));
  Func<Scan> build=()=>{
   Scan s=new Scan();s.ProcessEvidence();s.Add(cache,"应用缓存","Test","Test",-1,false);Item.Apply(s);return s;
  };
  var scan=build();
  var now=DateTime.UtcNow;
  check(new[]{0,29,30,59,60,89,90,179,180}.Select(n=>Scan.ShaderBin(now,now.AddDays(-n))).SequenceEqual(new[]{0,0,1,1,2,2,3,3,4}),"shader age bands exact edges");
  check(Scan.ShaderBin(now,now.AddDays(1))==5&&Scan.ShaderBin(now,DateTime.MinValue)==5,"unknown shader timestamps are separate");
  check(Scan.Retention(259200).Contains("3 天")&&Scan.Retention(null).Contains("未检测")&&Scan.Retention(0).Contains("未推算"),"delivery policy distinct from missing policy");
  check(Scan.PatchLabel(3,6,6).Contains("最高批次")&&Scan.PatchLabel(3,5,6).Contains("另有更高")&&Scan.PatchLabel(3,2,6).Contains("回退")&&Scan.PatchLabel(0,5,6).Contains("未核实"),"patch baseline and newest batch");
  var gapScan=new Scan();int calls=0;
  var retried=gapScan.EnumerateOnceMore(cache,()=>{if(++calls==1)throw new IOException("busy",unchecked((int)0x80070020));return new[]{1};});
  check(calls==2&&retried.Length==1&&gapScan.Gaps.Count==0&&gapScan.GapSummary().Contains("重试成功 1"),"retry temporary sharing error");
  calls=0;gapScan.EnumerateOnceMore<int>(cache,()=>{calls++;throw new UnauthorizedAccessException();});
  check(calls==1&&gapScan.Denied==1&&gapScan.GapSummary().Contains("访问被拒绝"),"permission denial never retried");
  check(scan.ProcessMatch(cache)==null&&new Scan().InUse(cache),"unknown process state protects cache");
  var files=scan.Rows.SelectMany(g=>g.Files).ToArray();
  var target=files.Single(f=>f.Location==one);
  check(target.Grade==2&&target.CanPick&&target.Cold!=null,"old single web cache entry requires manual review");
  check(files.All(f=>!f.Pick)&&files.Count(f=>!f.Info)==1,"new file, paired stream, invalid header, document and indexes protected");
  check(!CacheProof.Shape(Path.Combine(baseDir,@"Service Worker\Cache\Cache_Data")),"offline store excluded");
  check(CacheProof.Shape(Path.Combine(baseDir,@"Code Cache\js")),"code cache shape");
  var disabled=new Scan();disabled.ProcessEvidence();disabled.ReadLimit("cacheDays","0");
  disabled.Add(cache,"应用缓存","test","t",-1,false);Item.Apply(disabled);
  check(disabled.Rows.All(g=>g.Info),"cache setting off");
  scan.MockRunning(Path.GetFileName(baseDir));
  check(scan.InUse(cache)&&scan.LiveEvidence(Path.GetFileName(baseDir).ToLowerInvariant()),"running app prevents abandoned classification");
  check(scan.ProcessMatch(cache).EndsWith(".exe"),"cache lists matched process");
  File.SetLastWriteTimeUtc(marker,DateTime.UtcNow);
  check(!Removal.DeleteVerified(target)&&File.Exists(one),"index change blocks deletion");
  check(build().Rows.All(g=>g.Info),"active index blocks cache candidates");
  File.SetLastWriteTimeUtc(marker,DateTime.UtcNow.AddDays(-100));
  var changedHeader=build().Rows.SelectMany(g=>g.Files).Single(f=>f.Location==one);
  using(var file=File.OpenWrite(one))file.WriteByte(0);
  File.SetLastWriteTimeUtc(one,changedHeader.Stamp);
  check(!Removal.DeleteVerified(changedHeader)&&File.Exists(one),"cache header replaced between scan and confirmation");
  using(var file=File.OpenWrite(one))file.WriteByte(header[0]);
  File.SetLastWriteTimeUtc(one,changedHeader.Stamp);
  using(var file=File.Open(one,FileMode.Open,FileAccess.Read,FileShare.None))
    check(build().Rows.All(g=>g.Info),"locked cache stays protected");
  var ok=build().Rows.SelectMany(g=>g.Files).Single(f=>f.Location==one);
  check(Removal.DeleteVerified(ok)&&File.Exists(marker)&&File.Exists(index)&&!File.Exists(one),"delete synthetic entry only");
  foreach(var a in new[]{marker,index,recent,pair,second,bad,secret})Remove(a);
  foreach(var a in new[]{idx,cache,Path.GetDirectoryName(cache),baseDir})Directory.Delete(a,false);

  string parent=Unique(Scan.Home);
  Scan.Local=parent;
  string block=Path.Combine(parent,@"Cache\Cache_Data");
  Directory.CreateDirectory(block);
  var bIndex=new byte[262144];BitConverter.GetBytes(0x00030000C103CAC3UL).CopyTo(bIndex,0);
  var bData=new byte[8192];BitConverter.GetBytes(0x00020000C104CAC3UL).CopyTo(bData,0);
  Write(Path.Combine(block,"index"),bIndex);
  for(int j=0;j<=3;j++)Write(Path.Combine(block,"data_"+j),bData);
  string external=Write(Path.Combine(block,"f_000001"),new byte[135]);
  DateTime oldStamp=DateTime.UtcNow.AddDays(-95);
  Directory.SetLastWriteTimeUtc(block,oldStamp);
  Func<Scan> blockScan=()=>{
   Scan s=new Scan();s.ProcessEvidence();s.Add(block,"应用缓存","web","unit",7,false);
   Item.Apply(s);s.CollectBlocks();return s;
  };
  var testBlock=blockScan();var unit=testBlock.Rows.Single();
  testBlock.CacheBreakdown();
  check(testBlock.EngineLines.Any(l=>l.Contains("可核对 · 整组网页缓存"))&&!testBlock.EngineLines.Any(l=>l.Contains("保护 · ")),"report counts accepted cache exactly once");
  check(unit.Block!=null&&unit.Grade==2&&!unit.Pick&&unit.Count==6&&unit.Files.All(f=>!f.Info&&!f.Pick),"idle block cache is optional, one complete group");
  check(!Removal.DeleteVerified(unit.Files.First()),"no individual deletion from shared group");
  unit.Set(true);
  unit.Files.First().Pick=false;
  check(!Removal.DeleteBlock(unit.Block,testBlock)&&Directory.GetFiles(block).Length==6,"reject partial selection");
  unit.Set(true);
  using(var held=File.OpenRead(external)){
   check(!Removal.DeleteBlock(unit.Block,testBlock)&&Directory.GetFiles(block).Length==6,"locked member protects entire cache");
  }
  var added=Write(Path.Combine(block,"notes.txt"),new byte[100]);
  Directory.SetLastWriteTimeUtc(block,oldStamp);
  check(!Removal.DeleteBlock(unit.Block,testBlock)&&File.Exists(added)&&Directory.GetFiles(block).Length==7,"unexpected file blocks entire set");
  check(blockScan().Rows.All(g=>g.Info),"unknown directory entries keep cache read-only");
  Remove(added);Directory.SetLastWriteTimeUtc(block,oldStamp);
  File.SetLastWriteTimeUtc(external,DateTime.UtcNow.AddDays(-10));
  var mixed=blockScan();mixed.CacheBreakdown();
  check(mixed.Rows.All(g=>g.Info),"mixed-age cache protected");
  check(mixed.EngineLines.Any(l=>l.Contains("最早复查")&&l.Contains(File.GetLastWriteTimeUtc(external).AddDays(90).AddMinutes(1).ToLocalTime().ToString("yyyy-MM-dd HH:mm"))),"mixed group review based on newest member");
  check(Scan.NativeHint(Path.Combine(parent,@"Microsoft\Edge\User Data\Default\Cache\Cache_Data")).Contains("Ctrl+")&&!Scan.NativeHint(block).Contains("Ctrl+"),"browser instructions scoped to known profiles");
  check(!Removal.DeleteBlock(unit.Block,testBlock)&&Directory.GetFiles(block).Length==6,"new write stops removal");
  File.SetLastWriteTimeUtc(external,DateTime.UtcNow.AddDays(-95));
  string malformed=Path.Combine(block,"data_1");
  using(var h=File.OpenWrite(malformed))h.WriteByte(0);
  File.SetLastWriteTimeUtc(malformed,oldStamp);
  check(blockScan().Rows.All(g=>g.Info),"bad block header protects entire set");
  using(var h=File.OpenWrite(malformed))h.WriteByte(bData[0]);
  File.SetLastWriteTimeUtc(malformed,oldStamp);
  testBlock=blockScan();unit=testBlock.Rows.Single();unit.Set(true);
  testBlock.MockRunning(Path.GetFileName(parent));
  check(!Removal.DeleteBlock(unit.Block,testBlock),"app launch protects entire group");
  testBlock=blockScan();unit=testBlock.Rows.Single();unit.Set(true);
  check(Removal.DeleteBlock(unit.Block,testBlock)&&Directory.Exists(block)&&!Directory.EnumerateFileSystemEntries(block).Any(),"intact reviewed cache removed without deleting folder");
  check(!Removal.DeleteBlock(unit.Block,testBlock),"shared cache selection cannot be replayed");
  foreach(var a in new[]{block,Path.GetDirectoryName(block),parent})Directory.Delete(a,false);
  Scan.Local=originalLocal;
  var settings=new Scan();
  settings.ReadLimit("cacheDays","-1");settings.ReadLimit("downloadDepth","200");settings.ReadLimit("shaderGiB","0");
  check(settings.CacheDays==0&&settings.DownloadDepth==3&&settings.ShaderLimit==20,"invalid options cannot expand scope");
  settings.ReadLimit("cacheDays","120");settings.ReadLimit("downloadDepth","2");settings.ReadLimit("shaderGiB","10");
  check(settings.CacheDays==120&&settings.DownloadDepth==2&&settings.ShaderLimit==10,"private profile settings");
  string dir=Unique(Scan.Home);
  string sub=Path.Combine(dir,@"part\second");Directory.CreateDirectory(sub);
  byte[] data=new byte[1048576];data[50000]=1;BitConverter.GetBytes(0xe11ab1a1e011cfd0UL).CopyTo(data,0);
  data[26]=3;data[28]=254;data[29]=255;data[30]=9;data[512+66]=5;
  string document=Write(Path.Combine(dir,"document.msi"),data);
  check(Scan.DuplicateKind(document,"copy.msi")=="重复程序","compound document renamed MSI not recommended");
  Remove(document);
  new Guid("000c1084-0000-0000-c000-000000000046").ToByteArray().CopyTo(data,512+80);
  string x=Write(Path.Combine(dir,"app.msi"),data);
  string y=Write(Path.Combine(sub,"copy.msi"),data);
  data[50000]=2;
  string z=Write(Path.Combine(sub,"different.msi"),data);
  Scan.TestDownload(dir,true);
  check(Scan.PackageArea(sub,2)&&!Scan.PackageArea(sub,1)&&!Scan.PackageArea(dir+"-other",3),"nested download depth and sibling boundary");
  check(!Scan.PackageArea(Path.Combine(dir,"backups"),3),"backup folder excluded");
  Func<Scan> pairScan=()=>{
   var s=new Scan{Deep=true};s.IndexDownloads(dir,new[]{x});s.IndexDownloads(sub,new[]{y,z});s.ComparePackages();Item.Apply(s);return s;
  };
  var quick=new Scan();quick.IndexDownloads(dir,new[]{x});quick.IndexDownloads(sub,new[]{y,z});quick.ComparePackages();
  check(quick.Rows.Count==0,"quick scan skips downloads");
  string backup=Write(Path.Combine(dir,"Backup.zip"),new byte[32]);
  check(!Scan.PackagePath(backup,3),"named backups excluded");Remove(backup);
  var dup=pairScan().Rows.SelectMany(g=>g.Files).Single();
  check(dup.CanPick&&!dup.Pick&&dup.Kind=="重复安装包"&&dup.Grade==0&&dup.Location!=z&&dup.Other!=z&&dup.Other!=dup.Location,"full hash rejects middle changes");
  check(Item.Format(1048576)=="1 MiB"&&Item.Format(1073741824)=="1 GiB","binary capacity labels");
  check(!Scan.InstallerLabel("Uninstaller Setup")&&!Scan.InstallerLabel("Portable Setup")&&Scan.InstallerLabel("Setup Installer"),"uninstaller and portable metadata override installer keywords");
  check(Scan.DuplicateKind(x,"same.zip")=="重复程序","extension mismatch does not qualify for recommendation");
  check(Scan.DuplicateKind("setup.exe","setup-copy.exe")=="重复程序","filename alone cannot promote executable");
  check(Scan.DuplicateKind("test.zip","test-copy.zip")=="重复归档","archive not treated as installer");
  var refuse=dup.Other;var keepStamp=File.GetLastWriteTimeUtc(refuse);
  using(var file=File.OpenWrite(refuse)){file.Position=50000;file.WriteByte(5);}
  File.SetLastWriteTimeUtc(refuse,keepStamp);
  check(!Removal.DeleteVerified(dup)&&File.Exists(dup.Location),"changed survivor blocks delete even when size and timestamp match");
  using(var file=File.OpenWrite(refuse)){file.Position=50000;file.WriteByte(1);}
  File.SetLastWriteTimeUtc(refuse,keepStamp);
  dup=pairScan().Rows.SelectMany(g=>g.Files).Single();
  string renamed=Path.Combine(dir,"keep-original.msi");
  File.Move(dup.Other,renamed);
  check(!Removal.DeleteVerified(dup)&&File.Exists(dup.Location),"missing survivor keeps duplicate");
  data[50000]=1;Write(dup.Other,data);File.SetLastWriteTimeUtc(dup.Other,keepStamp);
  check(!Removal.DeleteVerified(dup)&&File.Exists(dup.Location),"different survivor identity even with identical bytes");
  Remove(dup.Other);File.Move(renamed,dup.Other);
  dup=pairScan().Rows.SelectMany(g=>g.Files).Single();
  check(Removal.DeleteVerified(dup)&&!File.Exists(dup.Location)&&File.Exists(dup.Other)&&File.Exists(z),"verified duplicate removal preserves other files");
  Remove(dup.Other);Remove(z);Scan.TestDownload(dir,false);
  foreach(var a in new[]{sub,Path.GetDirectoryName(sub),dir})Directory.Delete(a,false);
 }
}
