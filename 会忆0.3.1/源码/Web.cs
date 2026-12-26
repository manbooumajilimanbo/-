using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Shiyan {
partial class Studio {
 Task ReadPlatform(){
  PlatformWindow(null);
  return Task.FromResult(0);
 }
 void PublishAssist(Job job){
  if(job==null||running!=null||exporting||!FlushCards())return;
  PlatformWindow(job);
 }
 Action<string,string> openShared;
 void PlatformWindow(Job job,string initialLink=null,string initialRequest=null){
  string key=job==null?"platform":"publish:"+job.Id;
  if(ActivateTool(key)){
   if(job==null&&initialLink!=null&&openShared!=null)openShared(initialLink,initialRequest??"");
   return;
  }
  bool red=job!=null&&job.Medium=="小红书图文",publish=job!=null,closed=false,requestLogin=false;
  var area=SystemParameters.WorkArea;
  var dlg=new Window{
   Owner=w,Title="会忆0.3.1  ·  公众号与小红书",WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Width=Math.Min(area.Width,1320),Height=Math.Min(area.Height,856),MinWidth=Math.Min(area.Width,860),
   MinHeight=Math.Min(area.Height,540),FontFamily=w.FontFamily,FontSize=14,Background=Paper,Foreground=Ink,
   Resources=w.Resources,UseLayoutRounding=true
  };
  var frame=new DockPanel{Margin=new Thickness(18,14,18,12)};
  dlg.Content=frame;
  var head=new DockPanel{Margin=new Thickness(0,0,0,11)};
  DockPanel.SetDock(head,Dock.Top);frame.Children.Add(head);
  var right=new StackPanel{Orientation=Orientation.Horizontal};
  DockPanel.SetDock(right,Dock.Right);head.Children.Add(right);
  var expand=Act(right,"展开网页");
  var external=Act(right,"在浏览器中打开");
  var mode=Act(right,publish?"切换到阅读":"切换到发布",true);
  var exit=Act(right,"退出会忆");
  exit.ToolTip="退出整个应用  ·  Ctrl + Shift + Q";
  exit.Click+=(s,e)=>w.Close();
  var left=new StackPanel{Orientation=Orientation.Horizontal};
  head.Children.Add(left);
  var heading=new TextBlock{Text=publish?"发布稿件":"平台阅读",FontSize=21,FontWeight=FontWeights.Bold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,18,0)};
  left.Children.Add(heading);
  var wx=Act(left,"微信公众号");var xhs=Act(left,"小红书");
  var info=new TextBlock{Text="正在启动内置浏览器…",TextWrapping=TextWrapping.Wrap,FontSize=13,Foreground=DimInk,Margin=new Thickness(3,9,0,0)};
  DockPanel.SetDock(info,Dock.Bottom);frame.Children.Add(info);
  var panel=new StackPanel{Margin=new Thickness(16,13,16,6)};
  var rail=new DockPanel();
  var submit=new StackPanel{Margin=new Thickness(16,0,16,14)};
  DockPanel.SetDock(submit,Dock.Bottom);rail.Children.Add(submit);
  rail.Children.Add(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  var side=new Border{Width=348,Background=PanelFill,CornerRadius=new CornerRadius(12),
   Margin=new Thickness(14,0,0,0),Child=rail};
  DockPanel.SetDock(side,Dock.Right);frame.Children.Add(side);
  expand.Click+=(s,e)=>{
   bool expanded=side.Visibility==Visibility.Visible;
   side.Visibility=Vis(!expanded);expand.Content=expanded?"显示稿件":"展开网页";
  };
  var page=new DockPanel();
  frame.Children.Add(page);
  var bar=new DockPanel{Margin=new Thickness(0,0,0,8)};
  DockPanel.SetDock(bar,Dock.Top);page.Children.Add(bar);
  var nav=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(-4,0,4,0)};
  DockPanel.SetDock(nav,Dock.Left);bar.Children.Add(nav);
  var back=Act(nav,"←");back.ToolTip="后退";
  var forward=Act(nav,"→");forward.ToolTip="前进";
  var refresh=Act(nav,"刷新");
  var open=Act(bar,"打开并读取");DockPanel.SetDock(open,Dock.Right);
  var host=new TextBlock{Text="",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0),Foreground=DimInk};
  var url=new TextBox{Background=PanelFill,Foreground=Ink,BorderBrush=LineColor,BorderThickness=new Thickness(1),
   Padding=new Thickness(9,4,8,4),TextWrapping=TextWrapping.NoWrap,VerticalContentAlignment=VerticalAlignment.Center,
   VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,MaxLength=10000};
  var hint=new TextBlock{Text="粘贴公众号文章链接或小红书分享文字",Margin=new Thickness(11,0,2,0),IsHitTestVisible=false,
    VerticalAlignment=VerticalAlignment.Center,Foreground=DimInk,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=13};
  var address=new Grid();
  bar.Children.Add(address);address.Children.Add(host);address.Children.Add(url);address.Children.Add(hint);
  url.TextChanged+=(s,e)=>hint.Visibility=Vis(!publish&&url.Text.Length==0);
  var browser=new WebView2{
   CreationProperties=new CoreWebView2CreationProperties{UserDataFolder=Path.Combine(Local.Root,"浏览器数据")}
  };
  var preview=new Border{BorderBrush=LineColor,BorderThickness=new Thickness(1),Child=browser};
  page.Children.Add(preview);
  var intro=new TextBlock{FontWeight=FontWeights.Bold,FontSize=16};
  panel.Children.Add(intro);
  var help=Caption(panel,"");help.Margin=new Thickness(0,5,0,10);
  var pick=Act(panel,"读取正文或选中的段落",true);pick.Margin=new Thickness(0,0,0,3);
  var ocr=Act(panel,"识别当前配图");ocr.Margin=new Thickness(0,2,0,0);ocr.ToolTip="只在本机识别左侧正在显示的小红书配图，文字追加到正文框。";
  var initial=Workspace.Manuscript(job);
  Caption(panel,"标题");
  var title=Edit(panel,initial[0]);title.TextWrapping=TextWrapping.NoWrap;
  var count=Caption(panel,"正文");
  var body=Edit(panel,initial[1],175);body.AcceptsReturn=true;
  title.Name="ArticleTitle";body.Name="ArticleBody";url.Name="ArticleUrl";info.Name="ArticleStatus";
  body.ToolTip="粘贴正文，或粘贴分享链接后点下方按钮读取原文";
  Action recount=()=>count.Text="正文  ·  "+body.Text.Trim().Length.ToString("N0")+" 字";
  body.TextChanged+=(s,e)=>recount();recount();
  var readPanel=new StackPanel();panel.Children.Add(readPanel);
  Caption(readPanel,"整理方式");
  var output=new ComboBox{ItemsSource=new[]{"只做总结","深度长文","微信公众号","小红书图文"},SelectedIndex=0,Height=36,Padding=new Thickness(8)};
  readPanel.Children.Add(output);
  var limits=new StackPanel{Visibility=Visibility.Collapsed};
  readPanel.Children.Add(limits);
  var range=Caption(limits,"文章字数上限（300–12000）");
  var words=Edit(limits,"1800");
  output.SelectionChanged+=(s,e)=>{
   limits.Visibility=Vis(output.SelectedIndex>0);
   bool shortText=output.SelectedIndex==3;
   range.Text=shortText?"文章字数上限（500–900）":"文章字数上限（300–12000）";
   if(shortText)words.Text="800";
  };
  Caption(readPanel,"补充要求（可选）");
  var request=Edit(readPanel,"",56);request.Name="ArticleRequest";
  Caption(submit,"开始后将正文及要求发给 DeepSeek。");
  var run=Act(submit,"开始整理",true);run.Margin=new Thickness(0,4,0,0);
  run.Name="ProcessArticle";
  var writePanel=new StackPanel();panel.Children.Add(writePanel);
  var copyBar=new WrapPanel{Margin=new Thickness(-4,10,0,3)};writePanel.Children.Add(copyBar);
  var copyTitle=Act(copyBar,"复制标题");var copyBody=Act(copyBar,"复制正文");
  var images=Act(copyBar,"配图");images.Visibility=Vis(job!=null);
  var fill=Act(writePanel,"填入官方编辑器",true);fill.Margin=new Thickness(0,7,0,0);
  Caption(writePanel,"只填写空白栏。若官网布局变化，请复制后粘贴。图片需自行上传，检查预览后在官网确认发布。");
  dlg.SetResourceReference(Control.BackgroundProperty,"Paper");
  dlg.SetResourceReference(Control.ForegroundProperty,"Ink");
  side.SetResourceReference(Border.BackgroundProperty,"PanelFill");
  preview.SetResourceReference(Border.BorderBrushProperty,"LineColor");
  foreach(var section in new[]{panel,submit,readPanel,limits,writePanel})
   foreach(var caption in section.Children.OfType<TextBlock>())
    if(caption!=intro)caption.SetResourceReference(TextBlock.ForegroundProperty,"DimInk");
  foreach(var caption in new[]{info,host,hint})caption.SetResourceReference(TextBlock.ForegroundProperty,"DimInk");
  foreach(var field in new[]{url,title,body,request,words}){
   field.SetResourceReference(Control.BackgroundProperty,field==url?"PanelFill":"Paper");
   field.SetResourceReference(Control.ForegroundProperty,"Ink");
   field.SetResourceReference(Control.BorderBrushProperty,"LineColor");
  }
  string source="",pending=Workspace.Start(red,publish);
  CoreWebView2 core=null;
  string fromInput=null,fromReq=null,readingLink="",expectedBody="",expectedTitle="";
  int generation=0,attemptNumber=0;
  ulong navigationId=0;
  bool reading=false,initialized=false,changing=false,recognizing=false;
  string reviewed=null;
  Func<bool> bodyLink=()=>body.Text!=reviewed&&Links.IsLinkInput(body.Text);
  Action state=()=>{
   bool link=bodyLink();
   run.IsEnabled=!reading&&!recognizing;
   run.Content=reading?"正在读取…":link?"读取链接正文": "开始整理";
   pick.IsEnabled=ocr.IsEnabled=!reading&&!recognizing;
   ocr.Content=recognizing?"正在本机识别…":"识别当前配图";
   if(link)count.Text="已识别分享链接  ·  先读取再整理";
  };
  body.TextChanged+=(s,e)=>{if(!changing){source="";if(reading){generation++;readingLink="";reading=false;info.Text="已保留你输入的内容，停止自动填入。";}}state();};
  Action stop=()=>{generation++;reading=false;readingLink="";state();};
  state();
  Action showMode=()=>{
   wx.SetResourceReference(Control.BackgroundProperty,!red?"AccentInk":"PanelFill");
   wx.SetResourceReference(Control.ForegroundProperty,!red?"AccentText":"Ink");
   xhs.SetResourceReference(Control.BackgroundProperty,red?"AccentInk":"PanelFill");
   xhs.SetResourceReference(Control.ForegroundProperty,red?"AccentText":"Ink");
   heading.Text=publish?"发布稿件":"平台阅读";mode.Content=publish?"切换到阅读":"切换到发布";
   intro.Text=publish?"检查发布稿":"核对原文";
   help.Text=publish?(red?"登录创作服务平台，选择「上传图文」，添加图片后再填写标题和正文。":"用有权限的微信扫码登录公众平台，选择「新的创作」里的「文章」。"):
    (red?"把笔记分享链接粘贴到上方或正文框。若官网提示登录或验证，请完成后再读取。":"在上方或正文框粘贴文章链接。也可以先打开文章，选中段落后点读取。");
   ocr.Visibility=Vis(!publish&&red);
   host.Visibility=writePanel.Visibility=Vis(publish);
   open.Visibility=url.Visibility=readPanel.Visibility=pick.Visibility=submit.Visibility=Vis(!publish);
   hint.Visibility=Vis(!publish&&url.Text.Length==0);
  };
  showMode();
  dlg.SizeChanged+=(s,e)=>body.Height=Math.Min(290,Math.Max(100,dlg.ActualHeight-685));
  browser.SizeChanged+=(s,e)=>{if(!closed&&core!=null)browser.ZoomFactor=Math.Min(1,Math.Max(.65,browser.ActualWidth/1040));};
  Action<string> navigate=value=>{
   Uri target;
   if(!Workspace.Official(value,out target))return;
   if(readingLink!=value)stop();
   pending=value;red=Workspace.IsRed(target);showMode();
   if(core==null){if(initialized)stop();info.Text=initialized?"内置浏览器不可用，请手动粘贴正文。":"正在启动内置浏览器…";return;}
   try{core.Navigate(value);}
   catch{stop();info.Text="页面暂时打开失败。请刷新或在浏览器中打开。";}
  };
  wx.Click+=(s,e)=>navigate(Workspace.Start(false,publish));
  xhs.Click+=(s,e)=>{requestLogin=!publish;navigate(Workspace.Start(true,publish));};
  mode.Click+=(s,e)=>{publish=!publish;url.Clear();navigate(Workspace.Start(red,publish));};
  external.Click+=(s,e)=>{
   string externalPage=publish?Workspace.Start(red,true):Workspace.SharedArticle(url.Text);
   if(externalPage=="")externalPage=Workspace.Start(red,publish);
   try{Process.Start(new ProcessStartInfo(externalPage){UseShellExecute=true});
    info.Text=publish?"请在外部浏览器登录，复制稿件到官方编辑器。":"请在外部浏览器打开文章，将正文复制到右侧。";}
   catch{info.Text="无法启动默认浏览器，请在系统设置中选择浏览器。";}
  };
  back.Click+=(s,e)=>{if(core!=null&&core.CanGoBack){stop();core.GoBack();}};
  forward.Click+=(s,e)=>{if(core!=null&&core.CanGoForward){stop();core.GoForward();}};
  refresh.Click+=(s,e)=>{if(core!=null)core.Reload();else info.Text="内置浏览器未启动，可使用「在浏览器中打开」。";};
  Action<string,string,bool> beginRead=(input,extra,home)=>{
   string link=Workspace.SharedArticle(input);
   if(link==""){info.Text="请每次粘贴一条小红书笔记或公众号文章的完整链接。普通网页可放到首页整理。";return;}
   bool existing=!String.IsNullOrWhiteSpace(body.Text)&&!bodyLink();
   if((existing||(home&&!String.IsNullOrWhiteSpace(request.Text)&&request.Text!=extra))&&
      MessageBox.Show(dlg,"读取新文章将替换右侧稿件。继续吗？","会忆",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   stop();requestLogin=false;publish=false;side.Visibility=Visibility.Visible;expand.Content="展开网页";
   if(home){
    fromInput=Box("Input").Text;fromReq=Box("Req").Text;
    request.Text=extra;output.SelectedIndex=0;
    if(draft.Medium!="对话纪要"&&output.Items.Contains(draft.Medium)){
     output.SelectedItem=draft.Medium;words.Text=draft.Target.ToString();
    }
   }else{
    fromInput=fromReq=null;request.Text=Links.Request(input,request.Text);
   }
   source="";url.Text=link;
   body.Clear();title.Clear();reviewed=null;
   expectedBody=body.Text;expectedTitle=title.Text;
   readingLink=link;reading=true;state();navigate(link);
   int attempt=++attemptNumber;
   var timeout=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
   timeout.Tick+=(sender,e)=>{
    timeout.Stop();
    if(!closed&&attempt==attemptNumber&&readingLink==link&&reading){
     stop();info.Text="读取超时，请检查网络或完成登录后再点读取。也可以直接粘贴正文。";
    }
   };
   timeout.Start();
  };
  if(job==null)openShared=(value,extra)=>beginRead(value,extra,true);
  open.Click+=(s,e)=>beginRead(url.Text,"",false);
  url.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
  Func<bool,Task> extract=async automatic=>{
   int id=++generation;
   string expected=readingLink;
   reading=true;state();
   info.Text="正在读取文章，等待正文显示…";
   try{
    string previous="";
    for(int i=0;i<(automatic?26:1);i++){
     if(i>0)await Task.Delay(320);
     if(closed||id!=generation)return;
     Uri link;
     if(core==null||!Workspace.Official(core.Source,out link)||!Workspace.IsArticle(link)){
      if(automatic&&i<6)continue;
      info.Text="请先在左侧登录或完成验证，打开具体笔记或文章，再点「读取正文或选中的段落」。";return;
     }
     if(automatic){
      var original=new Uri(expected);
      if(Workspace.IsRed(original)!=Workspace.IsRed(link)||
         (Workspace.IsArticle(original)&&Workspace.PublicSource(original)!=""&&Workspace.PublicSource(original)!=Workspace.PublicSource(link))){
       info.Text="当前页面与分享链接不一致。请确认打开的是目标文章，再手动读取。";return;
      }
     }
     var raw=await browser.ExecuteScriptAsync(Workspace.PickScript);
     if(closed||id!=generation)return;
     if(core.Source!=link.AbsoluteUri){previous="";continue;}
     var text=Local.Json().DeserializeObject(raw) as Dictionary<string,object>;
     string issue=text==null?"":Local.S(text,"issue");
     if(issue=="login"){info.Text="请在左侧官网完成登录或验证，打开笔记后再点「读取正文或选中的段落」。";return;}
     if(issue=="gone"){info.Text="文章可能已删除、转为私密或链接已失效。请检查分享链接。";return;}
     var content=text==null?"":Local.S(text,"body").Trim();
     if(content.Length>80000){info.Text="正文超过 8 万字。请在网页中选取需要的段落后再读取。";return;}
     if(content.Length==0||Links.OnlyLinks(content)){
      if(automatic&&i>=3&&issue=="image"){info.Text="这篇笔记以配图为主。请点「识别当前配图」提取文字，核对后再整理。";return;}
      previous="";continue;
     }
     if(automatic&&(i<2||content!=previous)){previous=content;continue;}
     if(automatic&&(body.Text!=expectedBody||title.Text!=expectedTitle)){
      info.Text="你已编辑稿件，未自动替换。可手动点击读取。";return;
     }
     if(!automatic&&!String.IsNullOrWhiteSpace(body.Text)&&!bodyLink()&&body.Text.Trim()!=content&&
      MessageBox.Show(dlg,"替换右侧现有的标题和正文？","读取正文",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
     source=Workspace.PublicSource(link);
     changing=true;
     try{
      title.Text=Links.Scrub(Local.S(text,"title").Trim());reviewed=Links.Scrub(content);body.Text=reviewed;body.ScrollToHome();
      url.Text=source;
     }finally{changing=false;}
     info.Text="已读取"+(object.Equals(text["picked"],true)?"所选段落":"正文")+"，共 "+body.Text.Length.ToString("N0")+" 字。请核对后再点「开始整理」。"+(content.Length<30&&red?"文字较少，可点「识别当前配图」补充内容。":"");
     return;
    }
    info.Text="未找到可见正文。请登录或展开全文再读取，小红书图片可点「识别当前配图」，视频可粘贴文字稿。";
   }catch{if(!closed&&id==generation)info.Text="未能读取当前页面。请打开原文后重试，或把正文复制到右侧。";}
   finally{if(!closed&&id==generation)stop();}
  };
  pick.Click+=async(s,e)=>{await extract(false);};
  ocr.Click+=async(s,e)=>{
   if(reading||recognizing||publish)return;
   Uri link;
   if(core==null||!Workspace.Official(core.Source,out link)||!Workspace.IsRed(link)||!Workspace.IsArticle(link)){
    info.Text="请先打开一篇小红书笔记，停在要识别的图片上。";return;
   }
   string startBody=body.Text;
   int id=generation;
   if(bodyLink()){info.Text="请先点「读取链接正文」打开目标笔记，再识别配图。";return;}
   recognizing=true;state();
   info.Text="正在用本机 Windows 识别当前图片，不保存截图。";
   try{
    string line=await NoteImage.Read(core,link);
    if(closed)return;
    if(publish||id!=generation||core.Source!=link.AbsoluteUri||body.Text!=startBody){
     info.Text="页面或正文已经改变，请重新识别。";return;
    }
    if(body.Text.Contains(line)){info.Text="这段文字已在正文中。请切换到下一张图片后再识别。";return;}
    string merged=(body.Text.Trim()+"\n\n"+line).Trim();
    if(merged.Length>80000){info.Text="加入文字后会超过 8 万字，请先删减正文。";return;}
    changing=true;
    try{
     if(body.Text.Trim()==""){source=Workspace.PublicSource(link);url.Text=source;}
     reviewed=merged;body.Text=merged;body.ScrollToEnd();
    }finally{changing=false;}
    info.Text="已在本机识别 "+line.Length+" 字并追加到正文。请校对文字，其他配图可切换后继续识别。";
   }catch(IOException err){if(!closed)info.Text=err.Message;}
   catch{if(!closed)info.Text="暂时无法识别图片，请检查 Windows 中文语言包，或手动粘贴文字。";}
   finally{if(!closed){recognizing=false;state();}}
  };
  run.Click+=async(s,e)=>{
   if(running!=null||exporting||mic!=null){info.Text="请先结束正在进行的整理、导出或录音。";return;}
   if(reading||recognizing)return;
   string article=body.Text.Trim();
   if(bodyLink()||Links.OnlyLinks(article)){beginRead(article,"",false);return;}
   if(article==""&&url.Text.Trim()!=""){beginRead(url.Text,"",false);return;}
   if(article==""&&Links.IsLinkInput(title.Text)){beginRead(title.Text,"",false);return;}
   article=Links.Scrub(article);
   if(article==""||article.Length>80000){info.Text="请先读取或粘贴正文，最多支持 8 万字。";body.Focus();return;}
   int target=1800;bool shortText=output.SelectedIndex==3;
   if(output.SelectedIndex>0&&(!int.TryParse(words.Text.Trim(),out target)||target<(shortText?500:300)||target>(shortText?900:12000))){
    info.Text=range.Text+"，请修改。";words.Focus();return;
   }
   if((Box("Input").Text.Length+Box("Req").Text.Length+draft.Paths.Count>0)&&
     (fromInput!=Box("Input").Text||fromReq!=Box("Req").Text||draft.Paths.Count!=0)&&
     MessageBox.Show(dlg,"用这篇文章替换主窗口里尚未整理的输入？","开始整理",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   string topic=Links.IsLinkInput(title.Text)?"":Links.Scrub(title.Text.Trim());if(topic=="")topic=Local.Cut(article.Split('\r','\n')[0],50);
   var next=new Job{Mode="平台文章",Original=article,SourceUrl=source,Title=Local.Cut(topic,36),Topic=Local.Cut(topic,100),
    Request=Links.Scrub(request.Text.Trim()),Target=target,Medium=(string)output.SelectedItem,ArtCount=output.SelectedIndex==0?0:3,MapEnabled=true};
   Reset(next);if(draft!=next)return;dlg.Close();await Go();
  };
  copyTitle.Click+=(s,e)=>{
   try{if(title.Text.Trim()==""){info.Text="请先填写标题。";return;}Clipboard.SetText(title.Text.Trim());info.Text="标题已复制。";}
   catch{info.Text="剪贴板暂不可用，请选中标题并手动复制。";}
  };
  copyBody.Click+=(s,e)=>{
   try{
    if(body.Text.Trim()==""){info.Text="请先填写正文。";return;}
    string html=null;
    if(!red&&job!=null&&job.Medium=="微信公众号"&&job.Post!=null&&body.Text==initial[1]){
     try{html=Writing.WeChatClipboard(job);}catch{}
    }
    CopyText(body.Text.Trim(),html);info.Text=html==null?"正文已复制，请在官网粘贴。":"已复制公众号排版正文，请在官网粘贴并检查图片。";
   }catch{info.Text="剪贴板暂不可用，请选中正文并手动复制。";}
  };
  images.Click+=async(s,e)=>{
   if(job==null||!FlushCards())return;
   images.IsEnabled=false;info.Text="正在准备发布配图…";
   try{
    var snapshot=Local.Json().Deserialize<Job>(Local.Json().Serialize(job));
    string folder=await Task.Run(()=>Workspace.Images(snapshot));
    if(closed)return;
    if(folder==null){info.Text="这条记录还没有配图。";return;}
    info.Text="已保存配图，可在官网选择上传。"+folder;OpenFolder(folder);
   }catch{info.Text="配图未保存，请检查磁盘空间后再试。";}
   finally{images.IsEnabled=true;}
  };
  fill.Click+=async(s,e)=>{
   fill.IsEnabled=false;
   try{
    Uri editor;
    if(core==null||!Workspace.Official(core.Source,out editor)||!Workspace.IsEditor(editor)){
     info.Text="请先在左侧官网登录，再进入新建文章或上传图文的编辑页面。";return;
    }
    if(string.IsNullOrWhiteSpace(body.Text)){info.Text="请先填写正文。";return;}
    string result=Local.Json().DeserializeObject(await browser.ExecuteScriptAsync(Workspace.FillScript(title.Text.Trim(),body.Text.Trim()))) as string;
    if(closed)return;
    info.Text=String.IsNullOrEmpty(result)?"未找到空白编辑栏。已有内容不会被覆盖，请用「复制标题」「复制正文」手动粘贴。":
     "已尝试填入"+result+"，请核对左侧页面、补齐其他内容并自行确认发布。";
   }catch{info.Text="官网暂不支持直接填写，请复制标题和正文到编辑器。";}
   finally{fill.IsEnabled=true;}
  };

  // The WebView must have a native parent before initialization. Keep the text editor usable on failure.
  #if CHECK
  dlg.ShowActivated=false;dlg.Opacity=0;dlg.ShowInTaskbar=false;
  #endif
  dlg.Closed+=(s,e)=>{closed=true;if(job==null)openShared=null;core=null;browser.Dispose();};
  dlg.ContentRendered+=async(s,e)=>{
   if(closed||core!=null)return;
   try{
    await browser.EnsureCoreWebView2Async();
    if(closed)return;
    core=browser.CoreWebView2;initialized=true;
    core.Settings.AreDevToolsEnabled=false;
    core.Settings.IsPasswordAutosaveEnabled=false;
    core.Settings.IsGeneralAutofillEnabled=false;
    core.Settings.IsWebMessageEnabled=false;
    core.Settings.AreHostObjectsAllowed=false;
    #if CHECK
    InstallPlatformFixtures(core);
    #endif
    core.NavigationStarting+=(sender,args)=>{
     Uri link;
     if(!Workspace.Official(args.Uri,out link)){stop();args.Cancel=true;info.Text="已停止跳转到非平台页面。";return;}
     navigationId=args.NavigationId;generation++;
     if(reading&&readingLink=="")stop();
     host.Text=link.Host;info.Text="正在打开  "+link.Host+" …";
    };
    core.NewWindowRequested+=(sender,args)=>{
     args.Handled=true;
     Uri link;
     if(!Workspace.Official(args.Uri,out link)){info.Text="新窗口不属于支持的官方页面。";return;}
     string target=link.AbsoluteUri;
     dlg.Dispatcher.BeginInvoke((Action)(()=>{if(!closed)navigate(target);}));
    };
    core.NavigationCompleted+=async(sender,args)=>{
     if(closed||args.NavigationId!=navigationId)return;
     if(args.WebErrorStatus==CoreWebView2WebErrorStatus.OperationCanceled){stop();info.Text="页面加载已中断，请重新打开分享链接。";return;}
     Uri link;
     if(!args.IsSuccess||args.HttpStatusCode>=400||!Workspace.Official(core.Source,out link)){
      stop();info.Text="官网加载失败，请刷新或使用「在浏览器中打开」。";return;
     }
     host.Text=link.Host;
     info.Text=link.Host+"  ·  "+(publish?"登录并打开新建稿件页后，可填写或粘贴稿件。提交由你确认。":"请打开有权阅读的公开文章或笔记。仅点击读取时提取正文。");
     if(!publish&&readingLink!=""){await extract(true);return;}
     if(requestLogin){
      requestLogin=false;
      if(!publish&&link.Host=="www.xiaohongshu.com"&&link.AbsolutePath=="/explore")
       try{await browser.ExecuteScriptAsync(Workspace.RedLoginScript);}catch{if(!closed)info.Text="请在小红书官网点击「登录」，再打开笔记。";}
     }
    };
    core.DownloadStarting+=(sender,args)=>{args.Cancel=true;info.Text="需下载平台文件时，请在系统浏览器中操作。";};
    browser.ZoomFactor=Math.Min(1,Math.Max(.7,browser.ActualWidth/1040));
    navigate(pending);
   }catch{
    if(closed)return;
    core=null;initialized=true;stop();
    preview.Child=new TextBlock{Text="无法启动内置浏览器\n\n请安装或修复 Microsoft Edge WebView2 运行时，再重新打开窗口。\n也可选择右上角「在浏览器中打开」，手动复制或粘贴。",TextWrapping=TextWrapping.Wrap,Foreground=DimInk,Margin=new Thickness(30),VerticalAlignment=VerticalAlignment.Center};
    info.Text="右侧仍可粘贴正文、开始整理或复制稿件。";
   }
  };
  if(initialLink!=null)beginRead(initialLink,initialRequest??"",true);
  ShowTool(key,dlg);
 }
 void ChoosePage(string kind){
  var tabs=F<WrapPanel>("Tabs");
  foreach(Button button in tabs.Children.OfType<Button>())
   if(String.Equals(button.Content as string,kind,StringComparison.Ordinal)){button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;}
 }
}
}
