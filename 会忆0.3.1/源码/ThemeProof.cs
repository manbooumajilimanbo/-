#if CHECK
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Threading;
namespace Shiyan {
partial class Studio{
 void RunPump(Func<Task> test){
  var old=SynchronizationContext.Current;
  SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(w.Dispatcher));
  try{
   var frame=new DispatcherFrame();
   Task task=test();
   if(!task.IsCompleted){
    task.GetAwaiter().OnCompleted(()=>frame.Continue=false);
    Dispatcher.PushFrame(frame);
   }
   task.GetAwaiter().GetResult();
  }finally{SynchronizationContext.SetSynchronizationContext(old);}
 }
 void WindowImage(Window win,string filename){
  win.UpdateLayout();
  var area=(FrameworkElement)win.Content;
  var size=new Rect(new Size(area.ActualWidth+area.Margin.Left+area.Margin.Right,area.ActualHeight+area.Margin.Top+area.Margin.Bottom));
  var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
  var v=new DrawingVisual();using(var g=v.RenderOpen())g.DrawRectangle(win.Background,null,size);
  bitmap.Render(v);bitmap.Render(area);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bitmap));using(var f=File.Create(filename+".png"))enc.Save(f);
 }
 // Distinct sky and ground colors let us check actual pixels after dragging the frame.
 static BitmapSource SampleWallpaper(){
  var bitmap=new RenderTargetBitmap(1600,900,96,96,PixelFormats.Pbgra32);
  var drawing=new DrawingVisual();
  using(var dc=drawing.RenderOpen()){
   dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(45,106,160),Color.FromRgb(255,211,167),90),null,new Rect(0,0,1600,900));
   dc.DrawEllipse(Paint("#FFE9BF"),null,new Point(1310,590),92,92);
   dc.DrawGeometry(Paint("#648497"),null,Geometry.Parse("M0,530 L300,282 614,559 876,394 1280,807 1543,559 1600,590 1600,900 0,900 Z"));
   dc.DrawGeometry(Paint("#315468"),null,Geometry.Parse("M0,720 L288,484 630,730 987,642 1211,792 1600,677 1600,900 0,900 Z"));
   dc.DrawGeometry(Paint("#1B344A"),null,Geometry.Parse("M0,795 L550,649 875,835 1260,820 1600,738 1600,900 0,900 Z"));
  }
  bitmap.Render(drawing);bitmap.Freeze();return bitmap;
 }

 void ThemeProof(){
  Require(B("Customize").IsVisible,"customize navigation");
  SaveLook(new Look(),null);
  Recolor(look,wallpaper);
  Require(((SolidColorBrush)w.Background).Color==Colors.White,"light on launch");
  WindowImage(w,"home-light");
  ResearchDialog();var oldWindow=tools["research"];oldWindow.UpdateLayout();
  Press(B("Customize"));
  var d=tools["custom"];d.UpdateLayout();
  Func<string,Button> choose=label=>Elements(d).OfType<Button>().First(b=>(b.Content as string)==label||System.Windows.Automation.AutomationProperties.GetName(b)==label);
  Press(choose("深色模式"));
  WindowImage(d,"theme");
  Require(((SolidColorBrush)w.Background).Color==Colors.Black&&((SolidColorBrush)Box("Input").Foreground).Color==Colors.White,"dark preview");
  WindowImage(w,"home-dark");
  Require(((SolidColorBrush)d.Foreground).Color==Colors.White&&((SolidColorBrush)oldWindow.Background).Color==Colors.Black,"already open tools follow dark mode");
  Require(((SolidColorBrush)Elements(F<FrameworkElement>("Stages")).OfType<TextBlock>().First().Foreground).Color==Colors.White,"step letters dark mode");
  WindowImage(oldWindow,"research-changed");oldWindow.Close();
  Press(choose("取消"));
  Require(((SolidColorBrush)w.Background).Color==Colors.White,"discard preview");
  var photo=SampleWallpaper();
  SaveLook(new Look{Dark=true,Strength=40},photo);
  var saved=Local.Read<Look>(LookFile);
  var restored=LoadBackground(Convert.FromBase64String(saved.Picture));
  Require(saved.Dark&&saved.Strength==40&&restored.PixelWidth==photo.PixelWidth,"local background persisted");
  Recolor(saved,restored);WindowImage(w,"wall");
  Require(F<Border>("Wallpaper").Background is ImageBrush&&!F<FrameworkElement>("Artwork").IsVisible,"wallpaper rendered");
  var legacy=Local.Json().Deserialize<Look>("{\"Dark\":true,\"Strength\":40,\"Picture\":\"\"}");
  Require(legacy.Zoom==100&&legacy.CenterX==.5&&legacy.CenterY==.5,"old wallpaper defaults to centered cover");
  var wall=F<Border>("Wallpaper");
  Func<Rect> view=()=>((ImageBrush)wall.Background).Viewbox;
  var initial=view();
  Press(B("Customize"));d=tools["custom"];d.UpdateLayout();
  var crop=Elements(d).OfType<WallpaperCrop>().Single();
  Func<string,Slider> control=name=>Elements(d).OfType<Slider>().First(v=>System.Windows.Automation.AutomationProperties.GetName(v)==name);
  var box=crop.Selection();
  control("缩放比例").Value=200;control("图片不透明度").Value=85;
  Require(Math.Abs(crop.Selection().Width*2-box.Width)<.001&&Math.Abs(view().Width*2-initial.Width)<.001&&Math.Abs(wall.Opacity-.85)<.001,"editor and live zoom / opacity");
  crop.MoveTo(new Point(-128,-128));
  Require(view().Left==0&&view().Top==0,"drag clamps left / top");
  crop.MoveTo(new Point(crop.ActualWidth+128,crop.ActualHeight+128));
  var selected=view();
  Require(Math.Abs(selected.Right-1)<.00001&&Math.Abs(selected.Bottom-1)<.00001,"drag clamps right / bottom");
  Require(Math.Abs(selected.Width*photo.Width/(selected.Height*photo.Height)-wall.ActualWidth/wall.ActualHeight)<.00001,"workspace aspect ratio");
  var portrait=WallpaperCrop.View(new Look(),photo,new Size(400,900));
  Require(Math.Abs(portrait.Width-.25)<.00001&&portrait.Height==1&&Math.Abs(portrait.Left-.375)<.00001,"resize recomputes visible region");
  WindowImage(d,"theme-crop");WindowImage(w,"wall-crop");
  SaveScenePreview("theme-preview.png");
  using(var bitmap=new System.Drawing.Bitmap("theme-preview.png")){
   Require(Math.Abs((double)bitmap.Width/bitmap.Height-wall.ActualWidth/wall.ActualHeight)<.005,"preview aspect ratio");
   var color=bitmap.GetPixel(bitmap.Width-10,bitmap.Height-10);
   Require(Math.Abs(color.R-23)<4&&Math.Abs(color.G-44)<4&&Math.Abs(color.B-63)<4,"PNG shows selected background and opacity");
  }
  Require(Local.Read<Look>(LookFile).Zoom==100,"preview does not change saved appearance");
  Press(choose("保存"));
  saved=Local.Read<Look>(LookFile);
  var reopened=WallpaperCrop.View(saved,restored,wall.RenderSize);
  Require(saved.Zoom==200&&saved.Strength==85&&(reopened.TopLeft-selected.TopLeft).Length<.00001&&(reopened.BottomRight-selected.BottomRight).Length<.00001,"crop and zoom persisted");
  Press(B("Customize"));d=tools["custom"];d.UpdateLayout();
  Press(choose("重置取景"));
  var recentered=WallpaperCrop.View(new Look(),photo,wall.RenderSize);
  Require(control("缩放比例").Value==100&&(view().TopLeft-recentered.TopLeft).Length<.00001&&(view().BottomRight-recentered.BottomRight).Length<.00001,"reset framing "+view()+" vs "+recentered);
  Press(choose("移除图片"));Require(wall.Background==null,"remove background");
  Press(choose("取消"));Require(view()==WallpaperCrop.View(saved,photo,wall.RenderSize)&&look.Zoom==200,"cancel preserves saved framing");
  ResearchDialog();WindowImage(tools["research"],"research-dark");CloseTool("research");
  Press(B("Customize"));d=tools["custom"];d.UpdateLayout();Press(choose("恢复默认"));Press(choose("保存"));
  Require(!look.Dark&&wallpaper==null&&Local.Read<Look>(LookFile).Picture=="","reset theme");
  ResearchDialog();WindowImage(tools["research"],"research-light");CloseTool("research");
  Console.WriteLine("PASS custom, dark/light, persistence, zoom / pan / PNG preview / cancel, modeless research");
 }
}
}
#endif
