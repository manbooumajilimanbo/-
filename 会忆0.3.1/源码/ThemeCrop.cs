using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Shiyan {

// The main window and the crop editor share this view of the source image.
// Coordinates are fractions of the decoded image, independent of monitor DPI.
internal sealed class WallpaperCrop : FrameworkElement {
 internal const int MaxZoom=400;
 readonly Action changed;
 readonly FrameworkElement workspace;
 Look edit;
 BitmapSource photo;
 Point grab;
 static readonly Brush Shade=new SolidColorBrush(Color.FromArgb(150,0,0,0));
 static readonly Pen Outline=new Pen(Brushes.Black,3),Frame=new Pen(Brushes.White,1.5);

 internal WallpaperCrop(FrameworkElement target,Action onChange){
  workspace=target;changed=onChange;
  Focusable=true;Cursor=Cursors.SizeAll;ClipToBounds=true;
  RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
  System.Windows.Automation.AutomationProperties.SetName(this,"背景图显示范围，方向键微调位置");
 }
 internal void SetPicture(Look style,BitmapSource image){
  edit=style;photo=image;InvalidateVisual();
 }
 internal static Rect View(Look style,BitmapSource image,Size target){
  double ratio=target.Width>0&&target.Height>0?target.Width/target.Height:1;
  double relative=ratio*image.Height/image.Width;
  double span=100.0/Math.Max(100,Math.Min(MaxZoom,style.Zoom));
  double width=span*Math.Min(1,relative),height=span*Math.Min(1,1/relative);
  return new Rect(Math.Max(0,Math.Min(1-width,style.CenterX-width/2)),
                  Math.Max(0,Math.Min(1-height,style.CenterY-height/2)),width,height);
 }
 Rect SourceBounds(){
  double scale=Math.Min(RenderSize.Width/photo.Width,RenderSize.Height/photo.Height);
  double width=photo.Width*scale,height=photo.Height*scale;
  return new Rect((RenderSize.Width-width)/2,(RenderSize.Height-height)/2,width,height);
 }
 internal Rect Selection(){
  var bounds=SourceBounds();
  var area=View(edit,photo,workspace.RenderSize);
  return new Rect(bounds.Left+area.Left*bounds.Width,bounds.Top+area.Top*bounds.Height,
                  area.Width*bounds.Width,area.Height*bounds.Height);
 }
 protected override void OnRender(DrawingContext dc){
  if(photo==null||RenderSize.Width<=0||RenderSize.Height<=0)return;
  var bounds=SourceBounds();
  var area=Selection();
  dc.DrawImage(photo,bounds);
  dc.DrawGeometry(Shade,null,new CombinedGeometry(GeometryCombineMode.Exclude,
                   new RectangleGeometry(bounds),new RectangleGeometry(area)));
  dc.DrawRectangle(null,Outline,area);
  dc.DrawRectangle(null,Frame,area);
 }
 internal void MoveTo(Point center){
  var bounds=SourceBounds();if(bounds.Width<=0||bounds.Height<=0)return;
  var area=View(edit,photo,workspace.RenderSize);
  edit.CenterX=Math.Max(area.Width/2,Math.Min(1-area.Width/2,(center.X-bounds.Left)/bounds.Width));
  edit.CenterY=Math.Max(area.Height/2,Math.Min(1-area.Height/2,(center.Y-bounds.Top)/bounds.Height));
  InvalidateVisual();changed();
 }
 protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
  if(photo==null)return;
  var mouse=e.GetPosition(this);
  if(!SourceBounds().Contains(mouse))return;
  Focus();
  var area=Selection();
  grab=area.Contains(mouse)?new Point((mouse.X-area.X)/area.Width,(mouse.Y-area.Y)/area.Height):new Point(.5,.5);
  if(CaptureMouse()&&!area.Contains(mouse))MoveTo(mouse);
  e.Handled=true;
 }
 protected override void OnMouseMove(MouseEventArgs e){
  if(!IsMouseCaptured||photo==null)return;
  if(e.LeftButton!=MouseButtonState.Pressed){ReleaseMouseCapture();return;}
  var area=Selection();
  MoveTo(e.GetPosition(this)+new Vector((.5-grab.X)*area.Width,(.5-grab.Y)*area.Height));
  e.Handled=true;
 }
 protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
  if(IsMouseCaptured){ReleaseMouseCapture();e.Handled=true;}
 }
 protected override void OnKeyDown(KeyEventArgs e){
  if(photo==null)return;
  int dx=0,dy=0;
  switch(e.Key){
   case Key.Left:dx=-1;break;
   case Key.Right:dx=1;break;
   case Key.Up:dy=-1;break;
   case Key.Down:dy=1;break;
   default:base.OnKeyDown(e);return;
  }
  var area=Selection();
  int step=(Keyboard.Modifiers&ModifierKeys.Shift)==0?1:10;
  MoveTo(new Point(area.Left+area.Width/2+dx*step,area.Top+area.Height/2+dy*step));
  e.Handled=true;
 }
}
}
