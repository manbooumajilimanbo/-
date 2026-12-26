using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Threading;
using Microsoft.Win32;
namespace Shiyan{
public class Layer {
 public string Text="",Ink="#143B32";public double X,Y,W,Size,Height;
 public bool Bold=true;
 public string Role="";
 public Layer Clone(){return (Layer)MemberwiseClone();}
}
public class Poster{
public string Theme="松林",Motif="book",Photo="",Background="";
 public List<Layer> Items=new List<Layer>();
 public Poster Clone(){
  var p=(Poster)MemberwiseClone();
  p.Items=Items.Select(l=>l.Clone()).ToList();
  return p;
 }
}
static class Posters{
 public static readonly string[] Themes={"松林","柿子","靛蓝","黑金","樱桃","纸笺"};
 public static readonly string[] Motifs={"book","city","leaf","chart","sun","planet","classic","plain"};
 public static string[] Colors(string name){
  switch(name){
   case "纸笺":return new[]{"#FAFAF3","#0F3731","#05574A","#FFBF5E","#DEF1E5"};
   case "柿子":return new[]{"#FFF2DA","#472B25","#E84B29","#FFCC63","#FFE0B1"};
   case "靛蓝":return new[]{"#DDE8FF","#172657","#3448C7","#FEAA59","#FAF7F0"};
   case "黑金":return new[]{"#172527","#F8E9C7","#FFCA56","#F68650","#365255"};
   case "樱桃":return new[]{"#FFE4EA","#611D42","#CF355C","#FDAC72","#FFF6E7"};
   default:return new[]{"#EBF3DC","#0D3B31","#048264","#FBB849","#C2E6C3"};
  }
 }
 public static Brush C(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 public static bool Has(Job j){
  return j.Cards.Count>0||HasRedCards(j)||j.Designs.Count>0&&!(j.Research&&j.ArtCount==0);
 }
 static bool HasRedCards(Job j){
  return j.Medium=="小红书图文"&&j.Post!=null&&j.Post.Cards.Count>0;
 }
 public static List<Poster> For(Job j){
  if(!Has(j))return new List<Poster>();
  return j.Designs.Count>0?j.Designs:Make(j);
 }
 public static string CopyText(Job j){
  return string.Join("\n\n",For(j).Select((p,i)=>"第 "+(i+1)+" 页\n"+string.Join("\n",p.Items.Select(l=>l.Text))));
 }
 static Poster Classic(Job j,string[] item,int i){
  var p=new Poster{Theme="纸笺",Motif="classic"};
  var z=Colors(p.Theme);
  var label=string.IsNullOrWhiteSpace(j.MapTitle)?"对话摘记":j.MapTitle;
  p.Items.Add(new Layer{Role="标签",Text=label,X=32,Y=31,W=Math.Max(98,Math.Min(362,32+label.Length*16)),Height=36,Size=16,Ink="#FFFFFF",Bold=false});
  p.Items.Add(new Layer{Role="页码",Text=(i+1).ToString("00")+"   /   "+j.Cards.Count.ToString("00"),X=399,Y=32,W=119,Height=36,Size=18,Ink=z[2]});
  p.Items.Add(new Layer{Role="标题",Text=item[0],X=31,Y=108,W=477,Height=158,Size=46,Ink=z[1]});
  p.Items.Add(new Layer{Role="正文",Text=item[1],X=34,Y=302,W=472,Height=331,Size=27,Ink=z[2],Bold=false});
  return p;
 }
 public static List<Poster> Make(Job j){
  var result=new List<Poster>();int i=0;
  bool red=HasRedCards(j)&&j.Cards.Count==0;
  var items=red?j.Post.Cards.Select(card=>new[]{card.Title,string.Join("\n",card.Lines),"plain"}).ToList():j.Cards;
  string theme=red?(j.RedTheme=="蓝白简报"?"靛蓝":j.RedTheme=="青绿手帐"?"松林":"樱桃"):j.Style;
  foreach(var item in items){
   if(item.Length==2){result.Add(Classic(j,item,i++));continue;}
   var p=new Poster{Theme=theme,Motif=item.Length>2&&Motifs.Contains(item[2])?item[2]:Motifs[i%6]};
   var colors=Colors(theme);
   p.Items.Add(new Layer{Text=Local.Cut(j.MapTitle==""?j.Title:j.MapTitle,19),X=36,Y=29,W=364,Height=34,Size=16,Ink=colors[2]});
   p.Items.Add(new Layer{Text=(i+1).ToString("00")+" / "+items.Count.ToString("00"),X=421,Y=29,W=101,Height=34,Size=17,Ink=colors[1]});
   p.Items.Add(new Layer{Text=Local.Cut(item[0],26),X=33,Y=90,W=476,Height=175,Size=59,Ink=colors[1]});
   p.Items.Add(new Layer{Text=Local.Cut(item[1],red?190:150),X=38,Y=278,W=465,Height=red?300:157,Size=25,Bold=false,Ink=colors[1]});
   result.Add(p);i++;
  }

  return result;
 }
 static void At(Canvas board,UIElement element,double x,double y){
  Canvas.SetLeft(element,x);Canvas.SetTop(element,y);board.Children.Add(element);
 }
 static void Draw(Canvas board,string motif,string[] z){
  var a=z[1];var b=z[2];var c=z[3];var d=z[4];var e=z[0];
  if(motif=="plain")return;
  if(motif=="classic"){
   At(board,new Rectangle{Width=540,Height=60,Fill=C(d)},0,660);
   At(board,new Rectangle{Width=170,Height=60,Fill=C(b)},370,660);
   for(int r=22;r<132;r+=18)At(board,new Ellipse{Width=r*2,Height=r*2,Stroke=C(e),StrokeThickness=2.5},510-r,744-r);
   At(board,new Ellipse{Width=40,Height=40,Fill=C(c)},350,645);
   for(int k=0;k<4;k++)At(board,new Rectangle{Width=11,Height=6,RadiusX=3,RadiusY=3,Fill=C(k==0?b:"#9FC7B4")},39+18*k,687);
   return;
  }
  Action<string,string> path=(s,col)=>board.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(s),Fill=C(col)});
  Action<double,double,double,string> dot=(x,y,r,col)=>At(board,new Ellipse{Width=r*2,Height=r*2,Fill=C(col)},x-r,y-r);
  path("M36 76H505V77.3H36Z",a);path("M36 73H114V80H36Z",b);
  path("M0 530Q180 432 540 504V720H0Z",d);
  dot(428,517,64,c);
  path("M38 522L45 543L66 550L45 557L38 578L31 557L10 550L31 543Z",b);
  if(motif=="planet"){
   dot(261,591,117,a);dot(276,581,103,b);dot(234,538,29,c);dot(339,581,15,d);
   path("M51 681Q-6 597 249 513Q46 600 75 647Q182 712 478 514Q539 471 379 492Q566 445 505 522Q271 724 51 681Z",c);
   dot(110,468,8,a);dot(432,658,12,b);
  }else if(motif=="sun"){
   dot(278,547,98,c);path("M0 634L126 473L260 636L351 545L540 693V720H0Z",b);
   path("M44 683L306 547L430 636L540 578V720H0Z",a);
   path("M92 516L126 473L177 535L124 510L102 534Z",e);
   path("M97 720Q209 631 329 634Q237 661 207 720Z",c);
  }else if(motif=="chart"){
   path("M85 720V633H157V720ZM182 720V588H254V720ZM279 720V554H351V720ZM376 720V489H448V720Z",b);
   path("M85 633L105 616H177L157 633ZM182 588L202 571H274L254 588ZM279 554L299 537H371L351 554ZM376 489L396 472H468L448 489Z",c);
   path("M157 633L177 616V720H157ZM254 588L274 571V720H254ZM351 554L371 537V720H351ZM448 489L468 472V720H448Z",a);
   path("M72 580L176 511L222 529L333 445L329 479L316 475L320 464L225 545L178 527L78 593Z",a);
  }else if(motif=="city"){
   path("M0 720V611H92V541H168V637H195V495L285 463V623H309V564H390V623H468V537H540V720Z",b);
   path("M32 720V660L157 609V720ZM259 720V580L360 616V720ZM390 720V653L540 599V720Z",a);
   for(int i=0;i<4;i++)for(int k=0;k<3;k++)At(board,new Rectangle{Width=10,Height=13,Fill=C(i==1?c:e)},210+k*21,508+i*23);
   for(int i=0;i<3;i++)At(board,new Rectangle{Width=11,Height=23,Fill=C(c)},80+i*23,668);
  }else if(motif=="leaf"){
   path("M240 663Q43 649 91 477Q227 503 240 663M269 625Q221 443 378 448Q394 549 269 625Z",b);
   path("M276 662Q346 526 475 587Q428 706 276 662Z",a);
   path("M235 709Q223 599 132 522Q213 604 250 676Q245 613 351 472Q242 627 262 683Q319 638 435 610Q298 649 265 700V720H235Z",c);
  }else{
   path("M59 522L223 501L268 551L344 497L480 479L495 646L309 696L257 701L68 658Z",a);
   path("M56 497Q175 471 268 541L263 687Q184 624 80 638Z",e);
   path("M268 541Q341 466 467 463L478 618Q363 620 263 687Z","#FFFDF6");
   path("M265 543L269 538L266 683L261 686Z",a);
   path("M352 488L383 476L390 561L372 549L360 566Z",c);
   for(int i=0;i<4;i++){
    int y=534+i*21;path("M107 "+y+"Q164 "+(y-7)+" 222 "+(y+23)+"V"+(y+29)+"Q166 "+(y+1)+" 108 "+(y+6)+"Z",b);
   }
   path("M310 598Q375 561 439 566V571Q378 568 310 605ZM310 620Q375 583 439 588V593Q378 590 310 627Z",b);
  }
 }
 static BitmapImage Bitmap(byte[] data){
  var img=new BitmapImage();
  using(var stream=new MemoryStream(data)){img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=stream;img.EndInit();img.Freeze();}
  return img;
 }
 public static Border Box(Layer l,bool selected){
  bool tag=l.Role=="标签";
  var txt=new TextBlock{Text=l.Text,FontFamily=new FontFamily("Microsoft YaHei UI"),Foreground=C(l.Ink),FontSize=l.Size,FontWeight=l.Bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Width=l.W-10};
  if(l.Role=="标题"&&!l.Text.Contains("\n")){
   // Prefer a natural break when both clauses fit the title frame.
   int split=l.Text.IndexOfAny(new[]{'，','：','？','！','、',',',':'})+1;
   if(split>1&&split<l.Text.Length-1){
    var metrics=new FormattedText(l.Text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
     new Typeface(txt.FontFamily,txt.FontStyle,txt.FontWeight,txt.FontStretch),l.Size,txt.Foreground,1.0);
    if(metrics.Width>txt.Width){
     var copy=l.Text.Insert(split,"\n");
     var splitMetrics=new FormattedText(copy,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
      new Typeface(txt.FontFamily,txt.FontStyle,txt.FontWeight,txt.FontStretch),l.Size,txt.Foreground,1.0);
     if(splitMetrics.Width<=txt.Width)txt.Text=copy;
    }
   }
  }
  if(tag){txt.TextAlignment=TextAlignment.Center;txt.VerticalAlignment=VerticalAlignment.Center;txt.Width=Math.Max(12,l.W-20);}
  if(l.Role=="正文"||l.Role=="标题"){
   txt.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
   txt.LineHeight=txt.FontSize*(l.Role=="正文"?1.59:1.32);
  }
  txt.Measure(new Size(txt.Width,double.PositiveInfinity));
  while(txt.DesiredSize.Height>l.Height-8&&txt.FontSize>10){txt.FontSize--;if(!double.IsNaN(txt.LineHeight))txt.LineHeight=txt.FontSize*(l.Role=="正文"?1.59:1.32);txt.Measure(new Size(txt.Width,double.PositiveInfinity));}
  var box=new Border{Child=txt,Width=l.W,Height=Math.Min(l.Height,Math.Max(25,txt.DesiredSize.Height+8)),Background=Brushes.Transparent,Padding=new Thickness(3,2,3,2),BorderBrush=selected?C("#2082FA"):Brushes.Transparent,BorderThickness=new Thickness(2),ClipToBounds=true};
  if(tag){box.CornerRadius=new CornerRadius(18);box.Height=l.Height;box.Background=C("#05574A");}
  return box;
 }
 public static void DrawBoard(Canvas board,Poster p,int selected,Action<Border,int> bind){
  board.Children.Clear();var z=Colors(p.Theme);if(!String.IsNullOrWhiteSpace(p.Background))z[0]=p.Background;
  board.Background=C(z[0]);Draw(board,p.Motif,z);
  if(p.Photo!=""){
   At(board,new Image{Source=Bitmap(Convert.FromBase64String(p.Photo)),Stretch=Stretch.UniformToFill,Width=540,Height=720,ClipToBounds=true},0,0);
   var paper=String.IsNullOrWhiteSpace(p.Background)?Colors(p.Theme)[0]:p.Background;
   At(board,new Rectangle{Width=540,Height=720,Fill=new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#F5"+paper.Substring(1)),(Color)ColorConverter.ConvertFromString("#18"+paper.Substring(1)),90)},0,0);
  }
  for(int i=0;i<p.Items.Count;i++){
   var l=p.Items[i];var box=Box(l,selected==i);
   if(l.Role=="标题"&&p.Motif=="classic"&&p.Photo==""){
    var bar=new Canvas{IsHitTestVisible=false};
    At(bar,new Rectangle{Width=84,Height=7,RadiusX=4,RadiusY=4,Fill=C(z[3])},0,0);
    At(bar,new Rectangle{Width=18,Height=7,RadiusX=4,RadiusY=4,Fill=C(z[2])},92,0);
    At(board,bar,l.X+5,l.Y+box.Height+10);box.Tag=bar;
   }
   At(board,box,l.X,l.Y);if(bind!=null)bind(box,i);
  }
 }
 public static byte[] Render(Poster p){
  if(Thread.CurrentThread.GetApartmentState()!=ApartmentState.STA){
   byte[] data=null;Exception error=null;
   var thread=new Thread(()=>{try{data=Render(p);}catch(Exception ex){error=ex;}});
   thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(error!=null)throw error;return data;
  }
  var board=new Canvas{Width=540,Height=720,ClipToBounds=true};
  DrawBoard(board,p,-1,null);
  board.Measure(new Size(540,720));board.Arrange(new Rect(0,0,540,720));board.UpdateLayout();
  var target=new RenderTargetBitmap(1080,1440,192,192,PixelFormats.Pbgra32);target.Render(board);
  var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(target));using(var stream=new MemoryStream()){enc.Save(stream);return stream.ToArray();}
 }
}
}
