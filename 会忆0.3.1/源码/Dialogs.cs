using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Diagnostics;
namespace Shiyan {
partial class Studio{
 readonly Dictionary<string,Window> tools=new Dictionary<string,Window>();
 Action configContinuation;

 bool ActivateTool(string key){
  Window window;
  if(!tools.TryGetValue(key,out window))return false;
  if(window.WindowState==WindowState.Minimized)window.WindowState=WindowState.Normal;
  window.Activate();
  return true;
 }
 void CloseTool(string key){
  Window window;
  if(tools.TryGetValue(key,out window))window.Close();
 }
 void ShowTool(string key,Window window){
  if(ActivateTool(key))return;
  if(window.Owner==null)window.Owner=w;
  window.PreviewKeyDown+=QuitShortcut;
  window.SourceInitialized+=(s,e)=>SetFrame(window);
  tools.Add(key,window);
  window.Closed+=(s,e)=>tools.Remove(key);
  window.Show();
 }
 Window ToolWindow(string title,StackPanel pane,int width=515){
 var dlg=new Window{Title="会忆0.3.1  ·  "+title,Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(width,SystemParameters.WorkArea.Width),SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height-15,FontFamily=w.FontFamily,FontSize=14,Foreground=Ink,Background=PanelFill,ShowInTaskbar=true,ResizeMode=ResizeMode.CanResize};
 dlg.Resources=w.Resources;
 pane.Margin=new Thickness(25,21,25,22);
 pane.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.Bold,FontSize=22,Margin=new Thickness(0,0,0,5)});
 dlg.Content=new ScrollViewer{Content=pane,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 return dlg;
 }
 Window Modal(string title,StackPanel pane,int width){
  var dialog=ToolWindow(title,pane,width);
  dialog.ShowInTaskbar=false;
  return dialog;
 }
 TextBlock Caption(StackPanel p,string t){var l=new TextBlock{Text=t,Foreground=DimInk,Margin=new Thickness(0,10,0,6),TextWrapping=TextWrapping.Wrap,FontSize=13,LineHeight=21};p.Children.Add(l);return l;}
 TextBox Edit(StackPanel p,string value,int height=37){
 var box=new TextBox{Text=value,Height=height,Background=Paper,Padding=new Thickness(9,6,9,5),AcceptsReturn=height>50,BorderThickness=new Thickness(1),BorderBrush=LineColor,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 p.Children.Add(box);return box;}
 StackPanel Actions(StackPanel p){
 var bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};p.Children.Add(bar);return bar;}
 Button Act(Panel bar,string label,bool go=false){
 var b=new Button{Content=label,Margin=new Thickness(4,0,0,0),Padding=new Thickness(12,8,12,8)};if(go)b.Style=(Style)w.Resources["Go"];bar.Children.Add(b);return b;}
 CheckBox Check(StackPanel p,string text,bool value){var c=new CheckBox{Content=text,IsChecked=value,Margin=new Thickness(0,11,0,0),Foreground=Ink};p.Children.Add(c);return c;}
 void Config(){Config(null);}
 void Config(Action afterSave){
 if(afterSave!=null)configContinuation=afterSave;
 if(ActivateTool("settings"))return;
 var p=new StackPanel();var dlg=ToolWindow("DeepSeek 设置",p);
 dlg.Closed+=(s,e)=>configContinuation=null;
 Caption(p,"整理流程共用一个 DeepSeek API 密钥。转写、检索和文本生成均通过 DeepSeek 官方接口，按实际用量计费。");
 Caption(p,"API 密钥");
 var key=new PasswordBox{Password=prefs.Key,Height=38,Padding=new Thickness(9,6,9,4),BorderBrush=LineColor};p.Children.Add(key);
 var remember=Check(p,"用当前 Windows 帐户加密保存在本机",prefs.Remember);
 Caption(p,"文字模型  ·  可以输入 DeepSeek 官方模型名");
 var models=new ComboBox{IsEditable=true,ItemsSource=new[]{"deepseek-flash","deepseek-v4-pro","deepseek-v4-flash"},Text=prefs.Model,Padding=new Thickness(9,6,6,6),Height=36};p.Children.Add(models);
 Caption(p,"存储位置   "+Local.Root+"\n录音和导出文件以普通文件保存。复制到其他电脑时只需携带程序。");
 var msg=Caption(p,"连接测试仅获取模型列表。清空密钥并保存可移除本机密钥。");
 Func<Prefs> val=()=>new Prefs{Key=key.Password.Trim(),Model=models.Text.Trim(),Remember=remember.IsChecked==true};
 var bar=Actions(p);var link=Act(bar,"获取密钥");link.Click+=(s,e)=>Process.Start(new ProcessStartInfo("https://platform.deepseek.com/api_keys"){UseShellExecute=true});
 var check=Act(bar,"测试连接");check.Click+=async(s,e)=>{
 var v=val();if(v.Key==""){msg.Text="请先填入密钥。";return;}
 check.IsEnabled=false;msg.Text="连接中…";
 try{using(var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(20)))using(var api=new Deep(v,cancel.Token)){await api.Test();msg.Text="连接成功，账号支持所选模型。";}}
 catch(Exception ex){msg.Text=ex.Message;}finally{check.IsEnabled=true;}};
 Act(bar,"取消").Click+=(s,e)=>dlg.Close();
 Act(bar,"保存",true).Click+=(s,e)=>{
 var v=val();if(!Regex.IsMatch(v.Model,@"^deepseek-[A-Za-z0-9.\-_]+$")||Regex.IsMatch(v.Key,@"[^\x21-\x7e]")){msg.Text="请检查模型名或密钥格式。";return;}
 Local.Write(Local.KeyFile,new Prefs{Key=v.Remember?v.Key:"",Model=v.Model,Remember=v.Remember});prefs=v;UpdateKey();
 var next=configContinuation;dlg.Close();
 if(prefs.Key!=""&&next!=null)next();};
 ShowTool("settings",dlg);}
 void Expand(){
 if(ActivateTool("fulltext"))return;
 var p=new StackPanel();var d=ToolWindow("编辑完整对话",p,820);
 var initial=Box("Input").Text;
 var edit=Edit(p,initial,(int)Math.Min(SystemParameters.WorkArea.Height-190,560));
 var bar=Actions(p);Act(bar,"取消").Click+=(s,e)=>d.Close();
 Act(bar,"完成",true).Click+=(s,e)=>{
  if(current!=null||running!=null){MessageBox.Show(d,"回到编辑页后即可应用更改。");return;}
  if(Box("Input").Text!=initial&&Box("Input").Text!=edit.Text&&
   MessageBox.Show(d,"主窗口已有修改。使用小窗口中的内容吗？","会忆",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
  Box("Input").Text=edit.Text;d.Close();
 };
 ShowTool("fulltext",d);
 }
 void Options(){
 if(ActivateTool("options"))return;
 var p=new StackPanel();var d=ToolWindow("整理与创作",p,530);
 Caption(p,"选择你希望拿到的成品。");
 bool fromArticle=(draft.SingleArticle||preferLink);
 var platform=new ComboBox{ItemsSource=new[]{fromArticle?"只做总结":"对话纪要","微信公众号","小红书图文","深度长文"},SelectedItem=fromArticle&&draft.Medium=="对话纪要"?"只做总结":draft.Medium,Height=37,Padding=new Thickness(8)};p.Children.Add(platform);
 var description=Caption(p,"");
 var optional=new StackPanel();p.Children.Add(optional);
 var title=Caption(optional,"目标字数");var words=Edit(optional,draft.Target.ToString());
 var focusLabel=Caption(p,"");var focus=Edit(p,draft.Topic);
 var suggested=new ComboBox{Height=35,Padding=new Thickness(8),Margin=new Thickness(0,6,0,0)};
 var choices=new[]{"从纪要要点选择主题"}.Concat(draft.WritingTopics()).ToList();
 suggested.ItemsSource=choices;suggested.SelectedIndex=0;p.Children.Add(suggested);
 suggested.SelectionChanged+=(s,e)=>{if(suggested.SelectedIndex>0)focus.Text=(string)suggested.SelectedItem;};
 var themeLabel=Caption(p,"背景模板");
 var theme=new ComboBox{ItemsSource=Visuals.RedThemes,SelectedItem=Visuals.RedTheme(draft.RedTheme),Height=35,Padding=new Thickness(8)};
 p.Children.Add(theme);
 var photos=Check(p,"每个正文要点配一张图",draft.FindPhotos);
 photos.ToolTip="优先使用可转载照片，找不到时根据正文绘制要点图。";

 Caption(p,"聚焦角度  ·  例如给刚入职的产品经理看的项目复盘");var angle=Edit(p,draft.Angle);
 var old=Check(p,"写文章时检索本地历史，将相关片段发送至 DeepSeek",draft.UseHistory);
 var web=Check(p,"查找热点素材，并在创作时融合相关报道",draft.Search);
 var sub=new StackPanel{Visibility=Vis(draft.Search)};p.Children.Add(sub);Caption(sub,"公开检索词  ·  仅发送此处的关键词到 DeepSeek 搜索");var query=Edit(sub,draft.Query);
 web.Click+=(s,e)=>sub.Visibility=Vis(web.IsChecked==true);
 Action<bool> change=initial=>{
  var med=(string)platform.SelectedItem;bool red=med=="小红书图文";
  bool summary=med=="只做总结"||med=="对话纪要";
  optional.Visibility=Vis(!summary);old.Visibility=Vis(!fromArticle&&!summary);
  if(fromArticle){web.Visibility=sub.Visibility=photos.Visibility=Visibility.Collapsed;}
  focusLabel.Text=red?"主题  ·  留空时生成会议概要":med=="微信公众号"
   ?"主题  ·  留空时生成会议纪要":"主题  ·  留空时从对话提取";
  if(fromArticle)focusLabel.Text="文章主题  ·  留空时读取原文标题";
  suggested.Visibility=Vis(red&&choices.Count>1);
  themeLabel.Visibility=theme.Visibility=Vis(red);
  photos.Visibility=Vis(!fromArticle&&med=="微信公众号");
  title.Text=red?"笔记正文目标字数  ·  500 至 900":fromArticle?"正文目标字数  ·  300 至 12,000":"正文目标字数  ·  1,000 至 12,000";
  description.Text=med=="只做总结"?"根据文章原文生成分层总结、要点、表格和结构图。":med=="微信公众号"?"生成公众号标题、摘要、排版正文与封面。成稿旁可打开 Markdown 编辑。":
   red?"生成小红书发布文案与一套竖版组图。可从纪要点“带回编辑”加载选题。":
   med=="深度长文"?"生成知乎式专题长文，含结论、论证、案例和适用边界。":
   "生成分层纪要、议题图表、要点、结构图及图文卡。";
  if(!initial)words.Text=red?"650":med=="深度长文"?"10000":"1600";
 };
 change(true);platform.SelectionChanged+=(s,e)=>change(false);
 var bar=Actions(p);Act(bar,"取消").Click+=(s,e)=>d.Close();
 Act(bar,"应用",true).Click+=(s,e)=>{
 var med=(string)platform.SelectedItem;bool red=med=="小红书图文";int n=2000;
 if(med!="对话纪要"&&med!="只做总结"&&(!int.TryParse(words.Text.Trim(),out n)||n<(red?500:fromArticle?300:1000)||n>(red?900:12000))){MessageBox.Show(d,title.Text);return;}
 if(!fromArticle&&web.IsChecked==true&&query.Text.Trim()==""&&(med=="对话纪要"||draft.HotspotReports.Count==0)){MessageBox.Show(d,"请填写要公开搜索的关键词。");return;}
 draft.Medium=!draft.Research&&med=="只做总结"?"对话纪要":med;draft.Target=n;
 if(draft.SingleArticle)draft.ArtCount=med=="只做总结"?0:3;
 draft.UseHistory=!fromArticle&&old.IsChecked==true&&med!="对话纪要";draft.Search=!fromArticle&&web.IsChecked==true;
 draft.RedTheme=(string)theme.SelectedItem;draft.FindPhotos=photos.IsChecked==true;
 draft.Topic=focus.Text.Trim();draft.Angle=angle.Text.Trim();draft.Query=query.Text.Trim();
 B("Options").Content=med+"   ▾";Steps(-2);RefreshInput(false);Notify(med+(med=="对话纪要"||med=="只做总结"?"":"  ·  约 "+n+" 字")+(draft.Search?"  ·  热点追踪开启":"")+"   |   开始后将材料发至 DeepSeek。");d.Close();};ShowTool("options",d);
 }
 string selected;
 Job selectedWeChat;
 void View(Job job,bool demo){
 if(!LeaveCards())return;
 if(!exporting&&job!=current)Show("ExportBar",false);
 if(current!=job)Box("Revision").Clear();
 current=job;example=demo;Base(false);
 Show("RevisePanel",false);
 var tabs=F<WrapPanel>("Tabs");tabs.Children.Clear();
 string title=job.Title==""?"未完成的整理":job.Title;
 T("Heading").Text=(demo?"示例   /   ":"")+(job.EditedMarkdown==null?title:Markdown.Title(job.EditedMarkdown,title));
 var pages=new Dictionary<string,string>();
 bool compact=job.CompactResearchResults;
 if(compact){
  pages.Add("文章",job.Article);pages.Add("总结",job.Summary);pages.Add("热点",job.News);
  pages.Add("结构图",job.Nodes.Count==0?"本次任务未生成结构图。":job.MapTitle+"\n"+
   string.Join("\n",job.Nodes.Select(node=>node[0]+"："+node[1]))+"\n\n"+job.Prompt);
  if(Posters.Has(job))pages.Add("图文卡",Posters.CopyText(job));
 }else if(job.Post!=null){
  var post=job.Post;
  string kind=job.Medium=="微信公众号"?"公众号成稿":job.Medium=="小红书图文"?"小红书发布稿":"知乎长文";
  string digest=job.Medium=="微信公众号"&&post.Digest!=""?"**摘要**　"+post.Digest+"\n\n":"";
  pages.Add(kind,"# "+post.Title+"\n\n"+digest+post.Body);
  if(job.Medium=="微信公众号"||job.Medium=="小红书图文")pages.Add("发布配图",post.Title);
  if(Posters.Has(job))pages.Add("图文卡",Posters.CopyText(job));
  if(job.Search)pages.Add("热点素材",(job.News+"\n\n"+job.HotspotsDocument()).Trim());
 }else{
 pages.Add("总结",job.Summary);pages.Add("要点",job.Points);
 if(job.Nodes.Count>0){
 pages.Add("结构图",job.MapTitle+"\n"+string.Join("\n",job.Nodes.Select(t=>t[0]+"："+t[1]))+"\n\n"+job.Prompt);
 }
 if(Posters.Has(job))pages.Add("图文卡",Posters.CopyText(job));
 if(job.Research&&!string.IsNullOrWhiteSpace(job.Tables))pages.Add("表格",job.Tables);
 pages.Add("文章",job.Article);
 if(!job.SingleArticle){pages.Add("热点",job.News);if(job.Research)pages.Add("文稿",job.Clean);}
 }
 pages.Add("原文",compact&&string.IsNullOrWhiteSpace(job.Raw)?"本次任务没有保存原文。":job.Raw);
 if(pages.Values.All(string.IsNullOrEmpty))pages.Add("进度","录音未转写完毕。请保持原音频文件路径不变，再点击继续。");
 bool wechatMarkdown=!compact&&job.Done&&job.Post!=null&&job.Medium=="微信公众号";
 Button first=null;
 foreach(var entry in pages.Where(kv=>!string.IsNullOrEmpty(kv.Value))){
 var pair=entry;var btn=Act(tabs,pair.Key);btn.Padding=new Thickness(10,7,10,7);
 btn.Click+=(s,e)=>{if(pair.Key=="图文卡"&&commitCards!=null)return;
 if(!LeaveCards())return;
 foreach(Button other in tabs.Children){other.Background=Brushes.Transparent;other.Foreground=DimInk;}
 btn.Background=Tinted;btn.Foreground=Ink;Page(job,pair.Key,pair.Value);};
 if(first==null)first=btn;
 if(wechatMarkdown&&pair.Key=="公众号成稿")
  Act(tabs,"Markdown").Click+=(s,e)=>EditMarkdown(job,demo);
 if(compact&&(pair.Key=="图文卡"||pair.Key=="结构图"&&!pages.ContainsKey("图文卡")))
  Act(tabs,"Markdown 编辑").Click+=(s,e)=>EditMarkdown(job,demo);
 }
 if(!compact&&job.Post!=null&&PublicationMode(job)){
  
  if(!demo&&job.EditedMarkdown==null&&job.Medium=="微信公众号"&&ArticlePhotos.NeedsPictures(job.Post))
   Act(tabs,"补齐配图").Click+=async(s,e)=>await RevisePublication(true);
 }
 if(!compact&&!wechatMarkdown&&job.Done&&(job.Post!=null||Markdown.EditsResearchArticle(job)||!string.IsNullOrWhiteSpace(job.Summary)))
  Act(tabs,"Markdown 编辑").Click+=(s,e)=>EditMarkdown(job,demo);
 if(!job.Done)Act(tabs,"继续").Click+=async(s,e)=>await Go(job);
 if(!compact&&job.Post==null&&job.Notes!=null&&job.Notes.Topics.Count>0){
 Act(tabs,"热点追踪").Click+=(s,e)=>HotspotDialog(job,demo);
 Act(tabs,"视频").Click+=(s,e)=>VideoDialog(job);
 }
 Act(tabs,"带回编辑").Click+=(s,e)=>{
 if((Box("Input").Text.Length>0||draft.Paths.Count>0)&&Box("Input").Text!=job.Raw&&!Yes("使用这份对话替换编辑框中的草稿？"))return;
 if(Links.OnlyLinks(job.Raw)||(Links.IsLinkInput(job.Raw)&&Links.IsLinkInput(job.Topic))){
 Reset(new Job{Original=job.Raw,Request=Links.Scrub(job.Request),Target=job.Target});return;
}
Reset(new Job{Mode=job.SingleArticle||job.Medium=="只做总结"?"已有文章":"对话",SourceUrl=job.SingleArticle?job.SourceUrl:"",
 ArtCount=job.ArtCount,MapEnabled=job.MapEnabled,Original=job.Raw,Request=job.Request,Topic=Links.IsLinkInput(job.Topic)?"":job.Topic,Angle=job.Angle,Target=job.Target,Medium=job.Medium,Search=job.Search,Query=job.Query,UseHistory=job.UseHistory,HotspotReports=job.HotspotReports.ToList(),
 RedTheme=job.RedTheme,FindPhotos=job.FindPhotos,PublishTopics=job.WritingTopics()});};
 if(first!=null)first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 Notify(demo?"内置示例，未发起网络请求。点击“带回编辑”可试用原始对话。":job.Done?"已完成  ·  "+job.Medium+"   |   点击「导出全部」选择文件格式和保存位置。":"已保留进度。点击继续，可从未完成的步骤重新开始。");
 }
 ComboBox TopicPicker(Job job){
 var titles=job.Notes.Topics.Select((topic,index)=>string.IsNullOrWhiteSpace(topic.Title)?
  "议题 "+(index+1):topic.Title).ToArray();
 return new ComboBox{ItemsSource=titles,SelectedIndex=0,Height=38,Padding=new Thickness(8),
  Foreground=Ink};
 }

 void HotspotDialog(Job job,bool demo){
 if(prefs.Key==""){Config(()=>{if(current==job)HotspotDialog(job,demo);});return;}
 string key="hotspot:"+job.Id;
 if(ActivateTool(key))return;
 if(!demo&&File.Exists(Local.Place(job))){
  var saved=Local.Read<Job>(Local.Place(job));
  job.HotspotTopics=saved.HotspotTopics;job.HotspotReports=saved.HotspotReports;
 }
 var pane=new StackPanel();
 var dialog=ToolWindow("热点追踪",pane,650);
 var modes=new TabControl{Margin=new Thickness(0,10,0,0)};
 pane.Children.Add(modes);
 var suggestedPane=new StackPanel{Margin=new Thickness(12,5,12,12)};
 var questionPane=new StackPanel{Margin=new Thickness(12,5,12,12)};
 modes.Items.Add(new TabItem{Header="纪要主题",Content=suggestedPane});
 modes.Items.Add(new TabItem{Header="自由提问",Content=questionPane});
 modes.SelectedIndex=0;
 Caption(suggestedPane,"从纪要提取的关键主题");
 var topics=new ComboBox{Height=38,Padding=new Thickness(8),Foreground=Ink};
 suggestedPane.Children.Add(topics);
 var suggestions=Actions(suggestedPane);
 var discover=Act(suggestions,"提取搜索主题");
 var run=Act(suggestions,"提问并查询",true);
 Caption(questionPane,"输入想查的公开问题，例如「西电今年大创什么时候报名？」");
 var question=Edit(questionPane,"",68);
 question.MaxLength=Hotspots.QuestionLimit;
 System.Windows.Automation.AutomationProperties.SetName(question,"想查询的热点问题");
 var ask=Act(Actions(questionPane),"发送",true);
 var status=Caption(pane,"");
 var result=new StackPanel();
 var conversation=new ScrollViewer{Content=result,MaxHeight=430,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
  HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
 pane.Children.Add(conversation);
 Action<FrameworkElement> scrollTo=element=>{
  dialog.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
   if(result.Children.Contains(element))conversation.ScrollToVerticalOffset(element.TranslatePoint(new Point(0,0),result).Y);
  }));
 };
 var bar=Actions(pane);
 var trends=Act(bar,"搜索热度");trends.ToolTip="在 Google Trends 查看这个主题的搜索热度";
 var copy=Act(bar,"复制");
 var close=Act(bar,"关闭");
 CancellationTokenSource active=null;
 HotspotReport shown=null;
 Action<string> open=url=>{
  try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
  catch(Exception error){status.Text=error.Message;}
 };
 Action updateInput=()=>{
  topics.IsEnabled=run.IsEnabled=active==null&&job.HotspotTopics.Count>0;
  ask.IsEnabled=active==null&&!string.IsNullOrWhiteSpace(question.Text);
 };
 Action show=()=>{
  var topic=job.HotspotTopics.Count==0?null:topics.SelectedItem as string;
  bool custom=modes.SelectedIndex==1;
  var turns=custom?job.HotspotReports.Where(report=>report.CustomQuestion).ToList():
   job.HotspotReports.Where(report=>!report.CustomQuestion&&report.Kind!=""&&report.Topic==topic).Reverse().Take(1).ToList();
  shown=turns.LastOrDefault();
  result.Children.Clear();
  copy.IsEnabled=trends.IsEnabled=shown!=null;
  updateInput();
  status.Text=shown!=null?"上次查询 · "+shown.CheckedOn:
   custom?"可以接着上一个问题追问。":topic==null?"可以提取纪要主题，也可以直接自由提问。":"选好主题后点击「提问并查询」。";
  if(shown==null)return;
  FrameworkElement lastQuestion=null;
  foreach(var turn in turns){
   lastQuestion=HotspotQuestionBubble(turn.Topic,turn.CustomQuestion);
   result.Children.Add(lastQuestion);
   result.Children.Add(HotspotReply(turn,open));
  }
  scrollTo(lastQuestion);
 };
 Action bindTopics=()=>{
  bool ready=job.HotspotTopics.Count>0;
  topics.ItemsSource=ready?job.HotspotTopics.Select(topic=>topic.Title).ToArray():new[]{"尚未提取主题"};
  topics.SelectedIndex=0;
  topics.IsEnabled=ready&&active==null;
  discover.Content=ready?"重新提取":"提取搜索主题";
  show();
 };
 Func<Func<Deep,CancellationToken,System.Threading.Tasks.Task>,System.Threading.Tasks.Task> operate=async action=>{
  if(active!=null)return;
  var cancel=new CancellationTokenSource();active=cancel;
  modes.IsEnabled=false;close.Content="取消";
  updateInput();
  try{
   using(var api=new Deep(prefs,cancel.Token))await action(api,cancel.Token);
  }catch(OperationCanceledException){status.Text="已取消。";}
  catch(Exception error){status.Text="追踪失败："+error.Message;}
  finally{
   active=null;cancel.Dispose();
   modes.IsEnabled=true;close.Content="关闭";
   updateInput();
  }
 };
 topics.SelectionChanged+=(s,e)=>show();
 modes.SelectionChanged+=(s,e)=>{if(e.Source==modes)show();};
 question.TextChanged+=(s,e)=>updateInput();
 trends.Click+=(s,e)=>{if(shown!=null)open(Hotspots.TrendsUrl(shown.Query));};
 copy.Click+=(s,e)=>{if(shown!=null){Clipboard.SetText(shown.Render(true));status.Text="已复制回答和来源。";}};
 Func<System.Threading.Tasks.Task> discoverTopics=()=>operate(async(api,ct)=>{
  status.Text="正在从整份纪要提取搜索主题…";
  var found=await Hotspots.Discover(job,api,ct);
  ct.ThrowIfCancellationRequested();
  if(found.Count==0){status.Text="没有提取出可公开查询的主题，点击「提取搜索主题」重试。";return;}
  if(!demo)Local.SaveHotspots(job,found,null);
  job.HotspotTopics=found;
  if(current!=null&&current.Id==job.Id)current.HotspotTopics=found;
  bindTopics();
  status.Text="已提取 "+found.Count+" 个主题。选一个向 Agent 提问。";
 });
 discover.Click+=async(s,e)=>await discoverTopics();
 Func<HotspotTopic,System.Threading.Tasks.Task> lookup=topic=>operate(async(api,ct)=>{
   var pending=HotspotQuestionBubble(topic.Title,topic.CustomQuestion);
   result.Children.Add(pending);
   scrollTo(pending);
   HotspotReport report;
   try{report=await Hotspots.Run(topic,api,DateTime.Today,message=>status.Text=message,ct,job);}
   finally{result.Children.Remove(pending);}
   ct.ThrowIfCancellationRequested();
   var reports=job.HotspotReports.Where(item=>topic.CustomQuestion||item.Kind==""||item.CustomQuestion||
    !string.Equals(item.Topic,topic.Title,StringComparison.OrdinalIgnoreCase)).Concat(new[]{report}).ToList();
   if(!demo)Local.SaveHotspots(job,null,reports);
   job.HotspotReports=reports;
   if(current!=null&&current.Id==job.Id)current.HotspotReports=reports;
   if(topic.CustomQuestion)question.Clear();
   show();
   status.Text=demo?"示例查询已完成。":"查询完成，已保存到对应会议记录。";
 });
 run.Click+=async(s,e)=>{
  if(job.HotspotTopics.Count==0||topics.SelectedIndex<0)return;
  await lookup(job.HotspotTopics[topics.SelectedIndex]);
 };
 Func<System.Threading.Tasks.Task> send=async()=>{
  var topic=Hotspots.FromQuestion(question.Text);
  if(topic!=null&&active==null)await lookup(topic);
 };
 ask.Click+=async(s,e)=>await send();
 question.PreviewKeyDown+=async(s,e)=>{
  if(e.Key!=Key.Enter||Keyboard.Modifiers!=ModifierKeys.Control)return;
  e.Handled=true;await send();
 };
 close.Click+=(s,e)=>{if(active==null)dialog.Close();else active.Cancel();};
 dialog.Closed+=(s,e)=>{if(active!=null)active.Cancel();};
 bindTopics();
 EventHandler onRendered=null;
 onRendered=async(s,e)=>{
  dialog.ContentRendered-=onRendered;
  if(modes.SelectedIndex==0&&job.HotspotTopics.Count==0)await discoverTopics();
 };
 dialog.ContentRendered+=onRendered;
 ShowTool(key,dialog);
 }

 Border HotspotQuestionBubble(string text,bool custom){
  var question=new TextBlock{Text=(custom?"你":"纪要主题")+"\n"+text,FontSize=15,
   FontWeight=FontWeights.SemiBold,Foreground=Ink,TextWrapping=TextWrapping.Wrap};
  return new Border{Child=question,HorizontalAlignment=HorizontalAlignment.Right,MinWidth=145,MaxWidth=500,
   Margin=new Thickness(35,6,0,7),Padding=new Thickness(13,9,13,9),CornerRadius=new CornerRadius(10),
   Background=Tinted};
 }

 Border HotspotReply(HotspotReport report,Action<string> open){
  var card=new StackPanel();
  Action<string> heading=label=>card.Children.Add(new TextBlock{Text=label,FontSize=15,FontWeight=FontWeights.SemiBold,
   Foreground=Ink,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,0)});
  Action<IEnumerable<HotspotSource>> showSources=sources=>{
   foreach(var item in sources){
    var link=new TextBlock{Text=item.Title+(item.Date==""?"":"  ·  "+item.Date),TextWrapping=TextWrapping.Wrap,
     TextDecorations=TextDecorations.Underline};
    var button=new Button{Content=link,Foreground=Ink,HorizontalAlignment=HorizontalAlignment.Stretch,
     HorizontalContentAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,4),ToolTip=item.Url};
    string url=item.Url;
    button.Click+=(s,e)=>open(url);
    card.Children.Add(button);
   }
  };
  if(report.Explanation!=""){
   heading("Agent");
   var explanation=Caption(card,report.Explanation);
   explanation.FontSize=15;explanation.LineHeight=24;
  }
  foreach(var detail in report.DisplayAnswers()){
   heading(HotspotReport.FurtherQuestion(detail.Need));
   if(detail.Text!="")Caption(card,detail.Text);
   showSources(detail.Sources);
  }
  var remaining=report.ExplanationSources().ToList();
  if(remaining.Count>0){
   heading("如果你想核对这段回答");
   showSources(remaining);
  }
  if(report.SourceNote!="")Caption(card,report.SourceNote);
  return new Border{Child=card,Background=Paper,BorderBrush=LineColor,
   BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Padding=new Thickness(14,8,14,10),
   Margin=new Thickness(0,0,22,12)};
 }

 void VideoDialog(Job job){
 if(prefs.Key==""){Config(()=>{if(current==job)VideoDialog(job);});return;}
 string key="video:"+job.Id;
 if(ActivateTool(key))return;
 var pane=new StackPanel();
 var dialog=ToolWindow("生成竖屏视频",pane,650);
 Caption(pane,"选一个会议议题。脚本和配音使用已配置的 DeepSeek，视频在本机合成。");
 var topics=TopicPicker(job);
 pane.Children.Add(topics);
 var preview=Edit(pane,"",280);preview.IsReadOnly=true;preview.Margin=new Thickness(0,10,0,0);
 var status=Caption(pane,"先生成脚本，再检查每幕画面文字和旁白。");
 var actions=Actions(pane);
 var selectEncoder=Act(actions,"选择 FFmpeg");
 var generate=Act(actions,"生成脚本");
 var export=Act(actions,"导出 MP4",true);export.IsEnabled=false;
 var close=Act(actions,"关闭");
 VideoPlan plan=null;
 string encoder=Video.FindEncoder();
 CancellationTokenSource active=null;
 Action refresh=()=>{
  bool idle=active==null;
  topics.IsEnabled=generate.IsEnabled=selectEncoder.IsEnabled=idle;
  export.IsEnabled=idle&&plan!=null;
  close.Content=idle?"关闭":"取消处理";
 };
 topics.SelectionChanged+=(s,e)=>{
  plan=null;preview.Clear();export.IsEnabled=false;status.Text="点击「生成脚本」，预览这个议题的视频。";
 };
 selectEncoder.Click+=(s,e)=>{
  var picker=new Microsoft.Win32.OpenFileDialog{Title="选择已安装的 ffmpeg.exe",
   Filter="FFmpeg 程序|ffmpeg.exe",CheckFileExists=true};
  if(picker.ShowDialog(dialog)==true){encoder=picker.FileName;status.Text="已选择 FFmpeg。";}
 };
 generate.Click+=async(s,e)=>{
  if(topics.SelectedIndex<0||active!=null)return;
  var topic=job.Notes.Topics[topics.SelectedIndex];
  var cancel=new CancellationTokenSource();active=cancel;refresh();
  status.Text="正在生成脚本…";
  try{
   using(var api=new Deep(prefs,cancel.Token))plan=await Video.Plan(job,topic,api,cancel.Token);
   preview.Text=plan.Preview();status.Text="脚本已生成。确认内容后可导出有声视频。";
  }catch(OperationCanceledException){status.Text="已取消。";}
  catch(Exception error){status.Text=error.Message;}
  finally{active=null;cancel.Dispose();refresh();}
 };
 export.Click+=async(s,e)=>{
  if(plan==null||active!=null)return;
  if(!File.Exists(encoder))encoder=Video.FindEncoder();
  if(encoder==""){
   status.Text="首次导出需要 FFmpeg。安装后点「选择 FFmpeg」，或重启会忆自动查找。";
   var answer=MessageBox.Show(dialog,"需要安装 FFmpeg 才能导出 MP4。打开 FFmpeg 下载页？","会忆",MessageBoxButton.YesNo);
   if(answer==MessageBoxResult.Yes)Process.Start(new ProcessStartInfo("https://ffmpeg.org/download.html#build-windows"){UseShellExecute=true});
   return;
  }
  var output=new Microsoft.Win32.SaveFileDialog{Filter="MP4 视频|*.mp4",DefaultExt=".mp4",
   FileName=Regex.Replace(plan.Title,@"[\\/:*?""<>|]","_").TrimEnd('.',' '),AddExtension=true,OverwritePrompt=true};
  if(output.ShowDialog(dialog)!=true)return;
  var script=plan;var destination=output.FileName;var ffmpeg=encoder;
  var cancel=new CancellationTokenSource();active=cancel;refresh();
  status.Text="正在准备配音…";
  IProgress<string> progress=new Progress<string>(message=>status.Text=message);
  try{
   using(var api=new Deep(prefs,cancel.Token))
   await System.Threading.Tasks.Task.Run(()=>Video.Export(script,ffmpeg,destination,api.Speak,progress.Report,cancel.Token),cancel.Token);
   status.Text="已导出 "+destination;
   Notify("视频已保存："+destination);
  }catch(OperationCanceledException){status.Text="已取消导出。";}
  catch(Exception error){status.Text=error.Message;}
  finally{active=null;cancel.Dispose();refresh();}
 };
 close.Click+=(s,e)=>{if(active==null)dialog.Close();else active.Cancel();};
 dialog.Closed+=(s,e)=>{if(active!=null)active.Cancel();};
 ShowTool(key,dialog);
 }

 void EditMarkdown(Job job,bool demo){
  if(ActivateTool("markdown")||!FlushCards()||running!=null||exporting)return;
  var images=new Dictionary<string,BitmapImage>(StringComparer.OrdinalIgnoreCase);
  string saved;
  try{saved=Markdown.InitialText(job,(name,bytes)=>images[name]=ReadPicture(bytes));}
  catch(Exception error){Error("无法加载成稿配图。\n"+error.Message);return;}
  int cards=images.Keys.Count(name=>name.StartsWith("图文卡-",StringComparison.Ordinal));
  var window=new Window{Title=job.Medium=="微信公众号"?"会忆 · 公众号 Markdown 编辑":"会忆 · Markdown 编辑",Owner=w,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Width=Math.Min(1100,SystemParameters.WorkArea.Width),Height=Math.Min(760,SystemParameters.WorkArea.Height),
   MinWidth=640,MinHeight=420,Background=PanelFill,FontFamily=w.FontFamily,Resources=w.Resources};
  var grid=new Grid{Margin=new Thickness(20)};
  window.Content=grid;
  grid.RowDefinitions.Add(new RowDefinition());
  grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=220});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(12)});
  grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=220});
  var source=new TextBox{Text=saved,AcceptsReturn=true,AcceptsTab=true,TextWrapping=TextWrapping.Wrap,
   FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),FontSize=14,Padding=new Thickness(13,8,13,8),
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Paper,BorderThickness=new Thickness(0)};
  System.Windows.Automation.AutomationProperties.SetName(source,"Markdown 源文");
  var preview=new RichTextBox{IsReadOnly=true,IsDocumentEnabled=true,BorderThickness=new Thickness(0),
   VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Paper};
  System.Windows.Automation.AutomationProperties.SetName(preview,"成稿预览");
  AddMarkdownPane(grid,0,"Markdown 源文",source);
  AddMarkdownPane(grid,2,"成稿预览",preview);
  var splitter=new GridSplitter{Width=12,HorizontalAlignment=HorizontalAlignment.Stretch,
   Background=Brushes.Transparent,ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext};
  Grid.SetColumn(splitter,1);grid.Children.Add(splitter);
  var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
  Grid.SetRow(footer,1);Grid.SetColumnSpan(footer,3);grid.Children.Add(footer);
  var buttons=new StackPanel{Orientation=Orientation.Horizontal};
  DockPanel.SetDock(buttons,Dock.Right);footer.Children.Add(buttons);
  var close=Act(buttons,"关闭");
  var save=Act(buttons,demo?"应用到示例":"保存修改",true);
  var status=new TextBlock{Text=cards==0?"编辑图片引用可以移动配图。":"移动图片引用可调整图文卡位置，未插入的卡片显示在文末。",Foreground=DimInk,
   VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
  footer.Children.Add(status);
  Action render=()=>{
   double offset=preview.VerticalOffset;
   preview.Document=MarkdownPreview(Markdown.WithCardImages(source.Text,cards),images);
   preview.ScrollToVerticalOffset(offset);
  };
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
  timer.Tick+=(s,e)=>{timer.Stop();render();};
  source.TextChanged+=(s,e)=>{
   status.Text=source.Text==saved?"已保存":"有未保存的修改";
   save.IsEnabled=source.Text!=saved&&!string.IsNullOrWhiteSpace(source.Text);
   timer.Stop();timer.Start();
  };
  save.IsEnabled=false;
  Action apply=()=>{
   if(!save.IsEnabled)return;
   string prior=job.EditedMarkdown;
   job.EditedMarkdown=source.Text;
   try{if(!demo)Local.SaveMeeting(job);}
   catch(Exception error){job.EditedMarkdown=prior;status.Text="保存失败："+error.Message;return;}
   saved=source.Text;save.IsEnabled=false;
   status.Text=demo?"已应用到本次示例。":"已保存，导出时会使用这个版本。";
   if(current==job)View(job,demo);
  };
  save.Click+=(s,e)=>apply();
  close.Click+=(s,e)=>window.Close();
  window.PreviewKeyDown+=(s,e)=>{
   if(e.Key==Key.S&&Keyboard.Modifiers==ModifierKeys.Control){e.Handled=true;apply();}
  };
  window.Closing+=(s,e)=>{
   if(source.Text!=saved&&MessageBox.Show(window,"关闭并舍弃尚未保存的修改？","会忆",
    MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)e.Cancel=true;
  };
  window.Closed+=(s,e)=>timer.Stop();
  render();
  window.Foreground=Ink;
  var host=(FrameworkElement)w.Content;
  host.IsEnabled=false;
  window.Closed+=(s,e)=>host.IsEnabled=true;
  try{ShowTool("markdown",window);}catch{host.IsEnabled=true;throw;}
 }

 void AddMarkdownPane(Grid grid,int column,string label,UIElement area){
  var pane=new DockPanel{Background=Paper};
  var heading=new TextBlock{Text=label,Padding=new Thickness(14,9,14,9),Foreground=Ink,
   Background=PanelFill,FontWeight=FontWeights.SemiBold};
  DockPanel.SetDock(heading,Dock.Top);pane.Children.Add(heading);pane.Children.Add(area);
  var border=new Border{BorderBrush=LineColor,BorderThickness=new Thickness(1),Child=pane};
  Grid.SetColumn(border,column);grid.Children.Add(border);
 }

 FlowDocument MarkdownPreview(string markdown,Dictionary<string,BitmapImage> images){
  var document=new FlowDocument{FontFamily=w.FontFamily,FontSize=15,PagePadding=new Thickness(20,12,20,15),
   Foreground=Ink};
  bool code=false;
  foreach(string source in Markdown.Lines(markdown)){
   string line=source.Trim();
   if(line.StartsWith("```",StringComparison.Ordinal)){code=!code;continue;}
   if(code){
    document.Blocks.Add(new Paragraph(new Run(source)){FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),
     Background=PanelFill,Margin=new Thickness(0),Padding=new Thickness(8,2,8,2)});
    continue;
   }
   if(line=="")continue;
   var image=Markdown.Picture.Match(line);
   if(image.Success){
    BitmapImage bitmap;
    if(images.TryGetValue(image.Groups[2].Value,out bitmap)){
     document.Blocks.Add(new BlockUIContainer(new Image{Source=bitmap,Stretch=Stretch.Uniform,
      MaxHeight=410,HorizontalAlignment=HorizontalAlignment.Left,ToolTip=image.Groups[1].Value})
      {Margin=new Thickness(0,5,0,12)});
    }else document.Blocks.Add(new Paragraph(new Run("图片不可用："+image.Groups[1].Value)));
    continue;
   }
   var heading=Markdown.Heading.Match(line);
   var bullet=Markdown.Bullet.Match(source);
   bool quote=line.StartsWith("> ",StringComparison.Ordinal);
   var block=new Paragraph{Margin=new Thickness(0,3,0,7),LineHeight=24};
   if(heading.Success){
    int level=heading.Groups[1].Length;
    block.FontSize=level==1?24:level==2?20:16;
    block.LineHeight=block.FontSize+9;block.FontWeight=FontWeights.Bold;
    block.Foreground=Ink;block.Margin=new Thickness(0,12,0,5);
    line=heading.Groups[2].Value;
   }else if(bullet.Success){
    block.Margin=new Thickness(13+Math.Min(5,bullet.Groups[1].Length)*8,0,0,4);
    string marker=bullet.Groups[2].Value;
    block.Inlines.Add(new Run(marker.Length==1?"•  ":marker+"  "));
    line=bullet.Groups[3].Value;
   }else if(quote){
    block.BorderBrush=LineColor;block.BorderThickness=new Thickness(3,0,0,0);
    block.Padding=new Thickness(9,0,0,0);line=line.Substring(2);
   }
   int cursor=0;
   foreach(Match item in Markdown.InlineFormat.Matches(line)){
    block.Inlines.Add(new Run(line.Substring(cursor,item.Index-cursor)));
    var run=new Run(Markdown.InlineText(item));
    if(item.Groups[2].Success)run.FontWeight=FontWeights.Bold;
    if(item.Groups[3].Success)run.FontStyle=FontStyles.Italic;
    if(item.Groups[4].Success)run.FontFamily=new FontFamily("Consolas, Microsoft YaHei UI");
    if(item.Groups[6].Success||item.Groups[7].Success){
     string url=item.Groups[6].Success?item.Groups[6].Value:item.Groups[7].Value;
     var link=new Hyperlink(run){ToolTip=url};
     link.Click+=(s,e)=>{
      try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
      catch(Exception error){Error(error.Message);}
     };
     block.Inlines.Add(link);
    }else block.Inlines.Add(run);
    cursor=item.Index+item.Length;
   }
   block.Inlines.Add(new Run(line.Substring(cursor)));
   document.Blocks.Add(block);
  }
  return document;
 }

 void Page(Job j,string kind,string text){
 bool pointsPage=kind=="要点";
 bool postPage=kind=="公众号成稿"||kind=="小红书发布稿"||kind=="发布配图";
 Show("RevisePanel",postPage&&PublicationMode(j)&&!example);
 T("RevisionStatus").Text=j.Medium=="小红书图文"?"例如：给第二张卡补充会议中提到的具体案例。":"例如：把开头改得更直接，第二节换成对应的实景照片。";
 selectedWeChat=null;
 selected=kind=="总结"?j.SummaryDocument():text;
 B("Copy").Content="复制";
 if(kind=="公众号成稿"){
  selected=j.Post.Body;selectedWeChat=j;B("Copy").Content="复制排版图文";
 }else if(kind=="小红书发布稿"){
  selected=j.Post.Title+"\n\n"+j.Post.Body;B("Copy").Content="复制发布文案";
 }
 var r=F<RichTextBox>("Reader");r.IsDocumentEnabled=pointsPage;
 var p=F<StackPanel>("Images");p.Children.Clear();
 if(kind=="图文卡"){Show("Reader",false);Show("ContentScroll",false);Design(j,example);return;}
 bool picture=kind=="表格"||kind=="结构图"||kind=="发布配图";
 Show("Reader",!picture);Show("ContentScroll",picture);
 if(picture){
 foreach(byte[] data in kind=="结构图"&&j.Nodes.Count==0?Enumerable.Empty<byte[]>():Flow.Pictures(j,kind)){
 p.Children.Add(new Image{Source=ReadPicture(data),Stretch=Stretch.Uniform,MaxWidth=kind=="发布配图"&&j.Medium=="小红书图文"?480:1500,Margin=new Thickness(0,5,0,10)});}
 if(kind=="发布配图"&&j.Medium=="微信公众号"){
  if(!string.IsNullOrWhiteSpace(j.Post.PhotoStatus))Caption(p,j.Post.PhotoStatus);
  foreach(var photo in j.Post.Photos)AddArticlePhoto(p,photo);
 }
 if(kind=="结构图"&&j.Prompt!="")Caption(p,"绘图提示词   "+j.Prompt);
 if(p.Children.Count==0)Caption(p,text);
 F<ScrollViewer>("ContentScroll").ScrollToTop();return;
 }
 var doc=new FlowDocument{FontFamily=w.FontFamily,FontSize=15,PagePadding=new Thickness(16,8,16,15),Foreground=Ink};
 bool editedPage=Markdown.EditsResearchArticle(j)?kind=="文章":
  kind=="总结"||kind=="公众号成稿"||kind=="小红书发布稿"||kind=="知乎长文";
 if(j.EditedMarkdown!=null&&editedPage){
  var assets=new Dictionary<string,BitmapImage>(StringComparer.OrdinalIgnoreCase);
  selected=Markdown.InitialText(j,(name,bytes)=>assets[name]=ReadPicture(bytes));
  r.IsDocumentEnabled=true;
  r.Document=MarkdownPreview(selected,assets);r.ScrollToHome();return;
 }
 if(pointsPage){
 AddPointsPage(doc,j);
 r.Document=doc;r.ScrollToHome();return;
 }
 if(kind=="总结")text=Job.ClearPointReferences(text);
 if(kind=="总结"&&j.Notes!=null){
 AddMeetingHighlights(doc,j);
 text=j.Notes.Render(j.MeetingPoints,false,topic=>"\u001e"+j.Notes.Topics.IndexOf(topic));
 }
 bool wechat=kind=="公众号成稿";
 if(wechat){
  AddReaderLine(doc.Blocks,"# "+j.Post.Title,false);
  if(j.Post.Digest!="")AddReaderLine(doc.Blocks,"**摘要**　"+j.Post.Digest,false);
  text=j.Post.Body;
 }
 var placements=wechat?ArticlePhotos.Placements(text,j.Post.Photos):null;
 var lines=text.Replace("\r","").Split('\n');
 for(int i=0;i<lines.Length;i++){
 var line=lines[i];
 int topicIndex;
 if(kind=="总结"&&j.Notes!=null&&line.StartsWith("\u001e",StringComparison.Ordinal)&&
 int.TryParse(line.Substring(1),out topicIndex)&&topicIndex>=0&&topicIndex<j.Notes.Topics.Count){
 AddTopicPictures(doc,j,j.Notes.Topics[topicIndex]);continue;
 }
 if(line.Trim()!="")AddReaderLine(doc.Blocks,line,kind=="总结");
 int photoIndex;
 if(placements!=null&&placements.TryGetValue(i,out photoIndex)){
  var card=new StackPanel{Margin=new Thickness(0,4,0,12)};
  AddArticlePhoto(card,j.Post.Photos[photoIndex],false);doc.Blocks.Add(new BlockUIContainer(card));
 }
 }
 r.Document=doc;r.ScrollToHome();
 }

 void AddArticlePhoto(StackPanel panel,ArticlePhoto photo,bool showHeading=true){
  if(showHeading)Caption(panel,photo.Heading);
  try{panel.Children.Add(new Image{Source=ReadPicture(photo.Bytes()),MaxWidth=640,MaxHeight=370,
   Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Left});}
  catch(ArgumentException){Caption(panel,"此图片无法预览，导出目录中有来源信息。");}
  catch(NotSupportedException){Caption(panel,"此图片无法预览，导出目录中有来源信息。");}
  catch(FileFormatException){Caption(panel,"此图片无法预览，导出目录中有来源信息。");}
  Caption(panel,photo.Credit);
 }

 void AddPointsPage(FlowDocument document,Job job){
 var body=new Section();
 var toggle=new CheckBox{Content="显示原文依据",Foreground=DimInk,FontSize=13,
 Margin=new Thickness(0,4,0,7)};
 Action render=()=>{
  selected=job.PointsDocument(toggle.IsChecked==true);
  body.Blocks.Clear();
  foreach(var line in selected.Replace("\r","").Split('\n'))
   if(line.Trim()!="")AddReaderLine(body.Blocks,line,true,true);
 };
 toggle.Click+=(sender,args)=>render();
 if(job.PointsDocument(true)!=job.PointsDocument(false))
  document.Blocks.Add(new BlockUIContainer(toggle));
 document.Blocks.Add(body);
 render();
 }

 static BitmapImage ReadPicture(byte[] data){
 var image=new BitmapImage();
 using(var stream=new MemoryStream(data)){
 image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;
 image.DecodePixelWidth=1400;image.EndInit();image.Freeze();
 }
 return image;
 }

 void AddTopicPictures(FlowDocument document,Job job,MeetingTopic topic){
 var box=new StackPanel{Margin=new Thickness(0,5,0,3)};
 string title=topic.Title+(job.Notes.TopicUsesTable(topic,job.MeetingPoints)?"梳理表":"脑图");
 foreach(var data in Flow.TopicPictures(job,topic))
 box.Children.Add(new Image{Source=ReadPicture(data),MaxWidth=690,Stretch=Stretch.Uniform,
 HorizontalAlignment=HorizontalAlignment.Center,ToolTip=title,Margin=new Thickness(0,0,0,5)});
 if(box.Children.Count==0)return;
 box.Children.Add(new TextBlock{Text=title,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,
 Foreground=DimInk,FontSize=12,Margin=new Thickness(0,1,0,4)});
 document.Blocks.Add(new BlockUIContainer(box){Margin=new Thickness(12,5,0,14)});
 }

 void AddReaderLine(BlockCollection blocks,string line,bool organized,bool pointsPage=false){
 var heading=Regex.Match(line,@"^#{1,6}\s+");
 var bullet=Regex.Match(line,@"^(\s*)[-*]\s+");
 string text=line.Substring(Math.Max(heading.Length,bullet.Length));
 var paragraph=new Paragraph{LineHeight=25,Margin=new Thickness(0,3,0,5)};
 if(heading.Success){
 bool major=heading.Length<=3;
 paragraph.FontSize=major?20:16;paragraph.FontWeight=FontWeights.Bold;
 paragraph.Foreground=Ink;paragraph.LineHeight=major?32:26;
 paragraph.Margin=new Thickness(major?0:20,major?19:7,0,major?4:3);
 if(pointsPage&&major){
 paragraph.Background=PanelFill;paragraph.Padding=new Thickness(10,3,8,3);
 paragraph.Margin=new Thickness(0,19,0,6);
 }
 if(pointsPage&&!major)paragraph.Margin=new Thickness(22,10,0,3);
 if(organized)paragraph.Inlines.Add(new Run(major?"●  ":"○  "){Foreground=major?Ink:DimInk,FontSize=major?12:13});
 }else if(organized&&bullet.Success){
 bool nested=bullet.Groups[1].Length>0;
 paragraph.Margin=new Thickness(nested?56:43,2,0,5);paragraph.TextIndent=-13;
 if(nested){paragraph.FontSize=13;paragraph.LineHeight=22;paragraph.Foreground=DimInk;}
 paragraph.Inlines.Add(new Run(nested?"·  ":"▪  "){Foreground=Ink});
 }else if(bullet.Success)paragraph.Inlines.Add(new Run("•   "));
 var parts=text.Split(new[]{"**"},StringSplitOptions.None);
 for(int i=0;i<parts.Length;i++)paragraph.Inlines.Add(new Run(parts[i]){FontWeight=i%2==1?FontWeights.Bold:paragraph.FontWeight});
 blocks.Add(paragraph);
 }
 void AddMeetingHighlights(FlowDocument document,Job job){
 var highlights=job.Notes.Highlights(job.MeetingPoints).ToList();
 if(highlights.Count==0)return;
 document.Blocks.Add(new Paragraph(new Run("会议速览")){FontSize=20,FontWeight=FontWeights.Bold,
 Foreground=Ink,Margin=new Thickness(0,4,0,9)});

 for(int start=0;start<highlights.Count;start+=2){
 var row=new Grid{Margin=new Thickness(0,0,0,8)};
 int count=Math.Min(2,highlights.Count-start);
 for(int col=0;col<count;col++){
 row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
 var entry=highlights[start+col];var content=new StackPanel();
 var accent=col==0?Ink:DimInk;
 content.Children.Add(new TextBlock{Text=entry.Key,Foreground=accent,FontWeight=FontWeights.Bold,
 FontSize=15,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,5)});
 foreach(var line in entry.Value)
 content.Children.Add(new TextBlock{Text="• "+line,FontSize=13,Foreground=Ink,
 TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,1)});
 var card=new Border{Child=content,Background=PanelFill,BorderBrush=accent,
 BorderThickness=new Thickness(0,2,0,0),CornerRadius=new CornerRadius(6),Padding=new Thickness(11,8,11,9),
 Margin=new Thickness(0,0,count==2&&col==0?7:0,0)};
 Grid.SetColumn(card,col);row.Children.Add(card);
 }
 document.Blocks.Add(new BlockUIContainer(row){Margin=new Thickness(0)});
 }
 }
 static Job Example(){
 var j=new Job{Title="校园读书会 · 活动筹备",Done=true,Topic="校园读书会",MapTitle="读书会筹备",Original="小林：嗯，周六下午三点在图书馆二楼办读书会吧，先招 24 人。我周三之前发报名表。\n小满：同意，我来联系场地，周四回复。大家各带一本书，每人分享三分钟。预算还没定。\n小林：好，那就这样。"};
 j.Raw=j.Original;j.Clean=j.Raw.Replace("嗯，","");
 j.MeetingPoints=new List<MeetingPoint>{
 new MeetingPoint{Id=1,Topic="活动安排",Kind="决议",Text="周六下午三点举办读书会，首场招募 24 人。",Evidence="周六下午三点在图书馆二楼办读书会吧，先招 24 人。"},
 new MeetingPoint{Id=2,Topic="报名与场地",Kind="任务",Text="发布报名表。",Owner="小林",Deadline="周三之前",Evidence="小林：嗯，周六下午三点在图书馆二楼办读书会吧，先招 24 人。我周三之前发报名表。"},
 new MeetingPoint{Id=3,Topic="报名与场地",Kind="任务",Text="联系场地并反馈确认结果。",Owner="小满",Deadline="周四",Evidence="小满：同意，我来联系场地，周四回复。"},
 new MeetingPoint{Id=4,Topic="活动安排",Kind="待确认",Text="活动预算待定。",Evidence="预算还没定。"}
 };
 j.Notes=new MeetingNotes{Title=j.Title,Overview="会议确定了读书会的时间和人数，安排了报名与场地对接。",
 Decisions=new List<int>{1},Actions=new List<int>{2,3},Chapters=new List<MeetingSection>{
 new MeetingSection{Title="确定读书会时间与人数",Summary="活动定在周六下午三点，首场招募 24 人。",Ids=new List<int>{1}},
 new MeetingSection{Title="推进报名与场地确认",Summary="先准备报名表，同时联系图书馆确认场地。",Ids=new List<int>{2,3}}
 },Topics=new List<MeetingTopic>{
 new MeetingTopic{Title="读书会时间与人数",Sections=new List<MeetingSection>{
 new MeetingSection{Title="首场报名限 24 人",Ids=new List<int>{1}},new MeetingSection{Title="活动预算待定",Ids=new List<int>{4}}}},
 new MeetingTopic{Title="报名与场地",Sections=new List<MeetingSection>{
 new MeetingSection{Title="报名表发布与场地确认",Ids=new List<int>{2,3}}}}
 }};
 j.Points=j.Notes.Render(j.MeetingPoints,true);j.Summary=j.Notes.Render(j.MeetingPoints,false);
 j.Tables="| 事项 | 负责人 | 截止时间 | 状态 |\n|---|---|---|---|\n| 发布报名表 | 小林 | 周三前 | 待执行 |\n| 反馈场地情况 | 小满 | 周四 | 待执行 |\n| 确认预算 | 未指定 | 未定 | 待确认 |";
 j.Nodes.Add(new[]{"报名","限 24 人，小林周三前发布报名表。"});j.Nodes.Add(new[]{"准备","图书馆二楼待小满确认，预算待定。"});j.Nodes.Add(new[]{"分享","周六下午三点开始，每人用三分钟分享一本书。"});
 j.Cards.Add(new[]{"带一本书来赴约","周六下午三点，带一本最近喜欢的书。给自己三分钟，讲讲你为什么把它带来。"});j.Cards.Add(new[]{"24 个名额，怎么参加？","留意小林发布的报名表。地点暂定图书馆二楼，请等周四的场地确认消息。"});
 j.Prompt="以读书会为中心，用三条分支展示报名、准备和分享，醒目标出待确认的事项。";return j;
 }
}
}
