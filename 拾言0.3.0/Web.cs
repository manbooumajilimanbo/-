using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace Shiyan {
partial class Studio {
 ComboBox SelectMenu(Panel parent,System.Collections.Generic.IEnumerable<string> values,int index){
  var menu=new ComboBox{ItemsSource=values,SelectedIndex=index,Height=36,Padding=new Thickness(8)};
  parent.Children.Add(menu);return menu;
 }
 void ResearchDialog(int startMode=0){
  var pane=new StackPanel();var dlg=Modal("联网研究与文章生成",pane,610);
  Caption(pane,"检索公开网页资料、新闻或热点，也可以从一个想法出发先找资料再写完整文章。检索结果会显示来源链接供核对。");
  Caption(pane,"任务类型");
  var kind=new ComboBox{ItemsSource=new[]{"资料搜索","新闻检索","近期热点","想法生成文章","公开文章链接"},SelectedIndex=Math.Max(0,Math.Min(startMode,4)),Height=36,Padding=new Thickness(8)};
  pane.Children.Add(kind);
  Caption(pane,"关键词、想法或 HTTPS 文章链接");
  var query=Edit(pane,"",74);
  Caption(pane,"生成内容");
  var output=new ComboBox{ItemsSource=new[]{"深度长文","微信公众号","小红书图文","只做总结"},SelectedIndex=0,Height=36,Padding=new Thickness(8)};
  pane.Children.Add(output);
  Caption(pane,"文章字数上限，按正文汉字数控制");
  var words=Edit(pane,"1800");words.Height=35;
  Caption(pane,"最多保留多少个搜索来源");
  var sources=Edit(pane,"12");sources.Height=35;
  Caption(pane,"生成配图数量，设为 0 可关闭竖版图卡");
  var cards=Edit(pane,"3");cards.Height=35;
  var structure=Check(pane,"同时生成结构图",true);
  Caption(pane,"其他要求");
  var request=Edit(pane,"",70);
  var tip=Caption(pane,"公众号与小红书发布时会打开官方编辑页，并由你检查内容后手动提交。");
  kind.SelectionChanged+=(s,e)=>{
   if(kind.SelectedIndex==3&&output.SelectedIndex==3)output.SelectedIndex=0;
   query.AcceptsReturn=kind.SelectedIndex==3;
   tip.Text=kind.SelectedIndex==4?"公开链接须使用 HTTPS。需要登录的文章请用“读取公众号 / 小红书”打开并选取正文。":"检索结果会保留来源链接，文章字数按正文汉字数限制。";
  };
  var bar=Actions(pane);var go=Act(bar,"开始研究",true);var close=Act(bar,"取消");
  close.Click+=(s,e)=>dlg.Close();
  go.Click+=async(s,e)=>{
   string topic=query.Text.Trim();
   if(topic==""){tip.Text="请填写一个搜索词、写作想法或文章链接。";return;}
   bool summary=output.SelectedIndex==3;int target=1800,limit=12,artCount=3;
   if(!int.TryParse(words.Text.Trim(),out target)||target<300||target>12000){tip.Text="字数上限请填 300 至 12000。";return;}
   if(output.SelectedIndex==2&&(target<500||target>900)){tip.Text="小红书正文请设置 500 至 900 字。";return;}
   if(!int.TryParse(sources.Text.Trim(),out limit)||limit<3||limit>30){tip.Text="来源数量请填 3 至 30。";return;}
   if(!int.TryParse(cards.Text.Trim(),out artCount)||artCount<0||artCount>8){tip.Text="配图数量请填 0 至 8。";return;}
   if(Box("Input").Text.Length>0&&!Yes("开始研究并清空当前编辑区内容？"))return;
   string mode=kind.SelectedIndex==1?"新闻":kind.SelectedIndex==2?"热点":kind.SelectedIndex==3?"想法":kind.SelectedIndex==4?"链接":"资料";
   string medium=summary?"只做总结":output.SelectedIndex==1?"微信公众号":output.SelectedIndex==2?"小红书图文":"深度长文";
   var job=new Job{
    Mode=mode,Query=topic,Topic=topic,Title=Local.Cut(topic,36),
    Medium=medium,Target=target,Limit=limit,ArtCount=artCount,
    MapEnabled=structure.IsChecked==true,RestrictLength=true,Style="松林",
    Request=request.Text.Trim()
   };
   Reset(job);dlg.Close();await Go();
  };
  dlg.ShowDialog();
 }
 async Task ReadPlatform(){
  var pane=new StackPanel();
  var dlg=Modal("读取公众号或小红书",pane,770);
  Caption(pane,"请在官方页面登录并打开你有权阅读的文章。拾取选中的正文后，拾言会在本机分析。不会读取登录密码或自动绕过平台限制。");
  Caption(pane,"整理结果");
  var output=new ComboBox{ItemsSource=new[]{"提取要点与总结","改写为深度长文","改写为公众号文章","改写为小红书图文"},SelectedIndex=0,Height=36,Padding=new Thickness(8)};
  pane.Children.Add(output);
  Caption(pane,"文章字数上限，按正文汉字数控制");
  var words=Edit(pane,"1800");words.Height=35;
  var browser=new Microsoft.Web.WebView2.Wpf.WebView2{
   MinHeight=280,Height=Math.Min(480,SystemParameters.WorkArea.Height*.58),
   CreationProperties=new Microsoft.Web.WebView2.Wpf.CoreWebView2CreationProperties{
    UserDataFolder=Path.Combine(Local.Root,"浏览器数据")
   }
  };
  browser.Margin=new Thickness(0,10,0,0);pane.Children.Add(browser);
  var status=Caption(pane,"正在初始化官方页面…");
  var bar=Actions(pane);
  var back=Act(bar,"返回");var forward=Act(bar,"前进");
  var wx=Act(bar,"微信公众号");var red=Act(bar,"小红书");
  var pick=Act(bar,"拾取选中文本",true);var close=Act(bar,"关闭");
  back.Click+=(s,e)=>{if(browser.CoreWebView2!=null&&browser.CoreWebView2.CanGoBack)browser.CoreWebView2.GoBack();};
  forward.Click+=(s,e)=>{if(browser.CoreWebView2!=null&&browser.CoreWebView2.CanGoForward)browser.CoreWebView2.GoForward();};
  Action<string> navigate=url=>{if(browser.CoreWebView2!=null)browser.CoreWebView2.Navigate(url);};
  wx.Click+=(s,e)=>navigate(Workspace.WechatHome);
  red.Click+=(s,e)=>navigate(Workspace.RedNotePublish);
  close.Click+=(s,e)=>dlg.Close();
  pick.Click+=async(s,e)=>{
   try{
    if(browser.CoreWebView2==null)return;
    string raw=await browser.ExecuteScriptAsync("(()=>{let s=window.getSelection();return s?s.toString():''})()");
    string article=Local.Json().DeserializeObject(raw) as string;
    if(String.IsNullOrWhiteSpace(article)){status.Text="请先在文章页面拖选正文，再点“拾取选中文本”。";return;}
    article=article.Trim();if(article.Length>80000)article=article.Substring(0,80000);
    if(Box("Input").Text.Length>0&&!Yes("载入所选文章并替换当前编辑框内容？"))return;
    int count=1800;
    if(!int.TryParse(words.Text.Trim(),out count)||count<300||count>12000){status.Text="字数上限请填 300 至 12000。";return;}
    string medium=output.SelectedIndex==1?"深度长文":output.SelectedIndex==2?"微信公众号":output.SelectedIndex==3?"小红书图文":"只做总结";
    if(medium=="小红书图文"&&(count<500||count>900)){status.Text="小红书正文请设置 500 至 900 字。";return;}
    string url=browser.Source==null?"":browser.Source.AbsoluteUri;
    string title=browser.CoreWebView2.DocumentTitle;
    var job=new Job{
     Mode="平台文章",SourceUrl=Researcher.PublicLink(url)?url:"",
     Original=article,Topic=Local.Cut(String.IsNullOrWhiteSpace(title)?"平台文章":title,100),
     Title=Local.Cut(String.IsNullOrWhiteSpace(title)?"平台文章":title,36),
     Medium=medium,Target=count,MapEnabled=true,ArtCount=3,
     Request=Box("Req").Text.Trim()
    };
    Reset(job);dlg.Close();
    Notify("正文已载入。核对内容与输出设置后，点击开始整理。");
   }catch(Exception ex){status.Text="读取选区失败："+ex.Message;}
  };
  try{
   await browser.EnsureCoreWebView2Async();
   browser.CoreWebView2.Settings.AreDevToolsEnabled=false;
   browser.NavigationCompleted+=(s,e)=>status.Text=e.IsSuccess?"当前页面："+browser.CoreWebView2.DocumentTitle:"页面加载失败，请检查网络或重试。";
   browser.CoreWebView2.Navigate(Workspace.WechatHome);
  }catch(Exception ex){status.Text="内置浏览器启动失败。请确认电脑安装了 Microsoft Edge WebView2 Runtime。"+Environment.NewLine+ex.Message;}
  dlg.ShowDialog();
 }
 void PublishAssist(Job job){
  if(job==null||String.IsNullOrWhiteSpace(job.Article)){Error("这条记录没有可发布的文章。");return;}
  var pane=new StackPanel();var dlg=Modal("发布到官方平台",pane,570);
  Caption(pane,"文章正文会复制到剪贴板，随后打开你选择的平台官方创作页。请在编辑器粘贴、检查格式和来源，并由你手动确认发布。拾言不会替你提交或绕过平台限制。");
  var platform=new ComboBox{ItemsSource=new[]{"微信公众号","小红书"},SelectedIndex=0,Height=36,Padding=new Thickness(8)};
  pane.Children.Add(platform);
  var note=Caption(pane,"图片可在“图文设计”中导出 PNG，再在平台编辑器里手动上传。");
  var bar=Actions(pane);var go=Act(bar,"复制稿件并打开官方编辑器",true);var close=Act(bar,"取消");
  close.Click+=(s,e)=>dlg.Close();
  go.Click+=(s,e)=>{
   try{
    Clipboard.SetText(Researcher.Body(job.EditedMarkdown??job.Article));
    Workspace.OpenCreator(platform.SelectedIndex==1);
    note.Text="正文已复制。切换到官方编辑器粘贴，检查后手动发布。";
   }catch(Exception ex){note.Text="无法打开编辑器或复制正文："+ex.Message;}
  };
  dlg.ShowDialog();
 }
 void ChoosePage(string kind){
  var tabs=F<WrapPanel>("Tabs");
  foreach(Button button in tabs.Children.OfType<Button>())
   if(String.Equals(button.Content as string,kind,StringComparison.Ordinal)){button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;}
 }
}
}
