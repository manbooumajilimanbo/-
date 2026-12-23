using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Diagnostics;
using System.Windows.Controls.Primitives;
[assembly:AssemblyTitle("拾言2.1 · 资料与创作工作室")]
[assembly:AssemblyProduct("拾言2.1")]
[assembly:AssemblyVersion("2.1.0.0")]
namespace Shiyan {
partial class Studio{
 Window w;
 T F<T>(string name) where T:FrameworkElement{return (T)w.FindName(name);}
 Button B(string name){return F<Button>(name);}
 TextBox Box(string name){return F<TextBox>(name);}
 TextBlock T(string name){return F<TextBlock>(name);}
 static Brush Paint(string hex){return (Brush)new BrushConverter().ConvertFromString(hex);}
 static Visibility Vis(bool enabled){return enabled?Visibility.Visible:Visibility.Collapsed;}
 void Show(string name,bool enabled){F<FrameworkElement>(name).Visibility=Vis(enabled);}
 void Notify(string text){T("Foot").Text=text;T("Foot").ToolTip=text;}
 void Error(string msg){MessageBox.Show(w,msg,"拾言",MessageBoxButton.OK,MessageBoxImage.Information);}
 bool Yes(string msg){return MessageBox.Show(w,msg,"拾言",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;}
 Prefs prefs=new Prefs();Job draft=new Job(),current;
 Button designAction,publishAction;
 bool example; CancellationTokenSource running; Mic mic; string recording;DispatcherTimer timer;DateTime start;
 [STAThread]static int Main(string[] args){
 bool test=args.Contains("--check");
 try{
 ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
 var app=new Application();
 app.DispatcherUnhandledException+=(s,e)=>{if(test)return;e.Handled=true;MessageBox.Show(e.Exception.Message,"拾言");};
 if(test)Local.Root=Path.Combine(Local.Root,"验收");
 var ui=new Studio();
 if(test){
 #if CHECK
 return ui.Proof();
 #else
 return 0;
 #endif
 }
 app.Run(ui.w);return 0;
 }catch(Exception ex){if(test){Console.Error.WriteLine(ex);return 1;}MessageBox.Show(ex.Message,"拾言 · 无法启动");return 1;}
 }
 public Studio(){

 using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Home.xaml"))w=(Window)XamlReader.Load(s);
  w.Title="拾言2.1  ·  资料与创作工作室";
 w.Width=Math.Min(SystemParameters.WorkArea.Width,1180);w.Height=Math.Min(SystemParameters.WorkArea.Height,820);
 w.SizeChanged+=(s,e)=>{T("Hero").FontSize=w.ActualWidth<1040?23:30;Box("Input").Height=w.ActualHeight<740?64:87;};
 if(File.Exists(Local.KeyFile))try{prefs=Local.Read<Prefs>(Local.KeyFile);}catch{Notify("本机无法解密其他 Windows 帐户的设置。请在此电脑重新配置。");}
 UpdateKey();History();Steps(-2);
 B("Research").Click+=(s,e)=>ResearchDialog(0);
 B("ReadPlatform").Click+=async(s,e)=>await ReadPlatform();
 designAction=B("Design");publishAction=B("Publish");
 designAction.Click+=(s,e)=>{if(current!=null)ChoosePage("图文卡");};
 publishAction.Click+=(s,e)=>{if(current!=null)PublishAssist(current);};
 B("Back").Click+=(s,e)=>{if(!LeaveCards())return;current=null;example=false;Base(true);Steps(-2);T("Heading").Text="对话工作室";Notify("点击开始后，所选文本和录音将发送至 DeepSeek。记录保存在程序所在目录。");};
 BindExports();
 B("Settings").Click+=(s,e)=>Config();B("Connect").Click+=(s,e)=>Config();
 B("OpenDemo").Click+=DemoClick;B("Example").Click+=DemoClick;
 B("New").Click+=(s,e)=>{if((Box("Input").Text.Length+Box("Req").Text.Length+draft.Paths.Count>0)&&!Yes("清空当前输入并新建整理？"))return; Reset(new Job());};
 B("Options").Click+=(s,e)=>Options();
 B("Expand").Click+=(s,e)=>Expand();
 B("Import").Click+=(s,e)=>{var pick=new OpenFileDialog{Multiselect=true,Filter="对话与录音|*.txt;*.md;*.wav;*.mp3;*.m4a;*.mp4;*.aac;*.wma;*.flac|文本|*.txt;*.md|音视频|*.wav;*.mp3;*.m4a;*.mp4;*.aac;*.wma;*.flac"};if(pick.ShowDialog(w)==true)AddFiles(pick.FileNames);};
 B("ClearFiles").Click+=(s,e)=>{draft.Paths.Clear();Attach();};
 B("Record").Click+=(s,e)=>Record();
 B("Cancel").Click+=(s,e)=>{if(running!=null)running.Cancel();};
 B("Start").Click+=async(s,e)=>await Go();
 B("Copy").Click+=(s,e)=>{if(!string.IsNullOrEmpty(selected)){Clipboard.SetText(selected);Notify("已复制当前页文字。");}};
 B("Remove").Click+=(s,e)=>{if(current!=null&&!example&&Yes("删除这条本地整理记录？已经导出的文件和录音会保留。")){if(!LeaveCards())return;File.Delete(Local.Place(current));Reset(new Job());History();}};
 Box("Input").TextChanged+=(s,e)=>{int length=Box("Input").Text.Length;T("Count").Text=length>0?length.ToString("N0")+" 字":"";Show("Hint",length==0);};
 Box("Req").TextChanged+=(s,e)=>Show("Hint2",Box("Req").Text.Length==0);
 w.AllowDrop=true;
 w.PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){e.Effects=current==null&&running==null?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;}};
 w.PreviewDrop+=(s,e)=>{if(current==null&&running==null&&e.Data.GetDataPresent(DataFormats.FileDrop)){AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));e.Handled=true;}};
 w.PreviewKeyDown+=async(s,e)=>{if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.Enter&&current==null&&running==null){e.Handled=true;await Go();}};
 w.Closing+=(s,e)=>{if(exporting){e.Cancel=true;Notify("导出还在进行，请在完成后关闭。");return;}if(!FlushCards()){e.Cancel=true;return;}if(running!=null){e.Cancel=true;running.Cancel();Notify("正在停止，保存进度后可关闭窗口。");}if(mic!=null)Record();};
 }
 void DemoClick(object s,RoutedEventArgs e){View(Example(),true);}
 void UpdateKey(){B("Connect").Content=prefs.Key==""?"设置 DeepSeek":"●  DeepSeek";B("Connect").ToolTip=prefs.Model;}
 void History(){
 var h=F<StackPanel>("Hist");h.Children.Clear();
 foreach(var doc in Local.History()){
 var job=doc;var b=new Button{Style=(Style)w.Resources["Side"],ToolTip=job.Title,HorizontalContentAlignment=HorizontalAlignment.Stretch};
 var p=new StackPanel();p.Children.Add(new TextBlock{Text=job.Title.Length>0?job.Title:"未完成的录音",TextTrimming=TextTrimming.CharacterEllipsis});
 p.Children.Add(new TextBlock{Text=job.Id.Substring(4,2)+"/"+job.Id.Substring(6,2)+"   "+(job.Done?job.Medium:"可继续"),FontSize=11,Foreground=Paint("#98BEAD"),Margin=new Thickness(0,4,0,0)});
 b.Content=p;b.Click+=(s,e)=>{if(FlushCards())View(Local.Read<Job>(Local.Place(job)),false);};h.Children.Add(b);}
 if(h.Children.Count==0)h.Children.Add(new TextBlock{Text="还没有整理记录",Margin=new Thickness(9,3,0,0),FontSize=13,Foreground=Paint("#88B19F")});
 }
 void AddFiles(IEnumerable<string> paths){
 foreach(var path in paths){
 if(!File.Exists(path))continue;
 string ext=Path.GetExtension(path).ToLowerInvariant();
 if(ext==".txt"||ext==".md"){
 string content;try{content=File.ReadAllText(path,new UTF8Encoding(false,true));}catch(DecoderFallbackException){content=File.ReadAllText(path,Encoding.GetEncoding(936));}
 if(Box("Input").Text!="")Box("Input").AppendText("\n");Box("Input").AppendText(content);
 }else if(new[]{".wav",".mp3",".m4a",".mp4",".aac",".wma",".flac"}.Contains(ext)){if(!draft.Paths.Contains(path))draft.Paths.Add(path);}
 else Notify("支持 TXT、Markdown 或常见音频文件。");
 }Attach();}
 void Attach(){
 Show("Attachments",draft.Paths.Count>0);
 T("ClipNames").Text=string.Join("  ·  ",draft.Paths.Select(Path.GetFileName));T("ClipNames").ToolTip=string.Join("\n",draft.Paths);
 }
 void Record(){
 if(mic==null){
 try{Directory.CreateDirectory(Local.At("录音"));recording=Local.At("录音/现场-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".wav");
 mic=new Mic();mic.Start(recording);start=DateTime.Now;timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
 timer.Tick+=(s,e)=>T("MicText").Text="停止 "+(DateTime.Now-start).ToString(@"hh\:mm\:ss");
 T("MicText").Text="停止录音";T("MicText").Foreground=Paint("#A93622");timer.Start();LockRecording(true);Notify("正在本地录音。再次点击结束，录音将保存在程序旁的“录音”文件夹。");
 }catch(Exception ex){if(mic!=null)mic.Dispose();mic=null;Error("无法录音，请检查 Windows 麦克风权限与输入设备。\n"+ex.Message);}
 }else{
 timer.Stop();try{mic.Stop();AddFiles(new[]{recording});Notify("已添加录音，点击开始后将由 DeepSeek 转写。");}
 catch(Exception ex){Error(ex.Message);}finally{mic.Dispose();mic=null;T("MicText").Text="录音";T("MicText").Foreground=Paint("#254842");LockRecording(false);}
 }}
 void LockRecording(bool locked){foreach(string n in new[]{"New","Example","OpenDemo","Research","ReadPlatform","Start","Hist"})F<FrameworkElement>(n).IsEnabled=!locked;Show("Count",!locked);}
 void Steps(int step){
 var row=F<UniformGrid>("Stages");row.Children.Clear();
 int i=0;foreach(string title in new[]{"清洗文稿","抽取要点","分层总结","生成表格","设计图文"}){
 var active=i==step;var done=i<step;
 var p=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
 p.Children.Add(new Border{Background=Paint(active?"#F8C758":done?"#137860":"#DCEBE2"),Width=24,Height=24,CornerRadius=new CornerRadius(12),Child=new TextBlock{Text=done?"✓":((char)(65+i)).ToString(),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,FontWeight=FontWeights.Bold,Foreground=done?Brushes.White:Paint("#1C583E"),FontSize=12}});
 p.Children.Add(new TextBlock{Text=title,Margin=new Thickness(7,0,0,0),VerticalAlignment=VerticalAlignment.Center,FontSize=13,Foreground=Paint(active?"#07664F":"#486356")});
 row.Children.Add(p);i++;}
 }
 void Base(bool editing){
 Show("Back",!editing);Show("Welcome",editing);Show("Results",!editing);Show("Connect",editing);Show("Entry",editing);
 foreach(string n in new[]{"Export","Copy"})Show(n,!editing);Show("Remove",!editing&&!example);
 designAction.Visibility=Vis(!editing&&current!=null&&(Posters.Has(current)));
 publishAction.Visibility=Vis(!editing&&current!=null&&!string.IsNullOrWhiteSpace(current.Article));
 Show("Stages",editing);
 }
 void Reset(Job job){
 if(!LeaveCards())return;
 draft=job;current=null;example=false;Base(true);Steps(-2);T("Heading").Text="对话工作室";Box("Input").Text=job.Original;Box("Req").Text=job.Request;
 B("Options").Content=job.Medium+"   ▾";Attach();Box("Input").Focus();
 Notify("点击开始后，所选文本和录音将发送至 DeepSeek。记录保存在程序所在目录。");
 }
 async Task Go(Job resume=null){
 if(running!=null||mic!=null)return;
 if(exporting){Notify("导出尚未结束，请稍候。");return;}
 if(!LeaveCards())return;
 if(resume==null&&!draft.Research&&string.IsNullOrWhiteSpace(Box("Input").Text)&&draft.Paths.Count==0){Notify("请先输入对话或添加一段录音。");Box("Input").Focus();return;}
 if(resume==null&&draft.Research&&draft.Mode!="平台文章"&&draft.Mode!="已有文章"&&string.IsNullOrWhiteSpace(draft.Query)){Notify("请填写要搜索的主题、想法或公开文章链接。");return;}
 if(prefs.Key==""){Config();if(prefs.Key=="")return;}
 Job j=resume;
 if(j==null){draft.Original=Box("Input").Text.Trim();draft.Request=Box("Req").Text.Trim();j=Local.Json().Deserialize<Job>(Local.Json().Serialize(draft));}
 running=new CancellationTokenSource();var ct=running.Token;
 foreach(string name in new[]{"New","OpenDemo","Example","Research","ReadPlatform","Entry","Hist","Results","Settings","Connect","Remove","Export","Copy","Back","Design","Publish"})F<FrameworkElement>(name).IsEnabled=false;
 Show("ProgressBox",true);Show("Stages",true);T("Progress").Text="准备开始…";
 B("Start").Content="整理中…";string err=null;
 try{
 using(var api=new Deep(prefs,ct)){
 await Task.Run(()=>Flow.Run(j,api,(i,text)=>w.Dispatcher.Invoke(()=>{Steps(i);T("Progress").Text=text;}),ct));}
 }catch(OperationCanceledException){err="已取消。";}catch(Exception ex){err=ex.Message;}
 finally{
 running.Dispose();running=null;
 foreach(string name in new[]{"New","OpenDemo","Example","Research","ReadPlatform","Entry","Hist","Results","Settings","Connect","Remove","Export","Copy","Back","Design","Publish"})F<FrameworkElement>(name).IsEnabled=true;
 B("Start").Content="开始整理   ↑";Show("ProgressBox",false);Steps(-2);History();}
 if(j.Done)Reset(new Job());
 if(j.Done||j.Summary!=""||resume!=null)View(j,false);
 if(err!=null){Notify(err);if(!ct.IsCancellationRequested)Error(err+(File.Exists(Local.Place(j))?"\n已经保存的步骤可从左侧记录继续。":""));}
 }
}
}
