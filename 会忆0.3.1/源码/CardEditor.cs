using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Shiyan {
partial class Studio {
 Func<bool> commitCards;
 bool FlushCards(){return commitCards==null||commitCards();}
 bool LeaveCards(){
  if(!FlushCards())return false;
  commitCards=null;
  var host=F<Grid>("CardArea");
  host.Children.Clear();host.Visibility=Visibility.Collapsed;
  if(current!=null)designAction.Visibility=Vis(!current.CompactResearchResults&&Posters.Has(current));
  return true;
 }

 static void MoveLayer(Layer l,Border box,double x,double y){
  l.X=Math.Round(Math.Max(0,Math.Min(540-l.W,x)));
  l.Y=Math.Floor(Math.Max(0,Math.Min(720-box.Height,y)));
  Canvas.SetLeft(box,l.X);Canvas.SetTop(box,l.Y);
  var bar=box.Tag as Canvas;
  if(bar!=null){Canvas.SetLeft(bar,l.X+5);Canvas.SetTop(bar,l.Y+box.Height+10);}
 }
 void Design(Job j,bool demo){
  if(!Posters.Has(j))return;
  var cards=Posters.For(j);
  selected=Posters.CopyText(j);
  int page=0,active=cards[0].Items.Count>=3?2:-1;
  bool sync=false,dirty=false,typing=false;
  Func<Poster> card=()=>cards[page];
  Func<Layer> layer=()=>active<0||active>=card().Items.Count?null:card().Items[active];
  var host=F<Grid>("CardArea");host.Children.Clear();host.Visibility=Visibility.Visible;
  designAction.Visibility=Visibility.Collapsed;
  var layout=new DockPanel();host.Children.Add(layout);
  var top=new DockPanel{Height=48,Margin=new Thickness(5,0,9,4)};
  DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
  Func<Panel,string,Button> button=(panel,t)=>{
   var b=Act(panel,t);b.Padding=new Thickness(8,5,8,5);b.Margin=new Thickness(2,0,0,0);b.FontSize=13;
   return b;
  };
  Func<StackPanel> row=()=>new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  var move=row();DockPanel.SetDock(move,Dock.Left);top.Children.Add(move);
  var before=button(move,"‹");before.FontSize=18;before.ToolTip="上一张";
  var pages=SelectMenu(move,cards.Select((p,i)=>(i==0?"封面  ":"配图  ")+(i+1)+" / "+cards.Count),0);
  pages.Width=120;pages.Height=32;pages.Padding=new Thickness(8,4,0,4);
  var after=button(move,"›");after.FontSize=18;after.ToolTip="下一张";
  var commands=row();DockPanel.SetDock(commands,Dock.Right);top.Children.Add(commands);
  var undoBtn=button(commands,"撤销");var redoBtn=button(commands,"重做");
  var export=button(commands,"导出本页 PNG");export.Background=PanelFill;export.Foreground=Ink;
  var save=button(commands,"保存设计");save.Background=AccentInk;save.Foreground=AccentText;
  save.Visibility=Vis(!demo);
  var saved=new TextBlock{Foreground=DimInk,FontSize=12,Margin=new Thickness(9,0,3,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  top.Children.Add(saved);
  var prop=new StackPanel{Margin=new Thickness(14,0,13,16)};
  var pane=new ScrollViewer{Content=prop,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  var right=new Border{Child=pane,Width=266,BorderBrush=LineColor,BorderThickness=new Thickness(1,0,0,0)};
  DockPanel.SetDock(right,Dock.Right);layout.Children.Add(right);
  var canvas=new Canvas{Width=540,Height=720,ClipToBounds=true,Focusable=true,UseLayoutRounding=false};
  TextOptions.SetTextFormattingMode(canvas,TextFormattingMode.Ideal);
  var stage=new DockPanel{Background=PanelFill};
  var hint=new TextBlock{Foreground=DimInk,Text="点选文字后拖动位置，双击可修改内容",TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(6,0,6,9),FontSize=12};
  DockPanel.SetDock(hint,Dock.Bottom);stage.Children.Add(hint);
  stage.Children.Add(new Viewbox{Child=new Border{Child=canvas,BorderThickness=new Thickness(1),BorderBrush=LineColor},Margin=new Thickness(13,13,13,9),Stretch=Stretch.Uniform});
  layout.Children.Add(stage);
  var tools=row();tools.Margin=new Thickness(0,1,0,2);prop.Children.Add(tools);
  var add=button(tools,"＋ 文字");add.Foreground=Ink;
  var raise=button(tools,"置顶");
  var del=button(tools,"删除文字");del.Foreground=Alert;
  var list=new ComboBox{Height=29,Padding=new Thickness(7,3,3,3),Margin=new Thickness(0,4,0,6),FontSize=13};prop.Children.Add(list);
  var edit=Edit(prop,"",88);edit.ToolTip="编辑所选文字，支持换行";edit.Padding=new Thickness(7);
  var info=Caption(prop,"");info.FontSize=12;info.Margin=new Thickness(0,3,0,0);
  var bgTitle=Caption(prop,"本页背景色");bgTitle.FontWeight=FontWeights.Bold;bgTitle.Margin=new Thickness(0,7,0,4);
  var bgPalette=new WrapPanel();prop.Children.Add(bgPalette);
  var bgRow=row();bgRow.Margin=new Thickness(0,5,0,0);prop.Children.Add(bgRow);
  var hex=new TextBox{Width=106,Height=31,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(6,2,3,2),BorderThickness=new Thickness(1),BorderBrush=LineColor,TextWrapping=TextWrapping.NoWrap,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,ToolTip="自定义颜色，例如 #FAFAF3"};
  bgRow.Children.Add(hex);var apply=button(bgRow,"应用");var reset=button(bgRow,"还原");
  var textTitle=Caption(prop,"文字样式");textTitle.FontWeight=FontWeights.Bold;
  var inkPalette=new WrapPanel();prop.Children.Add(inkPalette);
  var bold=Check(prop,"粗体",false);
  var fontNote=Caption(prop,"字号");var size=new Slider{Minimum=10,Maximum=90,TickFrequency=1,IsSnapToTickEnabled=true};prop.Children.Add(size);
  var widthNote=Caption(prop,"文本框宽度");var width=new Slider{Minimum=70,Maximum=540,TickFrequency=1,IsSnapToTickEnabled=true};prop.Children.Add(width);
  var themeNote=Caption(prop,"配色与插画");themeNote.FontWeight=FontWeights.Bold;
  var theme=SelectMenu(prop,Posters.Themes,0);
  var motif=SelectMenu(prop,new[]{"翻开的书","城市天际线","绿植","增长图表","山间日出","行星","经典页脚","纯色背景"},0);motif.Margin=new Thickness(0,6,0,6);
  var photos=row();prop.Children.Add(photos);
  var photo=button(photos,"导入背景图");var clear=button(photos,"移除图片");
  Caption(prop,"图卡尺寸 1080 × 1440，每张可单独编辑。");

  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
  var undo=new List<Tuple<int,int,Poster>>();var redo=new List<Tuple<int,int,Poster>>();
  Action refresh=null,update=null,draw=null;
  Action status=()=>{
   undoBtn.IsEnabled=undo.Count>0;redoBtn.IsEnabled=redo.Count>0;
   saved.Text=demo?"示例 · 仅预览":dirty?"正在保存…":"自动保存";
  };
  Func<bool> persist=()=>{
   timer.Stop();
   if(!dirty||demo)return true;
   try{
    Local.SaveMeeting(j);
    dirty=false;saved.Text="已保存";saved.Foreground=DimInk;return true;
   }catch(Exception ex){
    saved.Text="未保存";saved.Foreground=Alert;
    Notify("图卡未保存，请检查磁盘空间后点“保存设计”。"+ex.Message);return false;
   }
  };
  commitCards=()=>{
   if(persist())return true;
   Error("图卡保存失败。请检查文件夹权限或磁盘空间后重试，也可以先导出本页 PNG。");
   return false;
  };
  timer.Tick+=(s,e)=>persist();
  Action changed=()=>{
   j.Designs=cards;
   selected=Posters.CopyText(j);
   if(!demo){dirty=true;timer.Stop();timer.Start();}
   status();
  };
  Func<Tuple<int,int,Poster>> snap=()=>Tuple.Create(page,active,card().Clone());
  Action checkpoint=()=>{
   typing=false;
   undo.Add(snap());if(undo.Count>60)undo.RemoveAt(0);redo.Clear();
  };
  Action<List<Tuple<int,int,Poster>>,List<Tuple<int,int,Poster>>> restore=(src,dest)=>{
   if(src.Count==0)return;
   var item=src.Last();src.RemoveAt(src.Count-1);page=item.Item1;
   dest.Add(Tuple.Create(page,item.Item2,card().Clone()));
   cards[page]=item.Item3;active=item.Item2;typing=false;changed();refresh();
  };
  undoBtn.Click+=(s,e)=>restore(undo,redo);redoBtn.Click+=(s,e)=>restore(redo,undo);
  Func<Border> box=()=>canvas.Children.OfType<Border>().ElementAtOrDefault(active);
  Action location=()=>{
   var l=layer();
   if(l==null){info.Text="点选图中文字，或从上方列表选择。";return;}
   var border=box();if(border==null)return;
   var t=(TextBlock)border.Child;
   bool clip=t.DesiredSize.Height>l.Height-7||l.Y+border.Height>720;
   info.Text=clip?"文字越界，请上移或缩短。":"横向 "+l.X+"    纵向 "+l.Y+"    实际字号 "+t.FontSize;
   info.Foreground=clip?Alert:DimInk;
  };
  Action<Border,int> bind=(b,idx)=>{
   b.Cursor=Cursors.SizeAll;b.ToolTip="拖动调整位置，双击改文字";Point anchor=new Point();double x=0,y=0;bool moved=false;
   b.MouseLeftButtonDown+=(s,e)=>{
    e.Handled=true;active=idx;canvas.Focus();
    foreach(var child in canvas.Children.OfType<Border>())child.BorderBrush=Brushes.Transparent;
    b.BorderBrush=Paint("#2082FA");update();location();pane.ScrollToTop();
    if(e.ClickCount==2){edit.Focus();edit.SelectAll();return;}
    anchor=e.GetPosition(canvas);x=layer().X;y=layer().Y;moved=false;b.CaptureMouse();
   };
   b.MouseMove+=(s,e)=>{
    if(!b.IsMouseCaptured||e.LeftButton!=MouseButtonState.Pressed||active!=idx)return;
    var d=e.GetPosition(canvas)-anchor;if(!moved&&d.Length<2)return;
    if(!moved){checkpoint();moved=true;}
    MoveLayer(layer(),b,x+d.X,y+d.Y);location();
   };
   b.MouseLeftButtonUp+=(s,e)=>{if(b.IsMouseCaptured)b.ReleaseMouseCapture();};
   b.LostMouseCapture+=(s,e)=>{if(moved){moved=false;changed();}};
  };
  draw=()=>{Posters.DrawBoard(canvas,card(),active,bind);location();};
  Action labels=()=>{fontNote.Text="字号    "+size.Value;widthNote.Text="文本框宽度    "+width.Value;};
  Action updateBackground=()=>{
   hex.Text=string.IsNullOrEmpty(card().Background)?Posters.Colors(card().Theme)[0]:card().Background;
   foreach(Button swatch in bgPalette.Children){
    bool match=hex.Text==(string)swatch.Tag;
    swatch.BorderBrush=match?Ink:LineColor;swatch.BorderThickness=new Thickness(match?2:1);
   }
   clear.IsEnabled=!string.IsNullOrEmpty(card().Photo);
  };
  update=()=>{
   sync=true;typing=false;
   pages.SelectedIndex=page;before.IsEnabled=page>0;after.IsEnabled=page+1<cards.Count;
   theme.SelectedItem=card().Theme;motif.SelectedIndex=Array.IndexOf(Posters.Motifs,card().Motif);
   var l=layer();
   list.ItemsSource=card().Items.Select((a,i)=>(i+1).ToString("00")+"  "+(a.Role==""?"文字":a.Role)+"  ·  "+Local.Cut(a.Text.Replace("\r","").Replace("\n"," "),10)).ToList();
   list.SelectedIndex=active;
   foreach(var el in new UIElement[]{edit,raise,del,size,width,bold,inkPalette})el.IsEnabled=l!=null;
   edit.Text=l==null?"":l.Text;size.Value=l==null?28:l.Size;width.Value=l==null?360:l.W;bold.IsChecked=l!=null&&l.Bold;
   labels();updateBackground();sync=false;
  };
  refresh=()=>{update();draw();};
  pages.SelectionChanged+=(s,e)=>{if(sync||pages.SelectedIndex<0)return;page=pages.SelectedIndex;active=card().Items.Count>=3?2:-1;refresh();pane.ScrollToTop();};
  before.Click+=(s,e)=>{if(page>0)pages.SelectedIndex=page-1;};
  after.Click+=(s,e)=>{if(page+1<cards.Count)pages.SelectedIndex=page+1;};
  list.SelectionChanged+=(s,e)=>{if(sync)return;active=list.SelectedIndex;refresh();};
  canvas.MouseLeftButtonDown+=(s,e)=>{active=-1;canvas.Focus();refresh();};
  edit.LostKeyboardFocus+=(s,e)=>{typing=false;};
  edit.TextChanged+=(s,e)=>{
   if(sync||layer()==null)return;
   if(!typing){checkpoint();typing=true;}
   layer().Text=edit.Text;draw();changed();
   var items=list.ItemsSource as List<string>;
   if(items!=null&&active<items.Count){
    items[active]=(active+1).ToString("00")+"  "+(layer().Role==""?"文字":layer().Role)+"  ·  "+Local.Cut(edit.Text.Replace("\r","").Replace("\n"," "),10);
    sync=true;list.Items.Refresh();list.SelectedIndex=active;sync=false;
   }
  };
  Action remove=()=>{if(layer()==null)return;checkpoint();card().Items.RemoveAt(active);active=-1;changed();refresh();};
  del.Click+=(s,e)=>remove();
  raise.Click+=(s,e)=>{if(layer()==null)return;checkpoint();var l=layer();card().Items.RemoveAt(active);card().Items.Add(l);active=card().Items.Count-1;changed();refresh();};
  add.Click+=(s,e)=>{
   checkpoint();card().Items.Add(new Layer{Text="添加文字",X=40,Y=375,W=360,Size=32,Height=180,Ink=Posters.Colors(card().Theme)[1]});
   active=card().Items.Count-1;changed();refresh();pane.ScrollToTop();edit.Focus();edit.SelectAll();
  };
  canvas.KeyDown+=(s,e)=>{
   if(layer()==null)return;
   if(e.Key==Key.Delete){remove();e.Handled=true;return;}
   int step=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?10:1;
   int dx=e.Key==Key.Left?-step:e.Key==Key.Right?step:0;
   int dy=e.Key==Key.Up?-step:e.Key==Key.Down?step:0;
   if(dx==0&&dy==0)return;
   if(!e.IsRepeat)checkpoint();
   MoveLayer(layer(),box(),layer().X+dx,layer().Y+dy);location();changed();e.Handled=true;
  };
  layout.PreviewKeyDown+=(s,e)=>{
   if(hex.IsKeyboardFocusWithin)return;
   if(Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.Z||e.Key==Key.Y)){
    if(e.Key==Key.Z)restore(undo,redo);else restore(redo,undo);e.Handled=true;
   }
  };

  Action<string> background=value=>{
   string v=value.Trim().ToUpperInvariant();
   if(!System.Text.RegularExpressions.Regex.IsMatch(v,"^#[0-9A-F]{6}$")){
    Notify("背景色请填六位颜色代码，例如 #DDE8FF。");hex.Focus();hex.SelectAll();return;
   }
   checkpoint();card().Background=v;updateBackground();draw();changed();
   Notify("本页背景已更新，文字颜色可在右侧“文字样式”中调整。");
  };
  apply.Click+=(s,e)=>background(hex.Text);
  reset.Click+=(s,e)=>background(Posters.Colors(card().Theme)[0]);
  hex.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){background(hex.Text);e.Handled=true;}};
  Action<WrapPanel,string[],Action<string>> palette=(panel,colors,pick)=>{
   foreach(string value in colors){
    string col=value;
    var b=button(panel,"");b.Tag=col;b.Background=Paint(col);b.BorderBrush=LineColor;
    b.Width=26;b.Height=26;b.Margin=new Thickness(2);b.Padding=new Thickness(0);b.ToolTip=col;
    System.Windows.Automation.AutomationProperties.SetName(b,(panel==bgPalette?"背景色 ":"文字颜色 ")+col);
    b.Click+=(s,e)=>pick(col);
   }
  };
  palette(bgPalette,new[]{"#FAFAF3","#FFFFFF","#FFF2DA","#FFE4EA","#E9E3F8","#DDE8FF","#D9F0EC","#EBF3DC","#F7D6C9","#EECAD7","#B5C9ED","#0D3B31","#172527","#242545"},background);
  palette(inkPalette,new[]{"#132B27","#FFFFFF","#08745B","#DF452D","#213DA1","#FFBD38","#9A275B"},col=>{
   if(layer()==null)return;checkpoint();layer().Ink=col;draw();changed();
  });
  size.PreviewMouseLeftButtonDown+=(s,e)=>checkpoint();
  width.PreviewMouseLeftButtonDown+=(s,e)=>checkpoint();
  size.ValueChanged+=(s,e)=>{if(sync||layer()==null)return;if(!size.IsMouseCaptureWithin)checkpoint();layer().Size=size.Value;labels();draw();changed();};
  width.ValueChanged+=(s,e)=>{if(sync||layer()==null)return;if(!width.IsMouseCaptureWithin)checkpoint();layer().W=width.Value;layer().X=Math.Min(layer().X,540-width.Value);labels();draw();changed();};
  bold.Click+=(s,e)=>{if(layer()==null)return;checkpoint();layer().Bold=bold.IsChecked==true;draw();changed();};
  theme.SelectionChanged+=(s,e)=>{
   if(sync||theme.SelectedIndex<0)return;checkpoint();
   var old=Posters.Colors(card().Theme);card().Theme=(string)theme.SelectedItem;var colors=Posters.Colors(card().Theme);card().Background="";
   foreach(var l in card().Items){
    int k=Array.IndexOf(old,l.Ink);if(k>=0&&l.Role!="标签")l.Ink=colors[k];
   }
   updateBackground();draw();changed();
  };
  motif.SelectionChanged+=(s,e)=>{
   if(sync||motif.SelectedIndex<0)return;checkpoint();
   card().Photo="";card().Motif=Posters.Motifs[motif.SelectedIndex];updateBackground();draw();changed();
  };
  photo.Click+=(s,e)=>{
   var pick=new OpenFileDialog{Filter="背景图片|*.png;*.jpg;*.jpeg;*.bmp"};
   if(pick.ShowDialog(w)!=true)return;
   try{
    var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
    img.DecodePixelWidth=1080;img.UriSource=new Uri(pick.FileName);img.EndInit();
    var enc=new JpegBitmapEncoder{QualityLevel=86};enc.Frames.Add(BitmapFrame.Create(img));
    using(var buf=new MemoryStream()){
     enc.Save(buf);if(buf.Length>3200000)throw new IOException("请使用尺寸较小的图片。");
     checkpoint();card().Photo=Convert.ToBase64String(buf.ToArray());updateBackground();draw();changed();
    }
   }catch(Exception ex){Error(ex.Message);}
  };
  clear.Click+=(s,e)=>{checkpoint();card().Photo="";updateBackground();draw();changed();};
  save.Click+=(s,e)=>{if(FlushCards()){saved.Text="已保存";Notify("图卡设计已保存，下次打开本地记录可继续编辑。");}};
  export.Click+=(s,e)=>{
   try{
    string dir=Local.At("导出");Directory.CreateDirectory(dir);
    var pick=new SaveFileDialog{Filter="PNG 图片|*.png",FileName="会忆-图文卡-"+(page+1).ToString("00")+".png",InitialDirectory=dir};
    if(pick.ShowDialog(w)==true){
     File.WriteAllBytes(pick.FileName,Posters.Render(card()));SavedPng(pick.FileName);
    }
   }catch(Exception ex){Error("保存图片失败，"+ex.Message);}
  };
  status();refresh();
  Notify(demo?"示例修改仅在本次预览中保留，可直接导出。":"拖动文字移动位置，方向键微调，右侧修改内容和背景色。修改自动保存在本机。");
 }
}
}
