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
 if(Directory.GetFiles(temp,"*.png").Length<4)throw new Exception("pictures");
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
 if(!File.ReadAllText(Path.Combine(temp,"分层总结.md")).Contains("](topic-")||File.Exists(Path.Combine(temp,"表格.md")))
 throw new Exception("inline topic export");
 Page(test,"结构图",test.Summary);Snap("map");
 w.Close();Console.WriteLine("PASS");return 0;
 }
}
}
