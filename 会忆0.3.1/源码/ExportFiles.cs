using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Shiyan {
enum ExportFormat { WordPackage, TextPackage, WordFile }

static partial class Flow {
 public class ExportResult {
  public string DirectoryPath,ZipPath,Warning="";
  public int ImageCount;
 }
 public static string Export(Job j){return ExportFiles(j,null).DirectoryPath;}

 static ExportDocument BuildExport(Job j,Action<string> status,List<string> errors){
  var doc=new ExportDocument();
  Action<string,string,Func<byte[]>> add=(name,caption,draw)=>{
   try{doc.Add(name,caption,draw());}
   catch(Exception ex){errors.Add(caption+"未能生成，"+ex.Message);}
  };
  Action<string,Func<List<byte[]>>> figures=(label,draw)=>{
   status("正在整理"+label+"…");
   try{
    int page=0;
    foreach(var bytes in draw()){
     string n=(++page).ToString("00");
     add(label+"-"+n+".png",label+" "+n,()=>bytes);
    }
    if(page==0)errors.Add(label+"未能转换成图片，请查看报告正文。");
   }catch(Exception ex){errors.Add(label+"未能生成，"+ex.Message);}
  };
  var post=j.Post;
  if(post!=null){
   string title=j.EditedMarkdown==null?post.Title:Markdown.Title(j.EditedMarkdown,post.Title);
   doc.Header(string.IsNullOrWhiteSpace(title)?"会忆 · 完整报告":title);
   bool wechat=j.Medium=="微信公众号";
   string body=j.EditedMarkdown==null?(wechat?Writing.ArticleMarkdown(post):post.Body):Markdown.WithoutTitle(j.EditedMarkdown);
   var credits=new List<string>();
   if(wechat){
    status("正在整理公众号配图…");
    for(int i=0;i<post.Photos.Count;i++){
     var photo=post.Photos[i];
     var name=photo.FileName(i);
     string caption="正文配图 "+(i+1).ToString("00")+"  "+photo.Heading;
     add(name,caption,photo.Bytes);
     credits.Add(Path.ChangeExtension(name,".png")+"  "+photo.Heading+"\n"+photo.Credit+
       (photo.Source==""?"":"\n"+photo.Source+"\n"+photo.LicenseUrl));
    }
    add("公众号封面.png","公众号封面",()=>Visuals.PublicationCover(post));
    doc.Section("摘要",post.Digest);
   }else if(j.Medium=="小红书图文"){
    figures("小红书图文",()=>Pictures(j,"发布配图"));
   }
   doc.Section(wechat&&!string.IsNullOrWhiteSpace(post.Digest)?"正文":"",body);
   if(j.Medium=="小红书图文")doc.Section("图文卡文案",Posters.CopyText(j),true);
   doc.Section("配图来源",string.Join("\n\n",credits),true);
   if(j.Search){
    doc.Section("热点来源",j.News);
    doc.Section("热点追踪",j.HotspotsDocument());
   }
   return doc;
  }

  string summary;
  try{
   summary=SummaryExportBody(j,(name,bytes)=>add(name,"议题梳理 "+Path.GetFileNameWithoutExtension(name).Replace("topic-",""),()=>bytes));
  }catch(Exception ex){
   errors.Add("议题图未能完整生成，"+ex.Message);
   summary=Job.ClearPointReferences(j.Summary);
  }
  var cards=Posters.For(j);
  for(int i=0;i<cards.Count;i++){
   status("正在整理图文卡  "+(i+1)+" / "+cards.Count);
   add(CardFileName(i),"图文卡 "+(i+1),()=>Posters.Render(cards[i]));
  }
  if(j.Nodes.Count>0)figures("结构图",()=>Pictures(j,"结构图"));
  if(j.Research&&!string.IsNullOrWhiteSpace(j.Tables))figures("表格",()=>Visuals.Tables(j.Tables));

  // Preserve the text and placements in the editor, even if a title was removed.
  bool article=Markdown.EditsResearchArticle(j);
  string primary=j.EditedMarkdown??(article?j.Article:j.SummaryDocument(summary));
  string heading=Markdown.Title(primary,j.Title);
  doc.Header(string.IsNullOrWhiteSpace(heading)?"会忆 · 完整报告":heading);
  doc.Section("",Markdown.WithCardImages(Markdown.WithoutTitle(primary),cards.Count));
  if(article)doc.Section("分层总结",summary);
  else doc.Section("发布文稿",j.Article);
  doc.Section("要点清单",j.PointsDocument());
  if(j.Research)doc.Section("表格",j.Tables);
  if(j.Nodes.Count>0)doc.Section("结构图 · "+j.MapTitle,string.Join("\n",j.Nodes.Select(v=>"- "+v[0]+"："+v[1])));
  doc.Section("图文选题",j.Prompt);
  doc.Section("图文卡文案",Posters.CopyText(j),true);
  doc.Section(j.Research?"资料来源":"热点来源",j.News);
  doc.Section("热点追踪",j.HotspotsDocument());
  if(j.Clean!=j.Raw&&j.Clean!=j.News)doc.Section("清洗文稿",j.Clean,true);
  if(j.Raw!=j.News&&(!j.Research||!j.News.EndsWith(j.Raw,StringComparison.Ordinal)))
   doc.Section(j.Research?"原始资料":"原始对话",j.Raw,true);
  return doc;
 }

 public static ExportResult ExportFiles(Job j,IProgress<string> progress,string destination=null,bool overwrite=false,ExportFormat format=ExportFormat.WordPackage){
  bool single=format==ExportFormat.WordFile;
  bool plain=format==ExportFormat.TextPackage;
  string root=Local.At("导出");
  if(!single||destination==null)Directory.CreateDirectory(root);
  string title=Local.Cut(ExportTitle(j),26).TrimEnd('.',' ');
  string stem=DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+" "+title;
  string dir=Path.Combine(root,stem);int suffix=2;
  string extension=single?".docx":".zip";
  while(Directory.Exists(dir)||File.Exists(dir)||File.Exists(dir+extension))dir=Path.Combine(root,stem+" ("+(suffix++)+")");
  string file=destination==null?dir+extension:Path.GetFullPath(destination);
  if(!Path.GetExtension(file).Equals(extension,StringComparison.OrdinalIgnoreCase))
   throw new ArgumentException("请使用 "+extension+" 文件扩展名。");
  string parent=Path.GetDirectoryName(file);
  var outcome=new ExportResult{DirectoryPath=single?parent:dir};
  var errors=new List<string>();
  Action<string> status=message=>{if(progress!=null)progress.Report(message);};
  string stage=Path.Combine(root,".导出-"+Guid.NewGuid().ToString("N")+".tmp");
  string temp=Path.Combine(parent,".会忆-"+Guid.NewGuid().ToString("N")+".tmp");
  try{
   var doc=BuildExport(j,status,errors);
   outcome.ImageCount=doc.ImageCount;
   status(plain?"正在整理纯文本…":"正在排版 Word 文档…");
   if(single)doc.Save(temp,false);
   else{
    Directory.CreateDirectory(stage);
    doc.Save(Path.Combine(stage,plain?"完整报告.txt":"完整报告.docx"),plain);
    doc.SavePictures(Path.Combine(stage,"图片"));
    Directory.Move(stage,dir);
    status("文件已保存，正在打包 ZIP…");
   }
   try{
    if(!single)ZipFile.CreateFromDirectory(dir,temp,CompressionLevel.Optimal,false,Encoding.UTF8);
    if(overwrite&&File.Exists(file))File.Replace(temp,file,null);
    else File.Move(temp,file);
    outcome.ZipPath=file;
   }catch(Exception ex){
    if(single)throw;
    errors.Add("文件夹已保留，ZIP 未能保存，"+ex.Message);
   }
   outcome.Warning=string.Join("\n",errors);
   return outcome;
  }finally{
   try{if(Directory.Exists(stage))Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
   try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
}
