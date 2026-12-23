using System;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Net;
using System.Text;
namespace Shiyan {
partial class Studio{
 class Fake:HttpMessageHandler{
 public int Chats;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m,CancellationToken ct){
 if(m.RequestUri.Host!="api.deepseek.com")throw new Exception("host");
 string json;
 if(m.RequestUri.AbsolutePath.Contains("tools/search"))json=Local.Json().Serialize(new{results=new[]{new{title="测试",url="https://example.org",summary="测试新闻"}}});
 else if(m.RequestUri.AbsolutePath.Contains("tools/asr")){
 if(!(m.Content is MultipartFormDataContent))throw new Exception("asr");json="{\"text\":\"用户录音。\"}";}
 else{
 string payload=await m.Content.ReadAsStringAsync();
 if(Chats>=2&&payload.Contains("仅供原始文稿"))throw new Exception("raw data leak");
 string[] values={"仅供原始文稿 会议通过花艺展览。","已决定办展","## 总结\n已决定办展","|项目|说明|\n|---|---|\n|主题|花艺|","{\"title\":\"花艺\",\"nodes\":[{\"name\":\"任务\",\"detail\":\"办展\"}],\"cards\":[{\"title\":\"展览\",\"body\":\"花艺展\"}]}"};var t=values[Chats++];
 json=Local.Json().Serialize(new{choices=new[]{new{finish_reason="stop",message=new{content=t}}}});
 }
 return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json,Encoding.UTF8,"application/json")};
 }}
 void Snap(string name){
 var content=(FrameworkElement)w.Content;
 int width=1160,height=745;
 content.Measure(new Size(width,height));content.Arrange(new Rect(0,0,width,height));content.UpdateLayout();
 var img=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);img.Render(content);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using(var f=File.Create(name+".png"))enc.Save(f);
 }
 static IEnumerable<DependencyObject> Elements(DependencyObject parent){for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){var child=VisualTreeHelper.GetChild(parent,i);yield return child;foreach(var el in Elements(child))yield return el;}}
 static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
 static void Press(Button b){b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
 void CardProof(){
  var sample=Example();sample.Nodes.Clear();sample.Title="校园读书会：春日 / 分享？";
  sample.Cards[0][0]="带一本书，赴一场春日之约";
  sample.Cards[0][1]="周六下午三点，带一本最近喜欢的书。给自己三分钟，讲讲你为什么把它带来。可以从一句读过很多次的话开始，也可以说说当时为什么买它。活动限 24 人，图书馆场地还在确认，周四公布确切地点。";
  sample.Cards.Add(new[]{"第三页","内容","sun"});
  Local.Write(Local.Place(sample),sample);View(sample,false);
  ChoosePage("图文卡");w.UpdateLayout();Snap("cards");
  var area=F<Grid>("CardArea");
  Require(area.IsVisible&&w.OwnedWindows.Count==0,"inline page without map");
  Func<string,Button> button=label=>Elements(area).OfType<Button>().First(b=>(b.Content as string)==label);
  var inputs=Elements(area).OfType<TextBox>().ToList();
  var edit=inputs.First(t=>t.Text==sample.Cards[0][0]);
  var canvas=Elements(area).OfType<Canvas>().First(c=>c.Width==540);
  var labelBox=canvas.Children.OfType<Border>().ElementAt(2);
  edit.Text="书页里的春天";
  Require(sample.Designs[0].Items[2].Text==edit.Text,"inline text");
  MoveLayer(sample.Designs[0].Items[2],labelBox,56,123);
  Press(Elements(area).OfType<Button>().First(b=>(string)b.Tag=="#DDE8FF"));
  Require(sample.Designs[0].Background=="#DDE8FF","palette");
  var hex=inputs.First(t=>t.Text=="#DDE8FF");hex.Text="#fedcba";Press(button("应用"));
  Require(sample.Designs[0].Background=="#FEDCBA","hex");
  Press(button("撤销"));Require(sample.Designs[0].Background=="#DDE8FF","undo");
  Press(button("重做"));Require(sample.Designs[0].Background=="#FEDCBA","redo");
  Press(button("›"));Require(sample.Designs[1].Background=="","independent");
  Press(button("＋ 文字"));Require(sample.Designs[1].Items.Count==5,"add text");
  Press(button("删除文字"));Require(sample.Designs[1].Items.Count==4,"delete");
  Press(button("‹"));Snap("edited");
  ChoosePage("总结");
  var restored=Local.Read<Job>(Local.Place(sample));
  var title=restored.Designs[0].Items[2];
  Require(title.Text=="书页里的春天"&&title.X==56&&title.Y==123&&restored.Designs[0].Background=="#FEDCBA","persistence");
  View(restored,false);Press(B("Design"));Require(area.IsVisible&&selected.Contains(title.Text),"reopen");
  var export=Task.Run(()=>Flow.ExportFiles(restored,null)).GetAwaiter().GetResult();
  Require(File.Exists(export.ZipPath)&&export.Warning=="","zip");
  var png=Path.Combine(export.DirectoryPath,"图文卡-01.png");
  Require(File.ReadAllText(Path.Combine(export.DirectoryPath,"图文卡文案.txt")).Contains(title.Text),"copy");
  using(var a=System.IO.Compression.ZipFile.OpenRead(export.ZipPath)){
   Require(a.Entries.Count==Directory.GetFiles(export.DirectoryPath).Length,"zip entries");
   foreach(var entry in a.Entries)using(var s=entry.Open())using(var bytes=new MemoryStream()){
    s.CopyTo(bytes);Require(File.ReadAllBytes(Path.Combine(export.DirectoryPath,entry.FullName)).SequenceEqual(bytes.ToArray()),"zip file mismatch");
   }
  }
  using(var img=new System.Drawing.Bitmap(png)){
   Require(img.Width==1080&&img.Height==1440&&img.GetPixel(2,2).ToArgb()==System.Drawing.Color.FromArgb(254,220,186).ToArgb(),"render");
  }
  // Exercise the same button and UI continuation used by the desktop build.
  var previous=System.Threading.SynchronizationContext.Current;
  System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(w.Dispatcher));
  Press(B("Export"));
  Require(exporting&&!B("Export").IsEnabled&&F<Border>("ExportBar").IsVisible,"export pending");
  var frame=new System.Windows.Threading.DispatcherFrame();
  var wait=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
  var timeout=DateTime.UtcNow.AddSeconds(25);
  wait.Tick+=(s,e)=>{if(!exporting||DateTime.UtcNow>timeout)frame.Continue=false;};
  wait.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);wait.Stop();
  System.Threading.SynchronizationContext.SetSynchronizationContext(previous);
  Require(!exporting&&B("Export").IsEnabled&&Directory.Exists(resultFolder)&&File.Exists(resultZip)&&resultFolder!=export.DirectoryPath,"export button");
  Require(T("ExportState").Text.Contains("已保存")&&File.Exists(Path.Combine(resultFolder,"图文卡-01.png")),"success state");
  Snap("exported");
  Require(Box("ExportPath").Text==resultFolder&&B("OpenResult").IsVisible&&B("LocateZip").IsVisible,"export path");
  Press(B("DismissExport"));
  var noCards=Example();noCards.Cards.Clear();noCards.Mode="资料";noCards.ArtCount=0;
  Require(!Posters.Has(noCards)&&Posters.For(noCards).Count==0,"cards disabled");
  Console.WriteLine("PASS inline / autosave / edit / undo / reopen / PNG / ZIP / export banner");
 }
 public int Proof(){
 Directory.CreateDirectory(Local.Root);
 F<StackPanel>("Hist").Children.Clear();
 Snap("screen");
 w.Opacity=0;w.ShowActivated=false;w.ShowInTaskbar=false;w.Show();
 Action<Action,string> dialog=(open,tag)=>{
 w.Dispatcher.BeginInvoke(new Action(delegate{
 var d=w.OwnedWindows.Cast<Window>().FirstOrDefault();
 if(d==null)throw new Exception("dialog");
 d.UpdateLayout(); Console.WriteLine(tag+" "+d.ActualWidth+"x"+d.ActualHeight);
 foreach(var c in Elements(d).OfType<Button>())if(c.Content as string=="取消"){c.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;}
 d.Close();
 }),System.Windows.Threading.DispatcherPriority.ApplicationIdle);
 open();
 };
 dialog(Config,"settings");dialog(Options,"medium");dialog(Expand,"fulltext");
 CardProof();View(Example(),true);Snap("report");
 var temp=Flow.Export(current);
 if(Directory.GetFiles(temp,"*.png").Length<4)throw new Exception("pictures");
 var sample=Path.Combine(Local.Root,"sample.wav");
 using(var file=File.Create(sample)){file.SetLength(32044);SpeechFormat.Header(file);}
 var test=new Job{Original="仅供原始文稿",Paths=new List<string>{sample},Search=true,Query="花艺"};
 var fake=new Fake();using(var api=new Deep(new Prefs{Key="test"},CancellationToken.None,fake)){
 Task.Run(()=>Flow.Run(test,api,(i,s)=>Console.WriteLine(i),CancellationToken.None)).GetAwaiter().GetResult();
 if(fake.Chats!=5||!test.Raw.Contains("用户录音")||!test.News.Contains("example.org")||!Local.Read<Job>(Local.Place(test)).Done)throw new Exception("integration");
 }
 View(test,false);Page(test,"结构图",test.Summary);Snap("map");Page(test,"表格",test.Tables);Snap("table");
 w.Close();Console.WriteLine("PASS");return 0;
 }
}
}
