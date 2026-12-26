using System;
using System.Linq;
using System.ComponentModel;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

class Desk {
 static bool Valid(Item f){
  try{
   if(!Removal.Eligible(f)||!Scan.PastValid(f))return false;
   if(f.EmptyFolder)return Directory.Exists(f.Location)&&!Directory.EnumerateFileSystemEntries(f.Location).Any();
   if((f.Kind=="临时文件"||f.Kind=="转储文件"||f.Kind=="临时痕迹"||f.Kind=="扩展诊断")&&!Scan.Available(f.Location))return false;
   if(f.Info||f.Grade==3||(f.Cold==null&&Item.IsReusable(f.Location)))return false;
   if(f.Duplicate&&!f.PackagePair())return false;
   var info=new FileInfo(f.Location);return !f.Info&&info.Exists&&Scan.Allowed(f.Location)&&info.LastWriteTimeUtc==f.Stamp&&info.Length==f.Bytes&&(info.Attributes&(FileAttributes.System|FileAttributes.ReadOnly|FileAttributes.Directory))==0;}
  catch{return false;}
 }
 Window w; T Get<T>(string id)where T:FrameworkElement{return (T)w.FindName(id);}
 Button B(string id){return Get<Button>(id);} TextBlock T(string id){return Get<TextBlock>(id);}
 DataGrid grid;ComboBox category,rating,source;TextBox search;Scan scan;DispatcherTimer timer;
 List<Item> all=new List<Item>(),view=new List<Item>();bool batch,active,cleaning;
 static Window Create(){using(var stream=typeof(Desk).Assembly.GetManifestResourceStream("Main.xaml")){
  var win=(Window)XamlReader.Load(stream);var table=(DataGrid)win.FindName("Table");
  var bounds=SystemParameters.WorkArea;
  win.Width=Math.Min(win.Width,bounds.Width);win.Height=Math.Min(win.Height,bounds.Height);
  var art=new BitmapImage();
  using(var logo=typeof(Desk).Assembly.GetManifestResourceStream("Qingyu.png")){
   art.BeginInit();art.CacheOption=BitmapCacheOption.OnLoad;art.StreamSource=logo;art.EndInit();art.Freeze();
  }
  win.Icon=art;foreach(string key in new[]{"Logo","Hero"})((Image)win.FindName(key)).Source=art;
  var name=table.Columns[2];var path=table.Columns[7];
  Action resize=()=>{
   double space=Math.Max(260,table.ActualWidth-(table.Columns.Count==8?532:239));
   name.Width=new DataGridLength(Math.Floor(space*.4));path.Width=new DataGridLength(Math.Floor(space*.6));
  };
  table.PreviewMouseLeftButtonDown+=(s,e)=>{
   var row=ItemsControl.ContainerFromElement(table,e.OriginalSource as DependencyObject) as DataGridRow;
   if(row!=null)table.SelectedItem=row.Item;
  };
  table.SizeChanged+=(s,e)=>resize();win.Loaded+=(s,e)=>resize();resize();return win;
 }}
 void Message(string s){MessageBox.Show(w,s,"清屿",MessageBoxButton.OK,MessageBoxImage.Information);}
 void Launch(string file){
  try{Process.Start(new ProcessStartInfo(file){UseShellExecute=true});}catch(Exception e){Message(e.Message);}
 }
 public Desk(){
  w=Create();w.Title+="  ·  公开版";grid=Get<DataGrid>("Table");category=Get<ComboBox>("Category");rating=Get<ComboBox>("Rating");rating.ItemsSource=new[]{"建议清理","核对再删","谨慎处理","已保护 · 只读","全部候选","所有项目含保护"};rating.SelectedIndex=0;rating.SelectionChanged+=(s,e)=>{category.SelectedIndex=0;Filter();};search=Get<TextBox>("Search");
  source=Get<ComboBox>("SourceBox");source.ItemsSource=new[]{"所有来源"};source.SelectedIndex=0;source.SelectionChanged+=(s,e)=>Filter();
  timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};timer.Tick+=(s,e)=>T("Status").Text=scan.Status;
  B("Coverage").Click+=(s,e)=>Report();B("Start").Click+=(s,e)=>Start();B("Clean").Click+=(s,e)=>Clean();
  B("SystemClean").Click+=(s,e)=>Launch("ms-settings:storagesense");
  B("Select").Click+=(s,e)=>Set(view.Where(g=>g.Grade<2),true);B("Unselect").Click+=(s,e)=>Set(view,false);B("Clear").Click+=(s,e)=>Set(all,false);
  B("Details").Click+=(s,e)=>Details();grid.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is DataGridRow) Details();};
  grid.SelectionChanged+=(s,e)=>Explain();
  category.SelectionChanged+=(s,e)=>Filter();search.TextChanged+=(s,e)=>Filter();category.Items.Add("所有分类");category.SelectedIndex=0;
  w.Closing+=(s,e)=>{if(cleaning)e.Cancel=true;if(scan!=null)scan.Cancel=true;};
  foreach(string mode in new[]{"Quick","Deep"})Get<RadioButton>(mode).Checked+=(s,e)=>ShowMode();
  int index=0;
  foreach(string key in new[]{"Safe","Review","Risk","Protected"}){
   int grade=index++;
   B(key).Click+=(s,e)=>{source.SelectedIndex=0;category.SelectedIndex=0;search.Clear();rating.SelectedIndex=grade;};
  }
  Panels(false);ShowMode();
 }
 bool IsDeep{get{return Get<RadioButton>("Deep").IsChecked==true;}}
 void Panels(bool results){
  foreach(var key in new[]{"Metrics","Filters","Inspector","Foot","Table"})Get<FrameworkElement>(key).Visibility=results?Visibility.Visible:Visibility.Collapsed;
  Get<FrameworkElement>("Waves").Visibility=Get<Image>("Hero").Visibility=results?Visibility.Collapsed:Visibility.Visible;
  foreach(string mode in new[]{"Quick","Deep"})Get<RadioButton>(mode).IsEnabled=!active;
 }
 void ShowMode(){
  if(active)return;
  string mode=IsDeep?"深度扫描":"快速扫描";
  if(all.Count>0){
   bool same=IsDeep==scan.Deep;
   B("Start").Content=same?"重新扫描":"开始"+mode;
   T("Heading").Text=scan.Mode+"完成"+(same?"":" · 上次结果");
   B("Clean").IsEnabled=same&&Selected().Count>0&&!active&&!cleaning;
   return;
  }
  B("Start").Content="开始扫描";
  T("Heading").Text=mode;
  T("Status").Text=IsDeep?"遍历本机固定磁盘，适合查找非标准位置的残留。":"聚焦系统临时目录、软件缓存和已卸载游戏的痕迹。";
  T("EmptyText").Text=IsDeep?"检查所有固定磁盘":"日常清理，保留常用缓存";
  T("EmptyHint").Text="";
 }
 void Report(){
  var body=(scan==null||active?"":scan.Report);
  if(String.IsNullOrWhiteSpace(body))return;
  var win=new Window{Title="扫描明细 · 当前占用、规则与未读位置",Width=970,Height=700,MinWidth=660,MinHeight=420,Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var box=new TextBox{Text=body.Trim(),IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(20),BorderThickness=new Thickness(0),FontFamily=new FontFamily("Microsoft YaHei UI"),FontSize=14,Foreground=new SolidColorBrush(Color.FromRgb(28,53,74))};
  TextBlock.SetLineHeight(box,24);
  var panel=new DockPanel();
  var nav=new WrapPanel{Margin=new Thickness(14,10,14,0)};
  DockPanel.SetDock(nav,Dock.Top);panel.Children.Add(nav);panel.Children.Add(box);
  foreach(string title in new[]{"本机概览","显卡缓存","系统占用","补丁核对","网页和代码缓存","运行中的应用","新旧混合缓存","未读分析","读取异常位置"}){
   string text=box.Text;
   int start=text.IndexOf("\n"+title,StringComparison.Ordinal);
   if(start<0)continue;
   int pos=start+1;
   var button=new Button{Content=title,Padding=new Thickness(10,5,10,5),Margin=new Thickness(3)};
   button.Click+=(s,e)=>{
    box.Focus();box.Select(pos,title.Length);
    int line=box.GetLineIndexFromCharacterIndex(pos);
    if(line>=0&&line<box.LineCount)box.ScrollToLine(line);
   };
   nav.Children.Add(button);
  }
  win.Content=panel;win.ShowDialog();
 }
 void Explain(){
  var i=grid.SelectedItem as Item;
  T("Explain").Text=i==null?"选择一行查看用途、删除影响和判断依据，双击可展开文件。":i.Guide;
  T("Path").Text=i==null?"":i.Location+(i.Info?"":"   ·   已选 "+i.Files.Count(x=>x.Pick)+" / "+i.Count);
 }
 void Attach(Item i){
  i.PropertyChanged+=(s,e)=>{if(!batch&&e.PropertyName=="Pick"){foreach(var f in i.Files)f.Pick=i.Pick;Update();}};
 }
 void Set(IEnumerable<Item> rows,bool val){batch=true;foreach(var i in rows)i.Set(val);batch=false;Update();}
 List<Item> Selected(){return all.SelectMany(i=>i.Files).Where(f=>f.Pick&&!f.Info).ToList();}
 void Update(){
  var chosen=Selected();int hidden=all.Except(view).Sum(g=>g.Files.Count(f=>f.Pick));
  T("Total").Text="已选 "+chosen.Count.ToString("N0")+" 项    "+Item.Format(chosen.Sum(f=>f.Bytes))+(hidden>0?"  ·  含隐藏的 "+hidden+" 个":"");
  B("Clean").IsEnabled=!active&&chosen.Count>0&&!cleaning&&scan!=null&&IsDeep==scan.Deep;
  B("Details").IsEnabled=view.Count>0;B("Select").IsEnabled=view.Any(i=>i.Grade<2&&i.CanPick);B("Select").ToolTip="全选仅包含建议清理、核对再删。谨慎项请逐项勾选。";B("Unselect").IsEnabled=view.Any(i=>!i.Info);
  B("Clear").IsEnabled=chosen.Count>0;Explain();
 }
 void Filter(){
  string q=search.Text.Trim();
  view=all.Where(i=>(source.SelectedIndex<=0||i.Label==(string)source.SelectedItem)&&(rating.SelectedIndex==5|| (rating.SelectedIndex==4?!i.Info:i.Grade==rating.SelectedIndex))&&(category.SelectedIndex<=0||i.Kind==(string)category.SelectedItem)&&(i.Name+" "+i.Location+" "+i.Kind+" "+i.Label+" "+i.Use+" "+i.Impact+" "+i.DisplayReason).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ToList();
  grid.ItemsSource=view;Get<StackPanel>("Empty").Visibility=view.Count==0?Visibility.Visible:Visibility.Collapsed;
  if(view.Count>0)grid.SelectedIndex=0;
  else if(all.Count>0)T("EmptyText").Text="当前筛选没有结果，试试切换建议等级或分类";
  Update();
 }
 void Start(){
  if(active){scan.Cancel=true;B("Start").IsEnabled=false;return;}
  if(Selected().Count>0&&MessageBox.Show(w,"重新扫描将取消当前勾选，继续吗？","重新扫描",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  B("Coverage").IsEnabled=false;active=true;T("Stats").Visibility=Visibility.Collapsed;scan=new Scan{Deep=IsDeep};Panels(false);all.Clear();source.SelectedIndex=0;category.SelectedIndex=0;search.Clear();Filter();
  B("Start").Content="停止扫描";T("Heading").Text="正在"+scan.Mode;T("EmptyHint").Text="可随时停止，不会改动文件。";T("Status").Text="正在准备扫描";T("EmptyText").Text="只读扫描中…";Get<ProgressBar>("Busy").Visibility=Visibility.Visible;timer.Start();
  var th=new Thread(()=>{string err=null;try{scan.Run();}catch(Exception ex){err=ex.Message;}
   if(!w.Dispatcher.HasShutdownStarted)w.Dispatcher.BeginInvoke(new Action(()=>Finish(err)));
  });th.IsBackground=true;th.Start();
 }
 void Finish(string err){
  timer.Stop();active=false;B("Coverage").IsEnabled=!scan.Cancel&&err==null;Get<ProgressBar>("Busy").Visibility=Visibility.Collapsed;
  B("Start").Content="重新扫描";B("Start").IsEnabled=true;
  if(!scan.Cancel&&err==null)all=scan.Rows.OrderBy(i=>i.Grade).ThenByDescending(i=>i.Bytes).ToList();else all.Clear();
  foreach(var i in all)Attach(i);
  category.Items.Clear();category.Items.Add("所有分类");foreach(var k in all.Select(i=>i.Kind).Distinct())category.Items.Add(k);
  category.SelectedIndex=0;
  rating.ItemsSource=new[]{"建议清理","核对再删","谨慎处理","已保护 · 只读","全部候选","所有项目含保护"}.Select((k,r)=>k+"  "+all.Count(i=>r==5||(r==4?!i.Info:i.Grade==r))).ToArray();
  source.ItemsSource=new[]{"所有来源"}.Concat(all.Select(i=>i.Label).Distinct().OrderBy(x=>x)).ToArray();source.SelectedIndex=0;
  rating.SelectedIndex=all.Any(i=>!i.Info)?4:3;
  Panels(all.Count>0);
  for(int n=0;n<4;n++)T("Num"+n).Text=Item.Format(all.Sum(i=>n==3?i.Bytes-i.SelectableBytes:i.Grade==n?i.SelectableBytes:0L));
  T("EmptyHint").Text="";
  T("FootTip").Text=all.Any(g=>g.Grade==2)?"永久删除不经过回收站。全选跳过谨慎项，需单独勾选。":"永久删除不经过回收站，请核对文件。";
  T("Heading").Text=err!=null?"扫描未完成":scan.Cancel?"已停止扫描":scan.Mode+"完成";
  T("Status").Text=err??(scan.Cancel?"没有改动文件":(scan.Failed>0?scan.Failed+" 个引擎异常   ·   ":"")+"用时 "+scan.Clock.Elapsed.TotalSeconds.ToString("0.0")+" 秒   ·   遍历 "+scan.Dirs.ToString("N0")+" 个目录   ·   "+scan.Gaps.Count+" 处未读（"+scan.Errors+" 次）");
  T("Stats").Text="可勾选 "+all.Sum(i=>i.Files.Count(f=>f.CanPick)).ToString("N0")+" 项   ·   旧缓存 "+Item.Format(scan.CautionBytes)+"（需单独勾选）   ·   显卡及系统占用见扫描明细";T("Stats").Visibility=scan.Cancel||err!=null?Visibility.Collapsed:Visibility.Visible;
  T("EmptyText").Text="没有可显示的结果";Filter();
 }
 void Details(){
  var g=grid.SelectedItem as Item;if(g==null)return;if(g.Info&&g.Count==0){Message(g.DisplayReason+"\n"+g.Location);return;}
  var dlg=Create();dlg.Owner=w;dlg.Title=g.Name;dlg.WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Func<string,Button> b=n=>(Button)dlg.FindName(n);Func<string,TextBlock> t=n=>(TextBlock)dlg.FindName(n);
  foreach(string n in new[]{"Waves","Sidebar","Metrics","SearchBox","Selectors","SystemClean","Coverage","SourceBox","Start","Details","Clean","Clear","Category","Search"})((UIElement)dlg.FindName(n)).Visibility=Visibility.Collapsed;
  ((FrameworkElement)((FrameworkElement)dlg.FindName("Search")).Parent).Visibility=Visibility.Collapsed;
  b("Done").Visibility=Visibility.Visible;b("Done").Click+=(s,e)=>dlg.Close();t("FootTip").Text="关闭窗口返回扫描结果";
  t("Heading").Text=g.Name;t("Status").Text=g.Info?"已保护，无法勾选。":"关闭此窗口保留选择。";t("Explain").Text=g.Guide;t("Path").Text=g.Location;b("Select").IsEnabled=g.Grade<2&&g.CanPick;b("Unselect").IsEnabled=!g.Info;
  var table=(DataGrid)dlg.FindName("Table");((DataGridTextColumn)table.Columns[7]).Binding=new Binding("Location");table.Columns[7].Header="文件位置";((DataGridTextColumn)table.Columns[7]).ElementStyle=(Style)dlg.FindResource("trim");table.Columns.RemoveAt(6);table.Columns.RemoveAt(4);table.Columns.RemoveAt(1);
  ((TextBlock)dlg.FindName("Heading")).TextTrimming=TextTrimming.CharacterEllipsis;
  if(g.Block!=null){
   table.Columns.RemoveAt(0);b("Select").Visibility=b("Unselect").Visibility=Visibility.Collapsed;
   t("Status").Text="共享索引，明细仅供查看。请在主列表按整组勾选。";
  }
  table.ItemsSource=g.Files;table.SelectionChanged+=(s,e)=>{var f=table.SelectedItem as Item;if(f!=null){t("Path").Text=f.FullPath;t("Explain").Text=f.Guide;}};
  ((StackPanel)dlg.FindName("Empty")).Visibility=Visibility.Collapsed;
  Action count=()=>t("Total").Text="已选 "+g.Files.Count(f=>f.Pick)+" / "+g.Count+" 项";
  PropertyChangedEventHandler handler=(s,e)=>{if(!batch)count();};
  foreach(var f in g.Files)f.PropertyChanged+=handler;
  b("Select").Click+=(s,e)=>{batch=true;g.Set(true);batch=false;count();};
  b("Unselect").Click+=(s,e)=>{batch=true;g.Set(false);batch=false;count();};
  count();dlg.ShowDialog();foreach(var f in g.Files)f.PropertyChanged-=handler;
  batch=true;g.Pick=g.Files.Any(f=>f.Pick);batch=false;Update();
 }
 static long? AvailableSpace(List<Item> selected){
  try{
   return selected.Select(f=>Path.GetPathRoot(f.Location)).Distinct(StringComparer.OrdinalIgnoreCase)
    .Sum(root=>new DriveInfo(root).TotalFreeSpace);
  }catch{return null;}
 }
 async void Clean(){
  var list=Selected();if(list.Count==0||active||cleaning||scan==null||IsDeep!=scan.Deep)return;
  if(Scan.Elevated){Message("请以普通用户身份重新启动。");return;}
  int hidden=all.Except(view).Sum(g=>g.Files.Count(f=>f.Pick));
  if(hidden>0){
   Message("其他筛选条件下还有 "+hidden+" 项被勾选。请切换到全部候选并清空筛选，或取消所有勾选后重新选择。");return;
  }
  if(list.Any(f=>f.Block!=null)&&list.Where(f=>f.Block!=null).GroupBy(f=>f.Block).Any(g=>g.Count()!=g.Key.Items.Count)){
   Message("共享缓存须完整勾选。请重新扫描。");return;
  }
  var scopes=new HashSet<string>(list.Select(f=>f.Location),StringComparer.OrdinalIgnoreCase);
  if(list.Any(f=>!String.IsNullOrEmpty(f.Other)&&scopes.Contains(f.Other))){Message("选择中包含必须保留的副本。请重新选择。");return;}
  var summary=String.Join("\n",list.GroupBy(f=>f.Kind).Select(g=>g.Key+"   "+g.Count()+" 个"));
  if(list.Any(f=>f.Block!=null))summary+="\n共享网页缓存按组清理，退出应用后确认。离线内容可能失效。";
  var ask=new Window{Owner=w,Title="永久删除前核对",Width=660,Height=475,MinWidth=490,MinHeight=360,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var panel=new DockPanel{Margin=new Thickness(20)};
  var head=new TextBlock{Text="永久删除 "+list.Count+" 项  ·  "+Item.Format(list.Sum(f=>f.Bytes))+"\n不会移入回收站，无法撤销。请核对以下完整路径。",FontSize=16,Foreground=Brushes.Firebrick,Margin=new Thickness(0,0,0,12)};
  DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};
  var no=new Button{Content="取消",IsCancel=true,IsDefault=true,Padding=new Thickness(20,8,20,8)};
  var yes=new Button{Content="永久删除",Background=Brushes.Firebrick,Foreground=Brushes.White,Padding=new Thickness(20,8,20,8),Margin=new Thickness(12,0,0,0)};
  yes.Click+=(s,e)=>ask.DialogResult=true;actions.Children.Add(no);actions.Children.Add(yes);DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
  panel.Children.Add(new TextBox{Text=summary+"\n\n"+String.Join("\n",list.Select(f=>(f.EmptyFolder?"[仅空目录] ":"[文件] ")+f.Level+"  "+f.Location+(f.Duplicate?"    保留 → "+f.Other:""))),IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  ask.Content=panel;if(ask.ShowDialog()!=true)return;
  if(list.Any(f=>f.Grade==2)&&MessageBox.Show(w,"含谨慎处理项。请关闭对应程序，核实副本和离线内容。确认已有备份并永久删除？","再次确认",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  cleaning=true;B("Start").IsEnabled=false;B("Clean").IsEnabled=false;
  long removedBytes=0;
  int done=0,failed=0;
  long? before=AvailableSpace(list),after=null;
  w.IsEnabled=false;
  T("Heading").Text="正在核验及清理";
  T("Status").Text="正在检查文件状态，请勿关闭程序。";
  IProgress<int> progress=new Progress<int>(n=>{if(cleaning)T("Status").Text="已核验 "+n+" / "+list.Count+" 项";});
  try{
   await System.Threading.Tasks.Task.Run(()=>{
    if(list.Any(f=>f.Cold!=null||f.Block!=null))scan.ProcessEvidence();
    var processed=new HashSet<BlockGroup>();
    int checkedFiles=0;
    var last=Stopwatch.StartNew();
    foreach(var f in list){
     if(last.ElapsedMilliseconds>=150){progress.Report(checkedFiles);last.Restart();}
     checkedFiles++;
     try{
      if(f.Block!=null){
       if(processed.Add(f.Block)){
        try{if(Removal.DeleteBlock(f.Block,scan)){done+=f.Block.Items.Count;removedBytes+=f.Block.Items.Sum(x=>x.Bytes);}}
        catch{failed+=f.Block.Items.Count;}
       }
       continue;
      }
      if(!Valid(f)||f.Cold!=null&&scan.InUse(f.Cold.Dir))continue;
      if(Removal.DeleteVerified(f)){done++;removedBytes+=f.Bytes;}
     }catch{failed++;}
    }
   });
   after=AvailableSpace(list);
  }catch{Message("核验中断，未完成的项目已跳过。");}
  finally{cleaning=false;w.IsEnabled=true;B("Start").IsEnabled=true;}
  Set(all,false);all.Clear();B("Coverage").IsEnabled=false;Filter();
  T("Stats").Visibility=Visibility.Collapsed;Panels(false);ShowMode();T("Heading").Text="操作结束，请重新扫描";
  long? delta=after-before;
  string observed=delta.HasValue?"   ·   磁盘可用空间变化 "+(delta.Value>=0?"+":"−")+Item.Format(Math.Abs(delta.Value))+"（含其他程序活动）":"";
  T("Status").Text="永久删除 "+done+" 个（逻辑大小 "+Item.Format(removedBytes)+"），跳过 "+(list.Count-done-failed)+" 个，失败 "+failed+" 个"+observed;
 }
 [STAThread] public static void Main(string[] args){
  try{
   if(Scan.Elevated){MessageBox.Show("请使用普通用户启动。不会接管受限目录。","清屿");return;}
   var app=new Application();var desk=new Desk();
   app.Run(desk.w);
  }catch(Exception ex){if(args.Length>0){Console.Error.WriteLine(ex);Environment.ExitCode=1;}else MessageBox.Show(ex.Message,"清屿启动失败");}
 }
}
