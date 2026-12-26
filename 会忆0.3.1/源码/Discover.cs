using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Shiyan {
partial class Studio {
 ComboBox SelectMenu(Panel parent,IEnumerable<string> values,int index){
  var menu=new ComboBox{ItemsSource=values,SelectedIndex=index,Height=36,Padding=new Thickness(8)};
  parent.Children.Add(menu);return menu;
 }
 void ResearchDialog(int startMode=0){
  if(ActivateTool("research"))return;
  new ResearchWindow(this,startMode);
 }

 sealed class ResearchWindow {
  readonly Studio app;
  readonly Window win;
  readonly ComboBox kind,output,action;
  readonly TextBox query,words,sources,cards,request,filter,preview;
  readonly StackPanel items,localTop,localBottom,localOptions,queryPane;
  readonly TextBlock heading,hint,label,status,detail;
  readonly Button start,find,refresh,next;
  readonly CheckBox structure,remember;
  readonly ScrollViewer results;
  readonly StackPanel[] counts=new StackPanel[3];
  readonly List<Discovery.Source> entries=new List<Discovery.Source>();
  List<Job> history=new List<Job>();
  Job record;
  Discovery.Source article;
  CancellationTokenSource worker;
  int page;
  bool closed;
  bool LocalMode {get{return kind.SelectedIndex==5;}}
  bool Feed {get{return kind.SelectedIndex==1||kind.SelectedIndex==2;}}
  bool Hot {get{return kind.SelectedIndex==2;}}
  bool Link {get{return kind.SelectedIndex==4;}}
  bool Idea {get{return kind.SelectedIndex==3;}}
  bool Analyze {get{return LocalMode&&action.SelectedIndex!=1;}}
  bool Summary {get{return output.SelectedIndex==3;}}
  static ScrollViewer Scroll(UIElement content){
   return new ScrollViewer{Content=content,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
  }
  static void DockAt(DockPanel host,UIElement child,Dock dock){
   DockPanel.SetDock(child,dock);host.Children.Add(child);
  }
  TextBlock Title(string text,int size){
   return new TextBlock{Text=text,FontWeight=FontWeights.DemiBold,FontSize=size,Foreground=app.Ink,
    VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  }
  TextBox Number(Panel p,string name,string value,int i){
   counts[i]=new StackPanel{Margin=new Thickness(i==0?0:6,0,0,0)};
   p.Children.Add(counts[i]);var t=app.Caption(counts[i],name);t.FontSize=12;
   var box=app.Edit(counts[i],value,35);box.MaxLength=5;return box;
  }
  public ResearchWindow(Studio studio,int mode){
   app=studio;
   var area=SystemParameters.WorkArea;
   win=new Window{Title="会忆0.3.1  ·  联网研究与文章生成",Owner=app.w,Resources=app.w.Resources,
    Width=Math.Min(area.Width,1060),Height=Math.Min(area.Height-8,780),
    MinWidth=Math.Min(800,area.Width),MinHeight=Math.Min(500,area.Height-8),FontFamily=app.w.FontFamily,FontSize=14,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=app.Paper,Foreground=app.Ink,UseLayoutRounding=true};
   var root=new DockPanel{Margin=new Thickness(22,18,22,16)};win.Content=root;
   var foot=new DockPanel{Margin=new Thickness(0,14,0,0)};DockAt(root,foot,Dock.Bottom);
   var commands=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   DockAt(foot,commands,Dock.Right);
   var quit=app.Act(commands,"退出会忆");quit.ToolTip="关闭所有窗口并退出会忆0.3.1  ·  Ctrl+Shift+Q";
   quit.Click+=(s,e)=>app.w.Close();
   app.Act(commands,"关闭此页").Click+=(s,e)=>win.Close();
   start=app.Act(commands,"开始研究",true);start.Click+=async(s,e)=>await Start();
   status=new TextBlock{Foreground=app.DimInk,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,
    MaxHeight=63,LineHeight=20,FontSize=13,Margin=new Thickness(0,0,12,0)};
   foot.Children.Add(status);

   var pane=new StackPanel{Margin=new Thickness(0,0,15,0)};
   var left=Scroll(pane);left.Width=338;left.Margin=new Thickness(0,0,13,0);
   DockAt(root,left,Dock.Left);
   pane.Children.Add(Title("联网研究与文章生成",21));
   app.Caption(pane,"任务类型");
   kind=app.SelectMenu(pane,new[]{"资料搜索","新闻检索","近期热点","想法生成文章","公开文章链接","本地记录"},Math.Min(5,Math.Max(0,mode)));
   localOptions=new StackPanel();pane.Children.Add(localOptions);
   app.Caption(localOptions,"如何使用选中的记录");
   action=app.SelectMenu(localOptions,new[]{"热点分析","二次创作","热点分析并二创"},0);
   queryPane=new StackPanel();pane.Children.Add(queryPane);
   label=app.Caption(queryPane,"");
   var searchLine=new DockPanel();queryPane.Children.Add(searchLine);
   var searchButton=new StackPanel();DockAt(searchLine,searchButton,Dock.Right);find=app.Act(searchButton,"搜索");
   find.Padding=new Thickness(12,6,12,6);find.Height=37;
   var searchText=new StackPanel();searchLine.Children.Add(searchText);query=app.Edit(searchText,"",37);
   remember=app.Check(queryPane,"将手动搜索结果保存到本地记录",true);
   app.Caption(pane,"生成内容");
   output=app.SelectMenu(pane,new[]{"深度长文","微信公众号","小红书图文","只做总结"},0);
   var numbers=new UniformGrid{Rows=1};pane.Children.Add(numbers);
   words=Number(numbers,"字数上限","1800",0);
   sources=Number(numbers,"来源上限","12",1);
   cards=Number(numbers,"图卡数量","3",2);
   structure=app.Check(pane,"同时生成结构图",true);
   app.Caption(pane,"其他要求");request=app.Edit(pane,"",72);
   hint=app.Caption(pane,"");
   var right=new DockPanel();
   root.Children.Add(new Border{Child=right,Background=app.PanelFill,BorderBrush=app.LineColor,BorderThickness=new Thickness(1),
    CornerRadius=new CornerRadius(12),Padding=new Thickness(15,13,15,12)});
   var header=new StackPanel();DockAt(right,header,Dock.Top);
   var top=new DockPanel();header.Children.Add(top);
   var controls=new StackPanel{Orientation=Orientation.Horizontal};DockAt(top,controls,Dock.Right);
   next=app.Act(controls,"换一组");refresh=app.Act(controls,"刷新");
   heading=Title("",18);top.Children.Add(heading);
   localTop=new StackPanel();header.Children.Add(localTop);
   app.Caption(localTop,"按标题、关键词或正文筛选");
   filter=app.Edit(localTop,"",35);
   detail=app.Caption(header,"");detail.Margin=new Thickness(0,4,0,10);
   localBottom=new StackPanel();DockAt(right,localBottom,Dock.Bottom);
   app.Caption(localBottom,"选中内容预览  ·  新结果会另存为一条记录");
   preview=app.Edit(localBottom,"",130);preview.IsReadOnly=true;preview.FontSize=13;
   items=new StackPanel();results=Scroll(items);right.Children.Add(results);
   win.SizeChanged+=(s,e)=>preview.Height=Math.Max(82,Math.Min(155,win.ActualHeight*.19));
   win.Closed+=(s,e)=>{closed=true;Cancel();};
   kind.SelectionChanged+=(s,e)=>Switch();
   action.SelectionChanged+=(s,e)=>UpdateOptions();
   output.SelectionChanged+=(s,e)=>{
    if(output.SelectedIndex==2)words.Text="800";else if(words.Text=="800")words.Text="1800";
    counts[0].Visibility=Vis(!Summary);
   };
   query.TextChanged+=(s,e)=>{
    if(article==null)return;article=null;DrawFeed();Status();
   };
   query.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&Feed){e.Handled=true;Search();}};
   filter.TextChanged+=(s,e)=>{record=null;preview.Clear();DrawLocal();Status();};
   refresh.Click+=(s,e)=>{if(LocalMode)ReadHistory();else{query.Clear();Load("");}};
   find.Click+=(s,e)=>Search();
   next.Click+=(s,e)=>{page=(page+5>=entries.Count?0:Math.Min(page+5,entries.Count-5));article=null;DrawFeed();results.ScrollToTop();Status();};
   app.ShowTool("research",win);Switch();
  }
  void Cancel(){if(worker!=null){worker.Cancel();worker=null;}}
  void Switch(){
   Cancel();article=null;record=null;entries.Clear();history.Clear();page=0;
   query.Clear();filter.Clear();preview.Clear();items.Children.Clear();results.ScrollToTop();
   localOptions.Visibility=localTop.Visibility=localBottom.Visibility=Vis(LocalMode);
   next.Visibility=Vis(false);refresh.Visibility=Vis(Feed||LocalMode);refresh.IsEnabled=true;
   find.Visibility=remember.Visibility=Vis(Feed);
   query.AcceptsReturn=Idea;query.Height=Idea?106:Link?70:37;query.MaxLength=Idea?5000:Link?8192:Feed||LocalMode?120:300;
   if(!LocalMode&&Summary)output.SelectedIndex=0;
   UpdateOptions();
   if(Feed){Load("");return;}
   if(LocalMode){ReadHistory();return;}
   heading.Text=Idea?"从一个想法开始":Link?"读取公开文章":"从哪一个问题开始？";
   detail.Text=Idea?"写下初步设想，系统将拆分选题，检索资料后再写作。":Link?"输入可直接访问的 HTTPS 网址。":"填写关键词，再选择文章形式或只做总结。";
   Shortcut("新闻检索","浏览五条近期报道，也可以按关键词查询。",1);
   Shortcut("近期热点","查看实时热榜摘要，追踪最近七天的报道。",2);
   Shortcut("本地记录","选择之前的搜索或整理记录，分析新进展或二次创作。",5);
   if(!Idea)Shortcut("想法生成文章","从一个初步想法出发，找资料、列提纲、撰写成稿。",3);
   if(!Link)Shortcut("公开文章链接","导入公开网页的正文，并保留原文链接。",4);
  }
  void Shortcut(string name,string text,int index){
   var panel=new StackPanel();panel.Children.Add(Title(name+"  →",15));
   var subtitle=app.Caption(panel,text);subtitle.Margin=new Thickness(0,5,0,0);
   var b=Card(panel,false);b.Click+=(s,e)=>kind.SelectedIndex=index;
  }
  void UpdateOptions(){
   label.Text=LocalMode?"公开检索词  ·  仅发送此关键词至搜索网站":Feed?"自定义搜索  ·  输入关键词后按回车":Idea?"写作想法":Link?"HTTPS 文章链接":"检索关键词";
   queryPane.Visibility=Vis(!LocalMode||Analyze);
   counts[1].Visibility=Vis(!Link&&(!LocalMode||Analyze));
   output.IsEnabled=!LocalMode||action.SelectedIndex!=0;
   if(LocalMode)output.SelectedIndex=action.SelectedIndex==0?3:0;
   start.Content=LocalMode?(action.SelectedIndex==0?"开始分析":action.SelectedIndex==1?"开始二创":"分析并二创"):"开始研究";
   hint.Text=LocalMode?(Analyze?"在右侧选择一条记录，再填写公开检索词。会忆将对照近七天的报道分析变化。":"只用选中的材料重写，不向搜索网站发送内容。"):
    Feed?"点击右侧摘要可单独选用该条材料。再次点击取消选择。手动检索后，也可直接基于搜索词研究多条来源。":
    Link?"需要登录才能查看的内容请用“公众号 / 小红书”。":"图卡数量设为 0 即可关闭配图。小红书正文可设为 500 至 900 字。";
   Status();
  }
  void Status(){
   if(article!=null)status.Text="已选用  ·  "+Local.Cut(article.Title,44)+"。开始后将用这条摘录生成内容。";
   else if(LocalMode)status.Text=record==null?"请从右侧选择一条记录。":"已选  ·  "+Local.Cut(Discovery.RecordTitle(record),36)+"。开始后将把预览中的材料发送至 DeepSeek。";
   else status.Text=Feed?"浏览摘要无需密钥。开始研究后，所选材料将发送至 DeepSeek。":"开始研究后，输入内容将发送至 DeepSeek。";
  }
  void Search(){
   string q=query.Text.Trim();
   if(q==""){status.Text="请先填写自定义搜索词。";query.Focus();return;}
   Load(q);
  }
  async void Load(string q){
   Cancel();var cts=new CancellationTokenSource();worker=cts;
   article=null;page=0;entries.Clear();items.Children.Clear();next.Visibility=Vis(false);
   bool hot=Hot,save=q!=""&&remember.IsChecked==true;
   heading.Text=q!=""?"搜索  ·  "+q:hot?"近期热点":"近期新闻";
   detail.Text="正在获取最新摘要…";Status();
   try{
    var rows=await Discovery.Browse(hot,q,cts.Token);
    if(closed||worker!=cts)return;
    entries.AddRange(rows);
    if(entries.Count==0){
     detail.Text=q==""?"来源暂未提供有效摘要，请刷新或输入搜索词。":"近期没有匹配的公开报道，请换一个简短关键词。";return;
    }
    next.Visibility=Vis(entries.Count>5);
    detail.Text=(q!=""?(hot?"近 7 天":"近 30 天")+"  ·  中国新闻网":hot?"百度实时热榜  ·  时间为采集时间":"中国新闻网  ·  按发布时间排列")+
     (entries.Count<5?"  ·  本次仅有 "+entries.Count+" 条":"  ·  点击摘要选用");
    DrawFeed();results.ScrollToTop();
    if(save){
     try{Local.SaveMeeting(Discovery.Snapshot(hot,q,entries));app.History();status.Text="已将前 "+Math.Min(5,entries.Count)+" 条检索摘要保存到本地记录。";}
     catch(Exception){status.Text="搜索成功，但未能保存检索记录。请检查资料库目录。";}
    }
   }catch(OperationCanceledException){}
   catch(Exception ex){if(!closed&&worker==cts)detail.Text=ex.Message;}
   finally{if(worker==cts)worker=null;cts.Dispose();}
  }
  Button Card(StackPanel content,bool selected){
   var b=new Button{HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=content,Padding=new Thickness(12,9,12,9),
    BorderBrush=selected?app.AccentInk:app.LineColor,BorderThickness=new Thickness(selected?2:1),
    Background=app.Paper,Margin=new Thickness(0,0,4,7)};
   items.Children.Add(b);return b;
  }
  void DrawFeed(){
   items.Children.Clear();
   int i=page;
   foreach(var item in entries.Skip(page).Take(5)){
    bool selected=article==item;
    var body=new StackPanel();
    var line=new DockPanel();body.Children.Add(line);
    var open=new Button{Content="来源 ↗",ToolTip=item.Link,FontSize=12,Padding=new Thickness(6,2,6,2),Foreground=app.DimInk};
    DockAt(line,open,Dock.Right);
    open.Click+=(s,e)=>{
     e.Handled=true;
     try{if(Researcher.PublicLink(item.Link))Process.Start(new ProcessStartInfo(item.Link){UseShellExecute=true});}
     catch(Exception){status.Text="未能打开默认浏览器，请检查浏览器设置。";}
    };
    i++;
    var name=Title((selected?"✓  ":i.ToString("00")+"  ")+item.Title,15);
    name.ToolTip=item.Title;line.Children.Add(name);
    var summary=app.Caption(body,Discovery.Brief(item.Text));summary.Margin=new Thickness(0,4,0,3);summary.LineHeight=19;
    var source=app.Caption(body,item.Label);source.FontSize=11.5;source.LineHeight=16;source.Margin=new Thickness(0);
    var b=Card(body,selected);
    b.Click+=(s,e)=>{article=article==item?null:item;DrawFeed();Status();};
   }
  }
  async void ReadHistory(){
   Cancel();var cts=new CancellationTokenSource();worker=cts;
   items.Children.Clear();history.Clear();record=null;preview.Clear();Status();
   heading.Text="本地记录";detail.Text="正在读取本机资料库…";
   try{
    var rows=await Task.Run(()=>Local.History().TakeWhile(j=>!cts.IsCancellationRequested).Where(j=>Discovery.RecordText(j)!="").OrderByDescending(j=>j.Research).ToList(),cts.Token);
    if(closed||cts!=worker)return;
    history=rows;DrawLocal();
   }catch(OperationCanceledException){}
   catch(Exception){if(!closed&&cts==worker)detail.Text="读取本地记录失败，请检查资料库后重试。";}
   finally{if(worker==cts)worker=null;cts.Dispose();}
  }
  void DrawLocal(int limit=40){
   string term=filter.Text.Trim();
   var rows=history.Where(j=>term==""||new[]{Discovery.RecordTitle(j),j.Query,j.Topic,Discovery.RecordText(j)}.Any(text=>(text??"").IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
   items.Children.Clear();
   detail.Text=rows.Count>0?"共 "+rows.Count+" 条  ·  检索记录优先，点击选择并预览":term==""?"暂无可用记录。可先搜索新闻或热点并保存结果。":"没有匹配的记录，请更换关键词。";
   foreach(var item in rows.Take(limit)){
    var body=new StackPanel();bool chosen=item==record;
    var title=Title((chosen?"✓  ":"")+Discovery.RecordTitle(item),14);body.Children.Add(title);
    var note=app.Caption(body,Discovery.RecordDate(item)+"  ·  "+item.Mode+"  ·  "+item.Medium);note.FontSize=12;note.Margin=new Thickness(0,3,0,0);
    var b=Card(body,chosen);
    b.Click+=(s,e)=>{
     if(record!=item)query.Text=(item.Mode=="检索记录"||item.Mode=="新闻"||item.Mode=="热点"||item.Mode=="资料")?Local.Cut(item.Query,120):"";
     record=item;preview.Text=Discovery.RecordText(item);preview.ScrollToHome();DrawLocal(limit);Status();
    };
   }
   if(rows.Count>limit)app.Act(items,"显示更多记录").Click+=(s,e)=>DrawLocal(limit+40);
  }
  async Task Start(){
   if(app.running!=null||app.exporting||app.mic!=null){status.Text="当前还有任务在运行，请完成或取消后再试。";return;}
   string q=query.Text.Trim();
   if(LocalMode&&record==null){status.Text="请从右侧选择一条记录。";return;}
   if(LocalMode&&action.SelectedIndex!=0&&Summary){status.Text="二次创作需要选择一种文章形式。";return;}
   if(article==null&&q==""&&(!LocalMode||Analyze)){status.Text=Analyze?"请填写用于查找近期报道的公开关键词。":Feed?"请选择右侧摘要或填写自己的搜索词。":"请输入检索词、想法或链接。";query.Focus();return;}
   if(Link&&Workspace.SharedArticle(q)!=""){
    app.PlatformWindow(null,Workspace.SharedArticle(q),Links.Request(q,request.Text));win.Close();return;
   }
   if(Link&&!Researcher.PublicLink(q)){status.Text="请使用不含登录参数的公开 HTTPS 文章链接。";return;}
   int target=1800,limit=12,art=3;
   if(!Summary&&(!int.TryParse(words.Text.Trim(),out target)||target<300||target>12000)){status.Text="字数上限请填 300 至 12000。";return;}
   if(output.SelectedIndex==2&&(target<500||target>900)){status.Text="小红书正文请设置 500 至 900 字。";return;}
   if(counts[1].Visibility==Visibility.Visible&&(!int.TryParse(sources.Text.Trim(),out limit)||limit<3||limit>30)){status.Text="来源数量请填 3 至 30。";return;}
   if(!int.TryParse(cards.Text.Trim(),out art)||art<0||art>8){status.Text="配图数量请填 0 至 8。";return;}
   if((app.Box("Input").Text.Length+app.Box("Req").Text.Length+app.draft.Paths.Count>0)&&
      MessageBox.Show(win,"开始这项任务并替换主窗口当前的输入？","会忆",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   Job job;
   if(LocalMode)job=Discovery.Reuse(record,Analyze,action.SelectedIndex==2,q);
   else{
    if(article!=null)q=article.Title;
    job=new Job{Mode=Hot?"热点":Feed?"新闻":Idea?"想法":Link?"链接":"资料",Query=q,Topic=q,Title=Local.Cut(q,36)};
    if(Link){job.Original=q;job.Title=job.Topic="";}
    if(article!=null){job.SourceUrl=article.Link;job.Original=article.Cite;job.Angle="聚焦所选来源。区分报道与榜单热度，明确材料的局限，不编造补充报道。";}
   }
   job.Medium=output.SelectedItem.ToString();job.Target=target;job.Limit=limit;job.ArtCount=art;
   job.MapEnabled=structure.IsChecked==true;job.Request=request.Text.Trim();
   app.Reset(job);if(app.draft!=job)return;win.Close();await app.Go();
  }
 }
}
}
