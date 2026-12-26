using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace Shiyan {
public class Look {
 public bool Dark;
 public int Strength=52,Zoom=100;
 public double CenterX=.5,CenterY=.5;
 public string Picture="";
 public Look Clone(){return (Look)MemberwiseClone();}
}
partial class Studio{
 readonly Dictionary<string,SolidColorBrush> theme=new Dictionary<string,SolidColorBrush>();
 Brush Ink {get{return theme["Ink"];}}
 Brush DimInk {get{return theme["DimInk"];}}
 Brush Paper {get{return theme["Paper"];}}
 Brush PanelFill {get{return theme["PanelFill"];}}
 Brush LineColor {get{return theme["LineColor"];}}
 Brush AccentInk {get{return theme["AccentInk"];}}
 Brush AccentText {get{return theme["AccentText"];}}
 Brush Tinted {get{return theme["Tinted"];}}
 Brush Alert {get{return theme["Alert"];}}
 Look look=new Look();
 BitmapSource wallpaper;
 string LookFile{get{return Path.Combine(Local.Data,"外观.dat");}}
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 void SetFrame(Window window){
  try{
   var hwnd=new WindowInteropHelper(window).Handle;
   if(hwnd==IntPtr.Zero)return;
   int value=previewDark?1:0;
   if(DwmSetWindowAttribute(hwnd,20,ref value,4)!=0)DwmSetWindowAttribute(hwnd,19,ref value,4);
  }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
 }
 bool previewDark;
 void Swatch(string key,string light,string dark){
  var color=(Color)ColorConverter.ConvertFromString(previewDark?dark:light);
  SolidColorBrush brush;
  if(!theme.TryGetValue(key,out brush)||brush.IsFrozen){
   brush=new SolidColorBrush(color);theme[key]=brush;
  }else{
   if(brush.Color==color)return;
   brush.Color=color;
  }
  // XAML can freeze a resource when a style first uses it. Keep live control brushes separate.
  var shared=brush.Clone();shared.Freeze();w.Resources[key]=shared;
 }
 Look displayedLook;
 void PositionWallpaper(){
  var wall=F<Border>("Wallpaper");
  var brush=wall.Background as ImageBrush;
  if(brush!=null)brush.Viewbox=WallpaperCrop.View(displayedLook,(BitmapSource)brush.ImageSource,wall.RenderSize);
 }
 void Recolor(Look style,BitmapSource picture){
  previewDark=style.Dark;
  Swatch("Ink","#141414","#FFFFFF");Swatch("DimInk","#606060","#C0C0C0");
  Swatch("Paper","#FFFFFF","#000000");Swatch("Sidebar","#F7F7F7","#101010");
  Swatch("PanelFill","#F6F6F6","#161616");Swatch("Tinted","#E6E6E6","#303030");
  Swatch("Edge","#C8C8C8","#535353");Swatch("LineColor","#DEDEDE","#383838");
  Swatch("AccentInk","#171717","#F5F5F5");Swatch("AccentText","#FFFFFF","#0D0D0D");
  Swatch("Alert","#983823","#FFB9A6");
  var wall=F<Border>("Wallpaper");
  bool custom=picture!=null;
  displayedLook=style;
  wall.Background=custom?new ImageBrush(picture){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.RelativeToBoundingBox}:null;
  PositionWallpaper();
  wall.Opacity=Math.Max(0.10,Math.Min(.95,style.Strength*.01));
  var home=F<Border>("Welcome");
  home.Background=custom?Brushes.Transparent:PanelFill;home.BorderBrush=custom?Brushes.Transparent:LineColor;
  var wash=new SolidColorBrush(((SolidColorBrush)Paper).Color){Opacity=.88};
  F<Border>("Intro").Background=custom?wash:Brushes.Transparent;
  Show("Artwork",!custom);
  F<Border>("Entry").Background=custom?wash:Paper;
  foreach(var name in new[]{"Toolbar","StepsTray","FooterTray","TabTray"}){
   var area=F<Border>(name);
   area.Background=custom?wash:Brushes.Transparent;
  }
  SetFrame(w);
  foreach(var dialog in tools.Values)SetFrame(dialog);
 }
 static BitmapSource LoadBackground(byte[] bytes){
  if(bytes.Length==0||bytes.Length>40*1024*1024)throw new IOException("请选择不超过 40 MB 的图片。");
  using(var stream=new MemoryStream(bytes,false)){
   var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
   int x=frame.PixelWidth,y=frame.PixelHeight;
   if(x<1||y<1||x>30000||y>30000||(long)x*y>90000000)throw new IOException("图片尺寸过大，请先缩小后再试。");
   int orientation=1;
   try{
    var meta=frame.Metadata as BitmapMetadata;
    if(meta!=null&&meta.ContainsQuery("/app1/ifd/{ushort=274}"))orientation=Convert.ToInt32(meta.GetQuery("/app1/ifd/{ushort=274}"));
   }catch(Exception){}
   stream.Position=0;
   var image=new BitmapImage();
   image.BeginInit();image.StreamSource=stream;image.CacheOption=BitmapCacheOption.OnLoad;
   if(x>=y&&x>2560)image.DecodePixelWidth=2560;
   else if(y>x&&y>2560)image.DecodePixelHeight=2560;
   if(orientation==6)image.Rotation=Rotation.Rotate90;
   if(orientation==3)image.Rotation=Rotation.Rotate180;
   if(orientation==8)image.Rotation=Rotation.Rotate270;
   image.EndInit();image.Freeze();return image;
  }
 }
 static string StoreBackground(BitmapSource bmp){
  var png=new PngBitmapEncoder();
  png.Frames.Add(BitmapFrame.Create(bmp,null,null,null));
  using(var stream=new MemoryStream()){png.Save(stream);return Convert.ToBase64String(stream.ToArray());}
 }
 void InitLook(){
  if(File.Exists(LookFile))try{
   look=Local.Read<Look>(LookFile)??new Look();
   if(!String.IsNullOrEmpty(look.Picture))wallpaper=LoadBackground(Convert.FromBase64String(look.Picture));
  }catch{look=new Look();wallpaper=null;Notify("上次的外观设置无法读取，已恢复白色背景。");}
  F<Border>("Wallpaper").SizeChanged+=(s,e)=>PositionWallpaper();
  Recolor(look,wallpaper);w.SourceInitialized+=(s,e)=>SetFrame(w);
  var ico=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
  if(ico!=null)using(ico){
    var logo=Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
    logo.Freeze();w.Icon=logo;F<Image>("Logo").Source=logo;
  }
  B("Customize").Click+=(s,e)=>Customize();
 }
 void SaveLook(Look state,BitmapSource image){
  var next=state.Clone();
  next.Picture=image==null?"":image==wallpaper&&look.Picture!=""?look.Picture:StoreBackground(image);
  Local.Write(LookFile,next);look=next;wallpaper=image;
 }

 static Rect SceneBounds(FrameworkElement scene){
  var offset=VisualTreeHelper.GetOffset(scene);
  return new Rect(offset.X,offset.Y,scene.ActualWidth,scene.ActualHeight);
 }
 static VisualBrush SceneBrush(FrameworkElement scene){
  return new VisualBrush(scene){AutoLayoutContent=false,Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,
    Viewbox=SceneBounds(scene)};
 }
 void SaveScenePreview(string path){
  w.UpdateLayout();
  var scene=F<Grid>("Scene");
  if(scene.ActualWidth<1||scene.ActualHeight<1)throw new IOException("请先恢复主窗口。");
  double scale=Math.Min(2,2560/Math.Max(scene.ActualWidth,scene.ActualHeight));
  int width=(int)Math.Round(scene.ActualWidth*scale),height=(int)Math.Round(scene.ActualHeight*scale);
  var frame=new Rect(0,0,width,height);
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen()){
   dc.DrawRectangle(Paper,null,frame);
   dc.DrawRectangle(SceneBrush(scene),null,frame);
  }
  var bmp=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
  bmp.Render(visual);
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
  using(var file=File.Create(path))png.Save(file);
 }

 void Customize(){
  if(ActivateTool("custom"))return;
  var edit=look.Clone();
  var pending=wallpaper;
  var pane=new StackPanel();
  var dlg=ToolWindow("自定义",pane,710);
  dlg.MinWidth=Math.Min(556,dlg.Width);
  Caption(pane,"外观");
  var choices=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
  pane.Children.Add(choices);
  Func<bool,Button> tile=dark=>{
   var text=dark?"深色":"浅色";
   var body=new StackPanel();
   body.Children.Add(new TextBlock{Text="会忆   Aa",FontSize=19,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,5)});
   body.Children.Add(new TextBlock{Text=text,FontSize=13});
   var btn=Act(choices,"");btn.Margin=dark?new Thickness(6,0,0,0):new Thickness(0,0,6,0);
   btn.Content=body;btn.BorderThickness=new Thickness(2);btn.Padding=new Thickness(12,9,12,9);
   btn.Foreground=dark?Brushes.White:Brushes.Black;btn.Background=dark?Brushes.Black:Brushes.White;
   System.Windows.Automation.AutomationProperties.SetName(btn,text+"模式");return btn;
  };
  var light=tile(false);var night=tile(true);
  var wall=F<Border>("Wallpaper");
  var scene=F<Grid>("Scene");
  var images=new System.Windows.Controls.Primitives.UniformGrid{Columns=2,Margin=new Thickness(0,7,0,0)};
  pane.Children.Add(images);
  var left=new StackPanel{Margin=new Thickness(0,0,7,0)};
  var right=new StackPanel{Margin=new Thickness(7,0,0,0)};
  images.Children.Add(left);images.Children.Add(right);
  Caption(left,"工作区背景图");Caption(right,"工作区实时预览");
  var crop=new WallpaperCrop(wall,PositionWallpaper);
  var empty=new TextBlock{Text="使用纯色背景",Foreground=DimInk,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  var holder=new Grid();
  holder.Children.Add(empty);holder.Children.Add(crop);
  double height=Math.Max(156,Math.Min(232,SystemParameters.WorkArea.Height*.26));
  left.Children.Add(new Border{CornerRadius=new CornerRadius(9),Height=height,Padding=new Thickness(7),Background=Tinted,Child=holder});
  var live=SceneBrush(scene);
  var mini=new Border{Background=live,IsHitTestVisible=false};
  var paper=new Border{Child=mini,Background=Paper};
  var inset=new Grid{Children={paper}};
  right.Children.Add(new Border{CornerRadius=new CornerRadius(9),Height=height,Padding=new Thickness(7),Background=Tinted,Child=inset});
  Action fit=()=>{
   live.Viewbox=SceneBounds(scene);
   double scale=Math.Min(inset.ActualWidth/Math.Max(1,scene.ActualWidth),inset.ActualHeight/Math.Max(1,scene.ActualHeight));
   paper.Width=scale*scene.ActualWidth;paper.Height=scale*scene.ActualHeight;
   crop.InvalidateVisual();
  };
  SizeChangedEventHandler resized=(s,e)=>fit();
  scene.SizeChanged+=resized;inset.SizeChanged+=resized;
  var strip=Actions(left);strip.Margin=new Thickness(0,7,0,0);
  var remove=Act(strip,"移除图片");
  var choose=Act(strip,"选择图片…");choose.Background=Tinted;
  var render=Actions(right);render.Margin=strip.Margin;
  var center=Act(render,"重置取景");
  var preview=Act(render,"生成预览图");
  preview.ToolTip="生成当前工作区的 PNG 图片，包含画面中的文字。";
  Func<StackPanel,string,int,int,int,Slider> range=(host,name,min,max,value)=>{
   var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,IsSnapToTickEnabled=true,Value=value,
     Foreground=Ink,IsMoveToPointEnabled=true,Margin=new Thickness(0,3,0,2)};
   System.Windows.Automation.AutomationProperties.SetName(slider,name);
   host.Children.Add(slider);return slider;
  };
  var ratio=Caption(left,"");
  var zoom=range(left,"缩放比例",100,WallpaperCrop.MaxZoom,edit.Zoom);
  crop.MouseWheel+=(s,e)=>{
   if(pending!=null&&e.Delta!=0){zoom.Value=Math.Max(zoom.Minimum,Math.Min(zoom.Maximum,zoom.Value+Math.Sign(e.Delta)*10));e.Handled=true;}
  };
  var level=Caption(right,"");
  var transparency=range(right,"图片不透明度",10,95,edit.Strength);
  var guide=Caption(pane,"拖动白框取景，滚轮缩放，方向键微调。100% 刚好铺满工作区。");
  var hint=Caption(pane,"图片仅保存在本机，不会放进导出的文档或图文卡。");
  hint.Margin=new Thickness(0,6,0,0);
  var actions=Actions(pane);
  var reset=Act(actions,"恢复默认");var cancel=Act(actions,"取消");var save=Act(actions,"保存",true);
  Action updateLabels=()=>{
   ratio.Text="缩放比例   "+edit.Zoom+"%";
   level.Text="图片不透明度   "+edit.Strength+"%";
  };
  Action refresh=()=>{
   Recolor(edit,pending);
   light.BorderBrush=edit.Dark?LineColor:Ink;night.BorderBrush=edit.Dark?Ink:LineColor;
   ((TextBlock)((StackPanel)light.Content).Children[1]).Text=edit.Dark?"浅色":"浅色   ✓";
   ((TextBlock)((StackPanel)night.Content).Children[1]).Text=edit.Dark?"深色   ✓":"深色";
   updateLabels();
   zoom.IsEnabled=transparency.IsEnabled=remove.IsEnabled=center.IsEnabled=pending!=null;
   empty.Visibility=Vis(pending==null);crop.Visibility=guide.Visibility=Vis(pending!=null);
   crop.SetPicture(edit,pending);
  };
  Action resetView=()=>{
   edit.CenterX=edit.CenterY=.5;edit.Zoom=100;zoom.Value=100;
   PositionWallpaper();crop.InvalidateVisual();
  };
  light.Click+=(s,e)=>{edit.Dark=false;refresh();};
  night.Click+=(s,e)=>{edit.Dark=true;refresh();};
  center.Click+=(s,e)=>resetView();
  remove.Click+=(s,e)=>{pending=null;resetView();hint.Text="保存后将使用纯色背景。";refresh();};
  zoom.ValueChanged+=(s,e)=>{
   edit.Zoom=(int)Math.Round(zoom.Value);
   PositionWallpaper();crop.InvalidateVisual();updateLabels();
  };
  transparency.ValueChanged+=(s,e)=>{
   edit.Strength=(int)Math.Round(transparency.Value);
   wall.Opacity=edit.Strength*.01;updateLabels();
  };
  preview.Click+=(s,e)=>{
   try{
    var file=new SaveFileDialog{Title="生成工作区预览图（含当前页面文字，请留意隐私）",Filter="PNG 图片|*.png",
     FileName="会忆-工作区预览.png",DefaultExt=".png",AddExtension=true,OverwritePrompt=true};
    if(file.ShowDialog(dlg)!=true)return;
    SaveScenePreview(file.FileName);
    hint.Text="已生成预览图，分享前请检查画面中的文字。";
   }catch(Exception ex){hint.Text="无法生成预览图。"+ex.Message;}
  };
  choose.Click+=(s,e)=>{
   var dlgPick=new OpenFileDialog{Title="选择工作区背景图",Filter="图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff;*.gif"};
   if(dlgPick.ShowDialog(dlg)!=true)return;
   try{
    if(new FileInfo(dlgPick.FileName).Length>40*1024*1024)throw new IOException("请选择不超过 40 MB 的图片。");
    pending=LoadBackground(File.ReadAllBytes(dlgPick.FileName));
    resetView();hint.Text="保存后可以移动原图。";refresh();
   }catch(Exception ex){hint.Text="无法读取图片。"+ex.Message;}
  };
  reset.Click+=(s,e)=>{edit=new Look();pending=null;resetView();transparency.Value=edit.Strength;hint.Text="已恢复默认外观，点保存后生效。";refresh();};
  cancel.Click+=(s,e)=>dlg.Close();
  save.Click+=(s,e)=>{
   try{SaveLook(edit,pending);dlg.Close();Notify("已保存外观设置。");}
   catch(Exception err){hint.Text="保存失败。"+err.Message;}
  };
  dlg.Closed+=(s,e)=>{scene.SizeChanged-=resized;mini.Background=null;Recolor(look,wallpaper);};
  refresh();ShowTool("custom",dlg);
 }
}
}
