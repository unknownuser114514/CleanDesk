using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

public partial class Item {
 public string ReviewLine {get{return (EmptyFolder?"[仅空目录] ":"[文件] ")+Level+"  "+Location+(Duplicate?"\n    保留 → "+Other:"");}}
}
internal static class ReviewWindow {
 internal static Window Create(Window owner,List<Item> list){
  var ask=new Window{Title="永久删除前核对",Width=760,Height=540,MinWidth=500,MinHeight=390,WindowStartupLocation=WindowStartupLocation.CenterOwner};
  if(owner!=null)ask.Owner=owner;
  var panel=new DockPanel{Margin=new Thickness(18)};
  var head=new TextBlock{Text="永久删除 "+list.Count.ToString("N0")+" 项  ·  "+Item.Format(list.Sum(f=>f.Bytes))+"\n不会移入回收站，无法撤销。请核对以下完整路径。",
   FontSize=16,TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Firebrick,Margin=new Thickness(0,0,0,9)};
  DockPanel.SetDock(head,Dock.Top);panel.Children.Add(head);
  string summary=String.Join("    ",list.GroupBy(f=>f.Kind).Select(g=>g.Key+" "+g.Count()+" 个"));
  var info=new ScrollViewer{Content=new TextBlock{Text=summary,TextWrapping=TextWrapping.Wrap},MaxHeight=62,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,0,0,9)};
  DockPanel.SetDock(info,Dock.Top);panel.Children.Add(info);
  if(list.Any(f=>f.Block!=null)){
   var alert=new TextBlock{Text="共享网页缓存按组清理，退出应用后确认。离线内容可能失效。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
   DockPanel.SetDock(alert,Dock.Top);panel.Children.Add(alert);
  }
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
  var no=new Button{Content="取消",IsCancel=true,IsDefault=true,Padding=new Thickness(20,8,20,8)};
  var yes=new Button{Content="永久删除",Background=Brushes.Firebrick,Foreground=Brushes.White,Padding=new Thickness(20,8,20,8),Margin=new Thickness(12,0,0,0)};
  yes.Click+=(s,e)=>ask.DialogResult=true;actions.Children.Add(no);actions.Children.Add(yes);DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);
  // The reviewed set is fixed. Only visible paths are formatted and laid out.
  var paths=new ListBox{ItemsSource=list,HorizontalContentAlignment=HorizontalAlignment.Stretch};
  VirtualizingPanel.SetIsVirtualizing(paths,true);
  VirtualizingPanel.SetVirtualizationMode(paths,VirtualizationMode.Recycling);
  ScrollViewer.SetCanContentScroll(paths,true);
  ScrollViewer.SetHorizontalScrollBarVisibility(paths,ScrollBarVisibility.Disabled);
  var text=new FrameworkElementFactory(typeof(TextBox));
  text.SetValue(TextBox.IsReadOnlyProperty,true);
  text.SetValue(TextBox.TextWrappingProperty,TextWrapping.Wrap);
  text.SetValue(Control.BorderThicknessProperty,new Thickness(0));
  text.SetValue(Control.BackgroundProperty,Brushes.Transparent);
  text.SetBinding(Control.ForegroundProperty,new Binding("Foreground"){RelativeSource=new RelativeSource(RelativeSourceMode.FindAncestor,typeof(ListBoxItem),1)});
  text.SetBinding(TextBox.TextProperty,new Binding("ReviewLine"){Mode=BindingMode.OneWay});
  paths.ItemTemplate=new DataTemplate{VisualTree=text};
  panel.Children.Add(paths);ask.Content=panel;return ask;
 }
}
