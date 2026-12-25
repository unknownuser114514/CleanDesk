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
   Check(w!=null&&w.Icon!=null&&w.Title.Contains("1.7.1"),"compiled UI and icon");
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
   Console.WriteLine(count+" tests passed.");return 0;
  }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
 }
}