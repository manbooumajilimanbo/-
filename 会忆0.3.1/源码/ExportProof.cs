#if CHECK
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;
namespace Shiyan {
partial class Studio {
 static string ExportXml(string folder){
  return ExportDocContent(Path.Combine(folder,"完整报告.docx"));
 }
 static string ExportDocContent(string path){
  using(var zip=ZipFile.OpenRead(path)){
   foreach(var part in zip.Entries.Where(e=>e.FullName.EndsWith(".xml")||e.FullName.EndsWith(".rels")))
    using(var s=part.Open())XDocument.Load(s);
   using(var s=zip.GetEntry("word/document.xml").Open())
   using(var r=new StreamReader(s))return r.ReadToEnd();
  }
 }
 static bool ExportHasImage(string folder,string filename){
  string path=Path.Combine(folder,"图片",filename);
  if(!File.Exists(path)||!ExportXml(folder).Contains(filename))return false;
  using(var zip=ZipFile.OpenRead(Path.Combine(folder,"完整报告.docx"))){
   var image=File.ReadAllBytes(path);
   foreach(var part in zip.Entries.Where(e=>e.FullName.StartsWith("word/media/"))){
    using(var s=part.Open())using(var copy=new MemoryStream()){
     s.CopyTo(copy);if(copy.ToArray().SequenceEqual(image))return true;
    }
   }
  }
  return false;
 }
 static void ExportProof(){
  var job=new Job{Title="旧标题",Mode="新闻",Article="# 旧标题\n原始版本",EditedMarkdown=
   "# 新题 & <样稿> 🎨\n\n## 背景\n**已编辑稿** [资料](https://example.org/a?x=2&y=3)\n\n- 要点\n\n|栏目|结果|\n|---|---|\n|本地|完成|",
   News="资料正文",Raw="资料正文",Clean="资料正文",Summary="总结内容",Done=true};
  job.Cards.Add(new[]{"卡片标题","卡片正文"});
  var export=Flow.ExportFiles(job,null);
  string xml=ExportXml(export.DirectoryPath);
  Require(export.Warning==""&&xml.Contains("新题 &amp; &lt;样稿&gt; 🎨")&&xml.Contains("已编辑稿")&&
   !xml.Contains("原始版本")&&!xml.Contains("**")&&xml.Contains("<w:tbl>")&&xml.Contains("总结内容")&&
   xml.Contains("x=2&amp;y=3")&&ExportHasImage(export.DirectoryPath,Flow.CardFileName(0)),"formatted Word export");
  using(var zip=ZipFile.OpenRead(export.ZipPath))
   Require(zip.Entries.Count==2&&zip.Entries.All(e=>e.Name=="完整报告.docx"||e.Name=="图文卡-01.png"),"limited export formats");
  var text=Flow.ExportFiles(job,null,null,false,ExportFormat.TextPackage);
  var txt=File.ReadAllText(Path.Combine(text.DirectoryPath,"完整报告.txt"));
  Require(text.Warning==""&&txt.Contains("栏目\t结果")&&txt.Contains("图片\\图文卡-01.png")&&
   txt.Contains("资料 (https://example.org/")&&!txt.Contains("**")&&!txt.Contains("## "),"plain export");
  var file=Path.Combine(Local.Root,"独立报告.docx");
  var single=Flow.ExportFiles(job,null,file,true,ExportFormat.WordFile);
  Require(single.Warning==""&&single.ZipPath==file&&ExportDocContent(file)==xml,"self-contained Word export");
  Require(ExportPathFor("稿件.12.zip",ExportFormat.WordFile)=="稿件.12.docx"&&
   ExportPathFor("稿件.12.docx",ExportFormat.TextPackage)=="稿件.12.zip"&&
   ExportPathFor("稿件.12",ExportFormat.WordPackage)=="稿件.12.zip","extension rules");
  // A JPEG stored in the original article must become a genuine PNG in both outputs.
  var post=new PublishedPost{Title="公众号测试",Body="## 段落\n正文部分",Digest="说明文字"};
  using(var bitmap=new System.Drawing.Bitmap(100,70))
  using(var ms=new MemoryStream()){
   bitmap.Save(ms,System.Drawing.Imaging.ImageFormat.Jpeg);
   post.Photos.Add(new ArticlePhoto{Heading="配图说明",Credit="来源说明",Base64=Convert.ToBase64String(ms.ToArray())});
  }
  var wechat=Flow.ExportFiles(new Job{Post=post,Medium="微信公众号",Raw="内部记录",Title=post.Title},null);
  Require(wechat.Warning==""&&ExportHasImage(wechat.DirectoryPath,"article-photo-01.png")&&
   !ExportXml(wechat.DirectoryPath).Contains("内部记录")&&ExportXml(wechat.DirectoryPath).Contains("来源说明"),"publication export");
  using(var bitmap=new System.Drawing.Bitmap(Path.Combine(wechat.DirectoryPath,"图片","article-photo-01.png")))
   Require(bitmap.RawFormat.Guid==System.Drawing.Imaging.ImageFormat.Png.Guid,"PNG encoding");
  Console.WriteLine("PASS DOCX / TXT / PNG / publication / output paths");
 }
}
}
#endif
