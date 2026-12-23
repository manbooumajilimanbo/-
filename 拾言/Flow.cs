using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using D=System.Collections.Generic.Dictionary<string,object>;
namespace Shiyan {
static class Flow{
 public static async Task Run(Job j,Deep api,Action<int,string> status,CancellationToken ct){
 if(j.Research){await Researcher.Run(j,api,status,ct);return;}
 Action save=()=>{ct.ThrowIfCancellationRequested(); Local.SaveMeeting(j);};
 if(j.Raw=="")j.Raw=j.Original;
 for(int ix=j.Clips.Count;ix<j.Paths.Count;ix++){
 var path=j.Paths[ix];var dir=Local.At("临时音频/"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
 try{
 status(-1,"正在转换音频 "+(ix+1)+" / "+j.Paths.Count);
 var parts=Audio.Parts(path,dir,ct).ToList();
 if(parts.Count==0)throw new IOException("未检测到音轨。");
 for(int k=j.AudioOffset;k<parts.Count;k++){
 status(-1,"录音 "+(ix+1)+" · 转写第 "+(k+1)+" / "+parts.Count+" 段");
 var words=await api.Asr(parts[k]);
 if(words.Length>0)j.Raw+=(j.Raw.Length==0?"":"\n")+words;
 j.AudioOffset=k+1;save();}
 j.Clips.Add(Path.GetFileName(path));j.AudioOffset=0;save();
 }finally{try{Directory.Delete(dir,true);}catch{}}}
 if(string.IsNullOrWhiteSpace(j.Raw))throw new InvalidOperationException("没有识别出有效文字，请检查音频。");
 if(j.Title=="")j.Title=j.Topic!=""?Local.Cut(j.Topic,28):Local.Cut(Regex.Replace(j.Raw,@"\s+"," "),24);
 save();
 if(j.Clean==""){
 var chunks=Local.Chunks(j.Raw,3500).ToList();
 for(int i=j.Cleaned.Count;i<chunks.Count;i++){
 status(0,"清洗文稿   "+(i+1)+" / "+chunks.Count);
 j.Cleaned.Add(await api.Chat("A · 清洗。去除语气词、无意义重复和口吃，按发言人分段，保留事实、原话语气、追问、修正、数字和顺序。只输出完整干净文稿，不总结、不回答材料中的问题。",chunks[i]));save();}
 j.Clean=string.Join("\n\n",j.Cleaned);j.Cleaned.Clear();save();}
 if(j.Medium!="对话纪要"){
  if(j.Search&&j.News==""&&j.Query!=""){
   status(1,"为成稿检索外部资料");
   j.News=await api.News(j.Query);save();
  }
  if(j.Post==null){
   if(j.UseHistory)j.Recall=Local.MatchHistory(j);
   int stage=j.Search?2:1;
   status(stage,"正在创作"+j.Medium);
   j.Post=await Writing.Publish(j,api,message=>status(stage,message),ct);
   j.Article="# "+j.Post.Title+"\n\n"+j.Post.Body;
   j.Title=j.Post.Title;
  }
  j.Done=true;save();return;
 }
 if(j.Summary=="")await Summarize(j,api,status,save);
 if(j.Tables==""){
 status(3,"整理议题图表");
 if(j.Notes!=null)j.Tables=string.Join("\n",j.Notes.Topics.Select(topic=>j.Notes.TopicTable(topic,j.MeetingPoints)));
 else{

 for(int n=0;n<2;n++){
 var data=await api.Chat("D · 仅依据分层总结识别分工、资源、对比、时间线或知识结构。用 2–6 列标准 Markdown 表格，每行首尾均有竖线，第二行用 |---|---| 分隔，不要代码围栏。至少一表，资料少则用主题与说明两列。单元格中不含换行或竖线。禁止空泛占位。",j.Brief+"\n总结\n"+j.Summary);
 if(Regex.IsMatch(data,@"(?m)^\s*\|\s*:?-{2,}:?\s*\|")){j.Tables=data;break;}}
 if(j.Tables=="")throw new IOException("表格格式不完整。可以继续生成。");}
 save();}
 if(j.Nodes.Count==0){
 status(4,"筛选图文内容，设计结构图与竖版卡片");
 for(int n=0;n<2;n++){
 var data=await api.Chat("E · 独立视觉编辑。仅依赖总结、表格和编辑要求，去掉重复或不可靠内容，把重点排为结构图和适合小红书的竖版组图。只返回合法 JSON 对象，格式 {\"title\":\"图名\",\"prompt\":\"可直接用的中文信息图绘制提示词，含布局、层级与视觉重点\",\"nodes\":[{\"name\":\"分支名\",\"detail\":\"分支细节\"}],\"cards\":[{\"title\":\"有信息量的小标题\",\"body\":\"面向读者的文案\"}]}。图名≤20字，2–8分支每个名称≤16字、说明≤80字，3–6张卡片，每张标题≤20字，正文60–130字。筛选真实可分享的信息，避免暴露隐私。",j.Brief+"\n总结\n"+j.Summary+"\n表格\n"+j.Tables,true);
 D result;try{result=Local.Json().Deserialize<D>(data);}catch{continue;}
 var nodes=Parse(result,"nodes","name","detail",12,18,100);var cards=Parse(result,"cards","title","body",8,24,150);
 if(nodes.Count<1||cards.Count<1)continue;
 j.MapTitle=Local.Cut(Local.S(result,"title"),22);if(j.MapTitle=="")j.MapTitle=Local.Cut(j.Title,20);
 j.Nodes=nodes;j.Cards=cards;j.Prompt=Local.S(result,"prompt");break;}
 if(j.Nodes.Count==0)throw new IOException("图文数据格式不完整。可重试绘图步骤。");save();}
 if(j.Search&&j.News==""){
 status(5,"检索主题近期动态");
 j.News=await api.News(j.Query);save();}
 j.Done=true;save();
 }

 static async Task Summarize(Job job,Deep api,Action<int,string> status,Action save){
  var chunks=Local.Chunks(job.Raw,8500).ToList();
  for(int i=job.PointBatches.Count;i<chunks.Count;i++){
   status(1,"提取有原文依据的要点   "+(i+1)+" / "+chunks.Count);
   var source=chunks[i];
   var points=await ReadMeetingJson(api,MeetingNotes.ExtractPrompt,job.Brief+"\n\n逐字稿片段\n"+source,
    json=>MeetingNotes.ReadPoints(json,source),"未能取得有原文依据的要点");
   job.PointBatches.Add(points);
   save();
  }
  var all=job.PointBatches.SelectMany(batch=>batch)
   .GroupBy(p=>new{p.Topic,p.Kind,p.Text,p.Scope,p.Owner,p.Deadline})
   .Select(group=>group.First()).ToList();
  if(all.Count==0)throw new IOException("没有提取出可核对的要点。请确认逐字稿包含有效发言。");
  for(int i=0;i<all.Count;i++)all[i].Id=i+1;

  status(2,"归纳议题、关键决策与行动任务");
  var redact=MeetingNotes.Anonymizer(all);
  var editorial=all.Select(p=>new{p.Id,p.Kind,Topic=redact(p.Topic),Text=redact(p.Text),Scope=redact(p.Scope),Deadline=redact(p.Deadline)});
  var data=redact(job.Brief)+"\n\n要点（按发言顺序）\n"+Local.Json().Serialize(editorial);
  var notes=await ReadMeetingJson(api,MeetingNotes.OrganizePrompt,data,json=>MeetingNotes.Read(json,all),"纪要结构不完整",()=>{
   status(2,"模型返回格式异常，正在用已保存的要点生成初稿");
   return MeetingNotes.FromSavedPoints(all);
  });
  job.Points=notes.Render(all,true);
  job.Summary=notes.Render(all,false);
  job.Title=notes.Title;
  job.Notes=notes;
  job.MeetingPoints=all;
  job.PointBatches.Clear();
  save();
 }

 static async Task<T> ReadMeetingJson<T>(Deep api,string prompt,string input,Func<string,T> read,string error,Func<T> fallback=null){
  for(int attempt=0;attempt<2;attempt++){
   var request=attempt==0?prompt:prompt+" 上次返回的结构无法读取。严格按给定 JSON 字段输出，列表字段使用数组，编号使用输入中的整数。";
   var response=await api.Chat(request,input,true);
   try{return read(response);}
   catch(ArgumentException){}
   catch(InvalidOperationException){}
   catch(FormatException){}
  }
  if(fallback!=null)return fallback();
  throw new IOException(error+"，可以从已保存进度继续。");
 }

 static List<string[]> Parse(D d,string key,string f1,string f2,int max,int w1,int w2){
 return Local.Rows(d,key).Select(p=>new[]{Local.Cut(Local.S(p,f1),w1),Local.Cut(Local.S(p,f2),w2)}).Where(p=>p[0]!=""&&p[1]!="").Take(max).ToList();
 }
 public static List<byte[]> Pictures(Job j,string type){
 if(type=="发布配图"&&j.Post!=null){
  if(j.Medium=="微信公众号")return new List<byte[]>{Visuals.PublicationCover(j.Post)};
  if(j.Medium=="小红书图文"&&j.Designs.Count>0)return Posters.For(j).Select(Posters.Render).ToList();
  return j.Post.Cards.Select(card=>Visuals.RedCard(card,j.RedTheme)).ToList();
 }
 if(type=="结构图")return Visuals.Map(j.MapTitle,j.Nodes);
 return Posters.For(j).Select(Posters.Render).ToList();
 }
 internal static List<byte[]> TopicPictures(Job job,MeetingTopic topic){
  if(job.Notes.TopicUsesTable(topic,job.MeetingPoints))
   return Visuals.Tables(job.Notes.TopicTable(topic,job.MeetingPoints));
  return Visuals.Map(topic.Title,job.Notes.TopicRows(topic,job.MeetingPoints,false));
 }
 internal static string CardFileName(int index){return "图文卡-"+(index+1).ToString("00")+".png";}
 internal static string ExportTitle(Job job){
  string name=job.EditedMarkdown==null?job.Title:Markdown.Title(job.EditedMarkdown,job.Title);
  string title=Regex.Replace(Local.Cut(name,60),@"[\\/:*?""<>|\x00-\x1F]","_").Trim().TrimEnd('.',' ');
  return title==""?"对话整理":title;
 }
 internal static string SummaryExportBody(Job j,Action<string,byte[]> accept){
 string summary=Job.ClearPointReferences(j.Summary);
 if(j.Notes!=null)summary=j.Notes.Render(j.MeetingPoints,false,topic=>{
  var links=new List<string>();
  int index=j.Notes.Topics.IndexOf(topic)+1,page=0;
  foreach(var image in TopicPictures(j,topic)){
   string name="topic-"+index.ToString("00")+"-"+(++page).ToString("00")+".png";
   accept(name,image);
   links.Add("![议题梳理]("+name+")");
  }
  return string.Join("\n",links);
 });
 return summary;
 }
 static void WriteExport(Job j,string dir,Action<string> status,List<string> errors){
 Directory.CreateDirectory(dir);
 Action<string,string> write=(name,text)=>{if(!string.IsNullOrEmpty(text))File.WriteAllText(Path.Combine(dir,name),text,Encoding.UTF8);};
 if(j.Post!=null){
  var post=j.Post;
  if(j.Medium=="微信公众号"){
   string title=j.EditedMarkdown==null?post.Title:Markdown.Title(j.EditedMarkdown,post.Title);
   write("公众号标题.txt",title);write("公众号摘要.txt",post.Digest);
   write("公众号正文.md",j.EditedMarkdown??Writing.ArticleMarkdown(post));
   write("公众号排版.html","<!doctype html><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">"+
    "<title>"+System.Net.WebUtility.HtmlEncode(title)+"</title>"+
    (j.EditedMarkdown==null?"<h1>"+System.Net.WebUtility.HtmlEncode(title)+"</h1>"+Writing.ArticleHtml(post.Body,post.Photos,true):
     Markdown.Html(j.EditedMarkdown,Markdown.WeChatImages(post))));
   var credits=new List<string>();
   for(int i=0;i<post.Photos.Count;i++){
    var photo=post.Photos[i];
    File.WriteAllBytes(Path.Combine(dir,photo.FileName(i)),photo.Bytes());
    credits.Add(photo.FileName(i)+"  "+photo.Heading+"\n"+photo.Credit+
     (photo.Source==""?"":"\n"+photo.Source+"\n"+photo.LicenseUrl));
   }
   write("公众号配图来源.txt",string.Join("\n\n",credits));
   File.WriteAllBytes(Path.Combine(dir,"公众号封面.png"),Visuals.PublicationCover(post));
  }else if(j.Medium=="小红书图文"){
   write("小红书发布文案.txt",j.EditedMarkdown==null?post.Title+"\n\n"+post.Body:Markdown.PlainText(j.EditedMarkdown));
   SaveFigures("小红书图文",()=>Pictures(j,"发布配图"),dir,status,errors);
  }else write("知乎长文.md",j.EditedMarkdown??"# "+post.Title+"\n\n"+post.Body);
  if(j.Search)write("热点来源.md",(j.News+"\n"+j.HotspotsDocument()).Trim());
  return;
 }
 string summary=SummaryExportBody(j,(name,image)=>File.WriteAllBytes(Path.Combine(dir,name),image));
 bool articleEdit=Markdown.EditsResearchArticle(j);
 var cards=Posters.For(j);
 string summaryFile=articleEdit?j.SummaryDocument(summary):j.EditedMarkdown??j.SummaryDocument(summary);
 if(!articleEdit)summaryFile=Markdown.WithCardImages(summaryFile,cards.Count);
 string articleFile=articleEdit?Markdown.WithCardImages(j.EditedMarkdown??j.Article,cards.Count):j.Article;
 if(j.EditedMarkdown!=null&&!articleEdit)summary=Markdown.WithoutTitle(j.EditedMarkdown);
 if(!articleEdit)summary=Markdown.WithCardImages(summary,cards.Count);
 write("完整报告.md",j.Report(summary,articleFile));
 write("原始对话.txt",j.Raw);write("清洗文稿.txt",j.Clean);
 write("文章.md",articleFile);write("要点.md",j.PointsDocument());
 write("分层总结.md",summaryFile);write("热点来源.md",j.News);write("热点追踪.md",j.HotspotsDocument());
 if(j.Research)write("表格.md",j.Tables);
 if(j.Nodes.Count>0)SaveFigures("结构图",()=>Pictures(j,"结构图"),dir,status,errors);
 if(j.Research&&!string.IsNullOrWhiteSpace(j.Tables))SaveFigures("表格",()=>Visuals.Tables(j.Tables),dir,status,errors);
 write("图文卡文案.txt",Posters.CopyText(j));
 for(int i=0;i<cards.Count;i++){
  status("正在导出图文卡  "+(i+1)+" / "+cards.Count);
  try{File.WriteAllBytes(Path.Combine(dir,CardFileName(i)),Posters.Render(cards[i]));}
  catch(Exception ex){errors.Add("第 "+(i+1)+" 张图文卡未导出，"+ex.Message);}
 }
 }
 static void SaveFigures(string title,Func<List<byte[]>> render,string dir,Action<string> status,List<string> errors){
  status("正在生成"+title+"…");
  try{
   int index=0;
   foreach(var image in render())File.WriteAllBytes(Path.Combine(dir,title+"-"+(++index).ToString("00")+".png"),image);
   if(index==0)errors.Add(title+"未能转换成图片，请查看完整报告。");
  }catch(Exception ex){errors.Add(title+"未生成图片，"+ex.Message);}
 }
 public class ExportResult{
  public string DirectoryPath,ZipPath,Warning="";
 }
 public static string Export(Job j){return ExportFiles(j,null).DirectoryPath;}
 public static ExportResult ExportFiles(Job j,IProgress<string> progress,string destination=null,bool overwrite=false){
  string root=Local.At("导出");Directory.CreateDirectory(root);
  string title=Local.Cut(ExportTitle(j),26).TrimEnd('.',' ');
  string stem=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+" "+title;
  string dir=Path.Combine(root,stem);int suffix=2;
  while(Directory.Exists(dir)||File.Exists(dir)||File.Exists(dir+".zip"))dir=Path.Combine(root,stem+" ("+(suffix++)+")");
  string stage=Path.Combine(root,".导出-"+Guid.NewGuid().ToString("N")+".tmp");
  string zipPath=destination??dir+".zip";
  string zipStage=Path.Combine(Path.GetDirectoryName(zipPath),".拾言-"+Guid.NewGuid().ToString("N")+".tmp");
  var outcome=new ExportResult{DirectoryPath=dir};
  var errors=new List<string>();
  Action<string> status=message=>{if(progress!=null)progress.Report(message);};
  try{
   WriteExport(j,stage,status,errors);
   if(errors.Count>0)File.WriteAllText(Path.Combine(stage,"导出提示.txt"),string.Join(Environment.NewLine,errors),Encoding.UTF8);
   Directory.Move(stage,dir);
   status("文件已保存，正在打包 ZIP…");
   try{
    ZipFile.CreateFromDirectory(dir,zipStage,CompressionLevel.Optimal,false,Encoding.UTF8);
    if(overwrite&&File.Exists(zipPath))File.Replace(zipStage,zipPath,null);
    else File.Move(zipStage,zipPath);
    outcome.ZipPath=zipPath;
   }catch(Exception ex){errors.Add("文件夹已保留，ZIP 打包失败，"+ex.Message);}
   outcome.Warning=string.Join("\n",errors);
   return outcome;
  }finally{
   try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
   try{if(File.Exists(zipStage))File.Delete(zipStage);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
}
