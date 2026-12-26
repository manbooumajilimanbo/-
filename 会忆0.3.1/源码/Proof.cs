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
 public int Chats,MalformedNotes;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m,CancellationToken ct){
 if(m.RequestUri.Host!="api.deepseek.com")throw new Exception("host");
 string json;
 if(m.RequestUri.AbsolutePath.EndsWith("/tools/tts",StringComparison.Ordinal)){
 var payload=await m.Content.ReadAsStringAsync();
 if(!payload.Contains("pcm")||!payload.Contains("测试配音"))throw new Exception("tts request");
 var content=new ByteArrayContent(new byte[24000]);content.Headers.ContentType=new System.Net.Http.Headers.MediaTypeHeaderValue("audio/pcm");
 return new HttpResponseMessage(HttpStatusCode.OK){Content=content};
 }
 if(m.RequestUri.AbsolutePath.Contains("tools/search"))json=Local.Json().Serialize(new{results=new[]{new{title="测试",url="https://example.org",summary="测试新闻"}}});
 else if(m.RequestUri.AbsolutePath.Contains("tools/asr")){
 if(!(m.Content is MultipartFormDataContent))throw new Exception("asr");json="{\"text\":\"用户录音。\"}";}
 else{
 string payload=await m.Content.ReadAsStringAsync();
 if(Chats>=2&&(payload.Contains("仅供原始文稿")||payload.Contains("小林")))throw new Exception("raw data leak");
 string[] values={
 "仅供原始文稿 会议通过花艺展览。",
 "{\"points\":[{\"topic\":\"展览\",\"kind\":\"决议\",\"text\":\"举办花艺展览。\",\"evidence\":\"[00:05] 会议通过花艺展览。\",\"time\":\"00:05\"},"+
 "{\"topic\":\"展览\",\"kind\":\"任务\",\"text\":\"小林发布报名表。\",\"evidence\":\"小林：我周三前发报名表。\",\"people\":[\"小林\"],\"owner\":\"小琳\",\"time\":\"00:10\",\"deadline\":\"周三前\"},"+
 "{\"topic\":\"展览\",\"kind\":\"建议\",\"text\":\"可以做海报。\",\"evidence\":\"可以做海报。\"}]}",
 "{\"title\":\"花艺展览筹备会\",\"overview\":\"讨论花艺展览。\",\"topics\":[{\"title\":\"活动安排\",\"sections\":[{\"title\":\"准备工作\",\"summary\":\"可以考虑制作海报。\",\"ids\":[3,2,1]}]}],\"decisions\":[1,3],\"actions\":[2,3],\"superseded\":[],\"chapters\":[{\"title\":\"报名安排\",\"summary\":\"小林周三前发布报名表。\",\"ids\":[2]},{\"title\":\"确定展览\",\"summary\":\"会议通过花艺展览。\",\"ids\":[1]}]}",
 "{\"title\":\"花艺\",\"nodes\":[{\"name\":\"任务\",\"detail\":\"办展\"}],\"cards\":[{\"title\":\"展览\",\"body\":\"花艺展\"}]}"};
 string t;
 if(Chats==2&&MalformedNotes>0){
  t=--MalformedNotes==1?"{}":"{\"topics\":{}}";
  if(MalformedNotes==0)Chats++;
 }else t=values[Chats++];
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
 string testExportPath;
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
  var png=Path.Combine(export.DirectoryPath,"图片","图文卡-01.png");
  Require(ExportXml(export.DirectoryPath).Contains(title.Text),"copy");
  using(var a=System.IO.Compression.ZipFile.OpenRead(export.ZipPath)){
   Require(a.Entries.Count==Directory.GetFiles(export.DirectoryPath,"*",SearchOption.AllDirectories).Length,"zip entries");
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
  testExportPath=Path.Combine(Local.Root,"手动选择的归档.zip");
  Press(B("Export"));
  Require(exporting&&!B("Export").IsEnabled&&F<Border>("ExportBar").IsVisible,"export pending");
  var frame=new System.Windows.Threading.DispatcherFrame();
  var wait=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
  var timeout=DateTime.UtcNow.AddSeconds(25);
  wait.Tick+=(s,e)=>{if(!exporting||DateTime.UtcNow>timeout)frame.Continue=false;};
  wait.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);wait.Stop();
  System.Threading.SynchronizationContext.SetSynchronizationContext(previous);
  Require(!exporting&&B("Export").IsEnabled&&Directory.Exists(resultFolder)&&File.Exists(resultZip)&&resultFolder!=export.DirectoryPath,"export button");
  Require(T("ExportState").Text.Contains("已保存")&&File.Exists(Path.Combine(resultFolder,"图片","图文卡-01.png")),"success state");
  Snap("exported");
  Require(Box("ExportPath").Text==testExportPath&&resultZip==testExportPath&&B("OpenResult").IsVisible&&B("LocateZip").IsVisible,"export path");
  testExportPath=null;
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
 open();
 var d=w.OwnedWindows.Cast<Window>().FirstOrDefault();
 if(d==null||!d.ShowInTaskbar||!w.IsEnabled)throw new Exception("independent tool window");
 d.UpdateLayout(); Console.WriteLine(tag+" "+d.ActualWidth+"x"+d.ActualHeight);
 d.Close();
 };
 ThemeProof();DiscoverProof();PublicPageProof();LinksProof();ExportProof();
 dialog(Config,"settings");dialog(Options,"medium");dialog(Expand,"fulltext");
 CardProof();
 var researchTabs=Example();
 researchTabs.Mode="资料";
 researchTabs.Tables="| 项目 | 证据 |";
 researchTabs.Article="# 测试成稿";
 researchTabs.News="公开来源";
 View(researchTabs,true);
 Require(F<WrapPanel>("Tabs").Children.OfType<Button>().Select(b=>(string)b.Content)
  .SequenceEqual(new[]{"文章","总结","热点","结构图","图文卡","Markdown 编辑","原文","带回编辑"}),"completed online research tabs");
 Require(!B("Design").IsVisible&&B("Publish").IsVisible,"completed online research shortcuts");
 ChoosePage("图文卡");
 Require(F<Grid>("CardArea").IsVisible,"research card editor opens");
 researchTabs.Designs=Posters.For(researchTabs);
 researchTabs.Designs[0].Items[2].Text="编辑后成品";
 var cardAssets=new Dictionary<string,byte[]>();
 string markdown=Markdown.InitialText(researchTabs,(name,bytes)=>cardAssets.Add(name,bytes));
 string firstCard=Flow.CardFileName(0);
 Require(markdown.Contains("]("+firstCard+")")&&cardAssets[firstCard].SequenceEqual(Posters.Render(researchTabs.Designs[0])),
  "Markdown uses edited poster pixels");
 string positioned=Markdown.WithCardImages("![]("+firstCard+")\n\n正文",researchTabs.Designs.Count);
 Require(positioned.IndexOf(firstCard,StringComparison.Ordinal)==positioned.LastIndexOf(firstCard,StringComparison.Ordinal),"Markdown does not duplicate positioned cards");
 var researchExport=Flow.Export(researchTabs);
 Require(ExportHasImage(researchExport,firstCard)&&
  File.ReadAllBytes(Path.Combine(researchExport,"图片",firstCard)).SequenceEqual(cardAssets[firstCard]),"Markdown and PNG export agree");
 researchTabs.Done=false;
 View(researchTabs,true);
 Require(F<WrapPanel>("Tabs").Children.OfType<Button>().Any(b=>(string)b.Content=="继续"),"unfinished research can resume");
 researchTabs.Done=true;researchTabs.Mode="平台文章";
 View(researchTabs,true);
 Require(F<WrapPanel>("Tabs").Children.OfType<Button>().Any(b=>(string)b.Content=="文章"),"platform article retains its result tabs");
 View(Example(),true);Snap("report");
 var picker=TopicPicker(current);
 if(picker.Items.Count!=current.Notes.Topics.Count||
   !picker.Items.Cast<string>().SequenceEqual(current.Notes.Topics.Select(topic=>topic.Title))||
   (string)picker.SelectedItem!=current.Notes.Topics[0].Title)
  throw new Exception("visible meeting topic choices");
 if(F<WrapPanel>("Tabs").Children.OfType<Button>().Any(button=>(string)button.Content=="文稿")||
   !F<WrapPanel>("Tabs").Children.OfType<Button>().Any(button=>(string)button.Content=="原文"))
  throw new Exception("transcript results tabs");
 var temp=Flow.Export(current);
 if(Directory.GetFiles(temp,"*.png",SearchOption.AllDirectories).Length<4)throw new Exception("pictures");
 var sample=Path.Combine(Local.Root,"sample.wav");
 using(var file=File.Create(sample)){file.SetLength(32044);SpeechFormat.Header(file);}
 var test=new Job{Original="仅供原始文稿 [00:05] 会议通过花艺展览。小林：我周三前发报名表。可以做海报。",Paths=new List<string>{sample},Search=true,Query="花艺"};
 var fake=new Fake();using(var api=new Deep(new Prefs{Key="test"},CancellationToken.None,fake)){
 Task.Run(()=>Flow.Run(test,api,(i,s)=>Console.WriteLine(i),CancellationToken.None)).GetAwaiter().GetResult();
 if(api.Speak("测试配音").GetAwaiter().GetResult().Length!=24000)throw new Exception("tts audio");
 var script=Video.Parse("{\"title\":\"展览安排\",\"scenes\":["+
 "{\"title\":\"开头\",\"visual\":\"展览\",\"captions\":[\"本次讨论花艺展览。\"]},"+
 "{\"title\":\"安排\",\"visual\":\"报名\",\"captions\":[\"周三前发布报名表。\"]},"+
 "{\"title\":\"结尾\",\"visual\":\"准备\",\"captions\":[\"继续准备展览。\"]}]}",value=>value??"");
 if(!script.Preview().Contains("周三前")||Video.Duration(Video.FramesFor(24000))!="0.64")throw new Exception("video timing");
 var saved=Local.Read<Job>(Local.Place(test));
 if(fake.Chats!=4||!test.Raw.Contains("用户录音")||!test.News.Contains("example.org")||!saved.Done)throw new Exception("integration");
 if(saved.Title!="花艺展览筹备会"||!saved.SummaryDocument().StartsWith("# 花艺展览筹备会\n")||
 saved.Notes.Decisions.Count!=1||saved.Notes.Actions.Count!=1||
 !saved.Summary.Contains("期限：周三前")||saved.Summary.Contains("小琳")||saved.Summary.Contains("小林")||
 !saved.Summary.Contains("## 智能摘要")||saved.Summary.IndexOf("00:05　确定展览",StringComparison.Ordinal)<0||
 saved.Summary.IndexOf("00:05　确定展览",StringComparison.Ordinal)>saved.Summary.IndexOf("### 报名安排",StringComparison.Ordinal)||
 saved.Summary.Contains("00:10")||!saved.Summary.Contains("可以考虑制作海报。")||
 !saved.Summary.Contains("### 准备工作")||!saved.Points.Contains("小林：我周三前发报名表。")||
 saved.Notes.Highlights(saved.MeetingPoints).Count()!=1)throw new Exception("meeting notes");
 var visiblePoints=saved.PointsDocument(false);
 if(visiblePoints.Contains("**要点 ")||visiblePoints.Contains("原文：")||
 visiblePoints.IndexOf("举办花艺展览。",StringComparison.Ordinal)>=visiblePoints.IndexOf("发布报名表。",StringComparison.Ordinal)||
 visiblePoints.IndexOf("发布报名表。",StringComparison.Ordinal)>=visiblePoints.IndexOf("可以做海报。",StringComparison.Ordinal)||
 !saved.PointsDocument(true).Contains("小林：我周三前发报名表。")||saved.Summary.Contains("原文见要点"))
 throw new Exception("points display order and evidence");
 var fallback=MeetingNotes.Read("{\"title\":\"会议总结\",\"topics\":[{\"title\":\"议题一\",\"sections\":[{\"title\":\"其他事项\",\"ids\":[1]}]}],\"decisions\":[],\"actions\":[],\"superseded\":[]}",saved.MeetingPoints);
 if(fallback.Title!="展览"||fallback.Topics[0].Sections[0].Title!="举办花艺展览")throw new Exception("fallback headings");
 }
 var resume=new Job{Original=test.Raw,Raw=test.Raw,Clean=test.Clean};
 resume.PointBatches.Add(test.MeetingPoints);
 var bad=new Fake{Chats=2,MalformedNotes=2};
 using(var api=new Deep(new Prefs{Key="test"},CancellationToken.None,bad))
 Task.Run(()=>Flow.Run(resume,api,(i,s)=>{},CancellationToken.None)).GetAwaiter().GetResult();
 var recovered=Local.Read<Job>(Local.Place(resume));
 if(!recovered.Done||!recovered.Notes.Draft||bad.MalformedNotes!=0||!recovered.Summary.Contains("任务候选")||
 recovered.Summary.Contains("小林")||!recovered.Points.Contains("小林")||recovered.PointBatches.Count!=0)
 throw new Exception("resume with malformed meeting notes");
 View(test,false);
 if(F<WrapPanel>("Tabs").Children.OfType<Button>().Any(b=>(string)b.Content=="表格")||
 !F<RichTextBox>("Reader").Document.Blocks.OfType<System.Windows.Documents.BlockUIContainer>()
   .Any(block=>block.Child is StackPanel&&((StackPanel)block.Child).Children.OfType<Image>().Any()))
 throw new Exception("inline topic figures");
 if(!ExportXml(temp).Contains("topic-")||Directory.GetFiles(temp,"*.md",SearchOption.AllDirectories).Length>0)
 throw new Exception("inline topic export");
 Page(test,"结构图",test.Summary);Snap("map");
 RunPump(PlatformProof);
 ResearchDialog();
 Require(w.IsEnabled&&tools["research"].IsVisible,"main active with research window");
 Press(Elements(tools["research"]).OfType<Button>().First(b=>b.Content as string=="退出会忆"));
 Require(!w.IsVisible&&w.OwnedWindows.Count==0,"exit with child window");
 Console.WriteLine("PASS");return 0;
 }
}
}
