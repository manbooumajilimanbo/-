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
 Action save=()=>{ct.ThrowIfCancellationRequested(); Local.Write(Local.Place(j),j);};
 if(j.Research){await Researcher.Run(j,api,status,ct);return;} if(j.Raw=="")j.Raw=j.Original;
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
 if(j.Points==""){
 status(1,"按主题提取要点与原话");
 var clean=Local.Read<Job>(Local.Place(j)).Clean;
 var pieces=Local.Chunks(clean,20000).ToList();
 for(int k=j.Extracted.Count;k<pieces.Count;k++){
 status(1,"提取事实与行动项   "+(k+1)+" / "+pieces.Count);
 j.Extracted.Add(await api.Chat("B · 提取。仅输出扁平 Markdown 清单。逐条标注事实、关键决策、任务、金句、时间节点、分歧、待确认之一。记录责任人、期限、原文证据，缺失处写未提及。金句须可核对原话。按用户关注点筛选。",j.Brief+"\n\n文稿片段\n"+pieces[k]));save();}
 var points=string.Join("\n",j.Extracted);
 while(points.Length>46000){var merged=new List<string>();foreach(var p in Local.Chunks(points,27000))merged.Add(await api.Chat("B · 把要点合并去重为 3000 字以内的扁平清单，保留数字、任务、决议、原话和不确定项。",p));var compressed=string.Join("\n",merged);if(compressed.Length>=points.Length)throw new IOException("要点过多，请分成几个主题运行。");points=compressed;}
 j.Points=points;j.Extracted.Clear();save();}
 if(j.Summary==""){
 status(2,"组织分层总结");
 j.Summary=await api.Chat("C · 仅根据本次扁平要点写 Markdown 纪要。用二级标题分为会议总结、关键决策、金句、行动任务、待确认。按主题分三级标题或项目符号。先结论后依据，区分已决定、建议与未定。禁止编造原话。",j.Brief+"\n要点\n"+j.Points);save();}
 if(j.Tables==""){
 status(3,"整理结构化表格");
 for(int n=0;n<2;n++){
 var data=await api.Chat("D · 仅依据分层总结识别分工、资源、对比、时间线或知识结构。用 2–6 列标准 Markdown 表格，每行首尾均有竖线，第二行用 |---|---| 分隔，不要代码围栏。至少一表，资料少则用主题与说明两列。单元格中不含换行或竖线。禁止空泛占位。",j.Brief+"\n总结\n"+j.Summary);
 if(Regex.IsMatch(data,@"(?m)^\s*\|\s*:?-{2,}:?\s*\|")){j.Tables=data;break;}}
 if(j.Tables=="")throw new IOException("表格格式不完整。可以继续生成。");save();}
 if(j.Nodes.Count==0 && j.Medium=="对话纪要"){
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
 if(j.Medium!="对话纪要"&&j.Article==""){
 if(j.UseHistory)j.Recall=Local.MatchHistory(j);
 string extra=(j.Recall==""?"":"\n以下仅为历史背景，不能写成本次决定，引用时请标明来自历史记录。\n"+j.Recall);
 status(5,"撰写"+j.Medium);
 j.Article=await Writing.Compose(j.Topic==""?j.Title:j.Topic,j.Angle,j.Request+extra,j.Medium,j.Target,j.Summary,j.Tables,j.News,(s,u)=>api.Chat(s,u),s=>status(5,s),ct);
 }
 if(j.Article!="" && (j.ArtCount>0||j.MapEnabled)){save();status(4,"根据文章设计配图");await Researcher.Art(j,api,ct);} j.Done=true;save();
 }

 static List<string[]> Parse(D d,string key,string f1,string f2,int max,int w1,int w2){
 return Local.Rows(d,key).Select(p=>new[]{Local.Cut(Local.S(p,f1),w1),Local.Cut(Local.S(p,f2),w2)}).Where(p=>p[0]!=""&&p[1]!="").Take(max).ToList();
 }
 public static List<byte[]> Pictures(Job j,string type){
 if(type=="表格")return Visuals.Tables(j.Tables);
 if(type=="结构图")return Visuals.Map(j.MapTitle,j.Nodes);
 return Posters.For(j).Select(Posters.Render).ToList();
 }
 public class ExportResult{
  public string DirectoryPath,ZipPath,Warning="";
 }
 public static string Export(Job j){return ExportFiles(j,null).DirectoryPath;}
 public static ExportResult ExportFiles(Job j,IProgress<string> progress){
  string root=Local.At("导出");Directory.CreateDirectory(root);
  string title=Regex.Replace(Local.Cut(j.Title,26),@"[\\/:*?""<>|\x00-\x1F]","_").TrimEnd('.',' ');
  if(title=="")title="整理结果";
  string stem=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+" "+title;
  string dir=Path.Combine(root,stem);int suffix=2;
  while(Directory.Exists(dir)||File.Exists(dir)||File.Exists(dir+".zip"))dir=Path.Combine(root,stem+" ("+(suffix++)+")");
  string stage=Path.Combine(root,".导出-"+Guid.NewGuid().ToString("N")+".tmp");
  string zipStage=stage+".zip";
  var outcome=new ExportResult{DirectoryPath=dir};
  var errors=new List<string>();
  Action<string> status=message=>{if(progress!=null)progress.Report(message);};
  try{
   Directory.CreateDirectory(stage);
   Action<string,string> write=(name,text)=>{if(!string.IsNullOrEmpty(text))File.WriteAllText(Path.Combine(stage,name),text,Encoding.UTF8);};
   write("完整报告.md",j.Report());write("原始对话.txt",j.Raw);write("清洗文稿.txt",j.Clean);
   write("表格.md",j.Tables);write("文章.md",j.Article);write("要点.md",j.Points);
   write("分层总结.md",j.Summary);write("热点来源.md",j.News);
   write("图文卡文案.txt",Posters.CopyText(j));
   foreach(string type in new[]{"结构图","表格"}){
    if(type=="表格"?string.IsNullOrWhiteSpace(j.Tables):j.Nodes.Count==0)continue;
    status("正在生成"+type+"…");
    List<byte[]> images;
    try{images=Pictures(j,type);}
    catch(Exception ex){errors.Add(type+"未生成图片，"+ex.Message);continue;}
    if(images.Count==0)errors.Add(type+"未能转换成图片，请查看完整报告。");
    int n=0;
    foreach(var image in images)File.WriteAllBytes(Path.Combine(stage,type+"-"+(++n).ToString("00")+".png"),image);
   }
   var cards=Posters.For(j);
   for(int i=0;i<cards.Count;i++){
    status("正在导出图文卡  "+(i+1)+" / "+cards.Count);
    byte[] image;
    try{image=Posters.Render(cards[i]);}
    catch(Exception ex){errors.Add("第 "+(i+1)+" 张图文卡导出失败，"+ex.Message);continue;}
    File.WriteAllBytes(Path.Combine(stage,"图文卡-"+(i+1).ToString("00")+".png"),image);
   }
   if(errors.Count>0)write("导出提示.txt",string.Join(Environment.NewLine,errors));
   Directory.Move(stage,dir);
   status("文件已保存，正在打包 ZIP…");
   try{
    ZipFile.CreateFromDirectory(dir,zipStage,CompressionLevel.Optimal,false,Encoding.UTF8);
    File.Move(zipStage,dir+".zip");
    outcome.ZipPath=dir+".zip";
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
