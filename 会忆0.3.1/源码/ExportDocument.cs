using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace Shiyan {
// Word and text exports share the same Markdown traversal. Only application
// images can be embedded. A link in a document never loads a file or a URL.
sealed class ExportDocument {
 sealed class Picture {
  public string Name,Caption;
  public byte[] Bytes;
  public int Id,Width,Height;
  public bool Used;
 }
 readonly Dictionary<string,Picture> images=new Dictionary<string,Picture>(StringComparer.OrdinalIgnoreCase);
 readonly StringBuilder body=new StringBuilder(),plain=new StringBuilder();
 int drawingId;
 public int ImageCount {get{return images.Count;}}
 public void Add(string key,string caption,byte[] bytes){
  var pic=new Picture{Id=images.Count+1,Name=Path.ChangeExtension(key,".png"),Caption=caption,Bytes=bytes};
  using(var stream=new MemoryStream(bytes))
  using(var image=Image.FromStream(stream)){
   pic.Width=image.Width;pic.Height=image.Height;
   if(image.RawFormat.Guid!=ImageFormat.Png.Guid){
    using(var png=new MemoryStream()){
     image.Save(png,ImageFormat.Png);
     pic.Bytes=png.ToArray();
    }
   }
  }
  images.Add(key,pic);
 }
 public void SavePictures(string path){
  if(images.Count==0)return;
  Directory.CreateDirectory(path);
  foreach(var pic in images.Values)File.WriteAllBytes(Path.Combine(path,pic.Name),pic.Bytes);
 }

 // XML 1.0 does not allow control codes or isolated UTF-16 surrogate halves.
 static readonly Regex InvalidXml=new Regex(@"[\x00-\x08\x0B\x0C\x0E-\x1F\uFFFE\uFFFF]|[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]");
 static string Xml(string text){return SecurityElement.Escape(InvalidXml.Replace(text??"",""));}
 void Run(string text,string props=""){
  if(text=="")return;
  body.Append("<w:r>");
  if(props!="")body.Append("<w:rPr>").Append(props).Append("</w:rPr>");
  body.Append("<w:t xml:space='preserve'>").Append(Xml(text)).Append("</w:t></w:r>");
  plain.Append(text);
 }
 void Inline(string text){
  int last=0;
  foreach(Match m in Markdown.InlineFormat.Matches(text)){
   Run(text.Substring(last,m.Index-last));
   string shown=Markdown.InlineText(m);
   if(m.Groups[2].Success)Run(shown,"<w:b/>");
   else if(m.Groups[3].Success)Run(shown,"<w:i/>");
   else if(m.Groups[4].Success)Run(shown,"<w:rFonts w:ascii='Consolas' w:hAnsi='Consolas'/><w:shd w:fill='F1F2F4'/>");
   else{
    string url=m.Groups[6].Success?m.Groups[6].Value:m.Groups[7].Value;
    Run(shown==url?shown:shown+" ("+url+")","<w:color w:val='345574'/>");
   }
   last=m.Index+m.Length;
  }
  Run(text.Substring(last));
 }
 void Paragraph(string text,string style="Normal",bool literal=false,string options=""){
  body.Append("<w:p><w:pPr><w:pStyle w:val='").Append(style).Append("'/>").Append(options).Append("</w:pPr>");
  if(literal)Run(text);else Inline(text);
  body.Append("</w:p>");plain.AppendLine();
 }
 public void Header(string title){Paragraph(title,"Title",true);plain.AppendLine();}
 void Heading(string title,int level){
  plain.AppendLine();
  Paragraph(title,"Heading"+Math.Min(3,level));
 }
 void Place(Picture pic,string alt){
  pic.Used=true;
  // Portrait cards should leave room for the surrounding report on an A4 page.
  double maxHeight=pic.Name.StartsWith("图文卡-")||pic.Name.StartsWith("小红书图文-")?4830000.0:6880000.0;
  double scale=Math.Min(9525,Math.Min(5460000.0/pic.Width,maxHeight/pic.Height));
  var size=" cx='"+(long)(pic.Width*scale)+"' cy='"+(long)(pic.Height*scale)+"'/>";
  string name=Xml(pic.Name),descr=Xml(string.IsNullOrWhiteSpace(alt)?pic.Caption:alt);
  body.Append("<w:p><w:pPr><w:spacing w:line='240' w:lineRule='auto'/><w:jc w:val='center'/></w:pPr><w:r><w:drawing><wp:inline>")
   .Append("<wp:extent").Append(size).Append("<wp:docPr id='").Append(++drawingId)
   .Append("' name='").Append(name).Append("' descr='").Append(descr).Append("'/>")
   .Append("<a:graphic><a:graphicData uri='").Append(Pic).Append("'><pic:pic><pic:nvPicPr><pic:cNvPr id='")
   .Append(drawingId).Append("' name='").Append(name).Append("'/><pic:cNvPicPr/></pic:nvPicPr>")
   .Append("<pic:blipFill><a:blip r:embed='img").Append(pic.Id)
   .Append("'/><a:stretch><a:fillRect/></a:stretch></pic:blipFill>")
   .Append("<pic:spPr><a:xfrm><a:off x='0' y='0'/><a:ext").Append(size)
   .Append("</a:xfrm><a:prstGeom prst='rect'><a:avLst/></a:prstGeom></pic:spPr></pic:pic>")
   .Append("</a:graphicData></a:graphic></wp:inline></w:drawing></w:r></w:p>");
  plain.AppendLine("〔图片\\"+pic.Name+"〕");
 }
 static string[] Cells(string line){
  return line.Trim().Trim('|').Split('|').Select(c=>c.Trim()).ToArray();
 }
 static bool IsTable(string[] lines,int i){
  if(i+1>=lines.Length||!lines[i].Contains("|")||!lines[i+1].Contains("|"))return false;
  string[] row=Cells(lines[i]),divider=Cells(lines[i+1]);
  return row.Length>=2&&row.Length<=32&&divider.Length==row.Length&&divider.All(cell=>Regex.IsMatch(cell,@"^:?-{2,}:?$"));
 }
 void Table(string[] lines,ref int i){
  string[] header=Cells(lines[i]);
  int width=9360/header.Length;
  body.Append("<w:tbl><w:tblPr><w:tblW w:w='9360' w:type='dxa'/><w:tblBorders>");
  foreach(string edge in new[]{"top","left","bottom","right","insideH","insideV"})
   body.Append("<w:").Append(edge).Append(" w:val='single' w:sz='4' w:color='D2D6DC'/>");
  body.Append("</w:tblBorders><w:tblLayout w:type='fixed'/></w:tblPr><w:tblGrid>");
  foreach(var cell in header)body.Append("<w:gridCol w:w='").Append(width).Append("'/>");
  body.Append("</w:tblGrid>");
  int line=i;
  while(line<lines.Length&&lines[line].Contains("|")){
   if(line==i+1){line++;continue;}
   string[] row=Cells(lines[line]);
   if(row.Length!=header.Length)break;
   body.Append("<w:tr>");
   if(line==i)body.Append("<w:trPr><w:tblHeader/></w:trPr>");
   for(int k=0;k<row.Length;k++){
    body.Append("<w:tc><w:tcPr><w:tcW w:w='").Append(width).Append("' w:type='dxa'/>");
    if(line==i)body.Append("<w:shd w:fill='E5E9ED'/>");
    body.Append("</w:tcPr><w:p><w:pPr><w:pStyle w:val='").Append(line==i?"TableHeading":"TableText").Append("'/></w:pPr>");
    if(k>0)plain.Append('\t');
    Inline(row[k]);body.Append("</w:p></w:tc>");
   }
   body.Append("</w:tr>");plain.AppendLine();line++;
  }
  body.Append("</w:tbl>");i=line-1;
 }
 public void Section(string title,string text,bool literal=false){
  if(string.IsNullOrWhiteSpace(text))return;
  if(title!="")Heading(title,1);
  bool code=false;
  var lines=Markdown.Lines(text);
  for(int i=0;i<lines.Length;i++){
   string source=lines[i],line=source.Trim();
   if(literal){Paragraph(source,"Normal",true);continue;}
   if(line.StartsWith("```",StringComparison.Ordinal)){code=!code;continue;}
   if(code){Paragraph(source,"Code",true);continue;}
   if(line==""){plain.AppendLine();continue;}
   if(IsTable(lines,i)){Table(lines,ref i);continue;}
   var image=Markdown.Picture.Match(line);
   if(image.Success){
    Picture pic;
    if(images.TryGetValue(image.Groups[2].Value,out pic))Place(pic,image.Groups[1].Value);
    else Paragraph("〔未嵌入图片 · "+image.Groups[1].Value+"〕","Quote",true);
    continue;
   }
   var h=Markdown.Heading.Match(line);
   if(h.Success){Heading(h.Groups[2].Value,h.Groups[1].Length+(title==""?0:1));continue;}
   var item=Markdown.Bullet.Match(source);
   if(item.Success){
    string mark=item.Groups[2].Value;
    int indent=300+Math.Min(10,item.Groups[1].Length)*120;
    plain.Append(item.Groups[1].Value);
    Paragraph((mark.Length==1?"•":mark)+" "+item.Groups[3].Value,"Normal",false,
      "<w:ind w:left='"+indent+"' w:hanging='300'/>");
   }else if(line.StartsWith("> ",StringComparison.Ordinal))Paragraph(line.Substring(2),"Quote");
   else if(line!="---"&&line!="***"&&line!="___")Paragraph(line);
  }
 }
 const string W="http://schemas.openxmlformats.org/wordprocessingml/2006/main";
 const string R="http://schemas.openxmlformats.org/officeDocument/2006/relationships";
 const string Links="<Relationships xmlns='http://schemas.openxmlformats.org/package/2006/relationships'>";
 const string Pic="http://schemas.openxmlformats.org/drawingml/2006/picture";
 const string Types="<Types xmlns='http://schemas.openxmlformats.org/package/2006/content-types'>"+
  "<Default Extension='rels' ContentType='application/vnd.openxmlformats-package.relationships+xml'/>"+
  "<Default Extension='xml' ContentType='application/xml'/><Default Extension='png' ContentType='image/png'/>"+
  "<Override PartName='/word/document.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml'/>"+
  "<Override PartName='/word/styles.xml' ContentType='application/vnd.openxmlformats-officedocument.wordprocessingml.styles+xml'/>"+
  "</Types>";
 static string Style(string id,int size,bool bold,string extra="",string level=""){
  return "<w:style w:type='paragraph' w:styleId='"+id+"'><w:name w:val='"+id+"'/><w:basedOn w:val='Normal'/>"+
   "<w:pPr>"+(bold?"<w:keepNext/>":"")+extra+level+"</w:pPr><w:rPr>"+(bold?"<w:b/>":"")+"<w:sz w:val='"+size+"'/></w:rPr></w:style>";
 }
 static string Styles(){
  const string heading="<w:spacing w:before='280' w:after='130'/>";
  const string cell="<w:spacing w:before='70' w:after='70' w:line='290' w:lineRule='auto'/>";
  return "<w:styles xmlns:w='"+W+"'><w:style w:type='paragraph' w:styleId='Normal' w:default='1'>"+
   "<w:name w:val='Normal'/><w:pPr><w:spacing w:after='110' w:line='355' w:lineRule='auto'/></w:pPr>"+
   "<w:rPr><w:rFonts w:ascii='Calibri' w:hAnsi='Calibri' w:eastAsia='微软雅黑'/><w:color w:val='23262A'/><w:sz w:val='22'/></w:rPr></w:style>"+
   Style("Title",40,true,"<w:spacing w:after='270'/>")+
   Style("Heading1",32,true,heading,"<w:outlineLvl w:val='0'/>")+
   Style("Heading2",28,true,heading,"<w:outlineLvl w:val='1'/>")+
   Style("Heading3",24,true,heading,"<w:outlineLvl w:val='2'/>")+
   Style("TableHeading",21,true,cell)+Style("TableText",20,false,cell)+
   Style("Quote",21,false,"<w:ind w:left='380'/>")+
   Style("Code",20,false,"<w:shd w:fill='F2F3F5'/><w:spacing w:after='0'/>")+"</w:styles>";
 }
 static void Part(ZipArchive zip,string path,string content){
  using(var writer=new StreamWriter(zip.CreateEntry(path).Open(),new UTF8Encoding(false)))writer.Write(content);
 }
 public void Save(string file,bool asText){
  bool appendix=false;
  foreach(var pic in images.Values.OrderBy(x=>x.Id)){
   if(pic.Used)continue;
   if(!appendix){Heading("附图",1);appendix=true;}
   Heading(pic.Caption,2);Place(pic,pic.Caption);
  }
  if(asText){File.WriteAllText(file,plain.ToString(),Encoding.UTF8);return;}
  using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
  using(var zip=new ZipArchive(stream,ZipArchiveMode.Create)){
   Part(zip,"[Content_Types].xml",Types);
   Part(zip,"_rels/.rels",Links+"<Relationship Id='doc' Type='"+R+"/officeDocument' Target='word/document.xml'/></Relationships>");
   Part(zip,"word/styles.xml",Styles());
   var rels=new StringBuilder(Links);
   rels.Append("<Relationship Id='styles' Type='"+R+"/styles' Target='styles.xml'/>");
   foreach(var pic in images.Values){
    var image="media/image"+pic.Id+".png";
    rels.Append("<Relationship Id='img"+pic.Id+"' Type='"+R+"/image' Target='"+image+"'/>");
    using(var entry=zip.CreateEntry("word/"+image,CompressionLevel.NoCompression).Open())entry.Write(pic.Bytes,0,pic.Bytes.Length);
   }
   Part(zip,"word/_rels/document.xml.rels",rels.Append("</Relationships>").ToString());
   Part(zip,"word/document.xml",
    "<w:document xmlns:w='"+W+"' xmlns:r='"+R+"' xmlns:pic='"+Pic+"'"+
    " xmlns:wp='http://schemas.openxmlformats.org/drawingml/2006/wordprocessingDrawing'"+
    " xmlns:a='http://schemas.openxmlformats.org/drawingml/2006/main'><w:body>"+body+
    "<w:sectPr><w:pgSz w:w='11906' w:h='16838'/>"+
    "<w:pgMar w:top='1273' w:right='1273' w:bottom='1273' w:left='1273' w:header='620' w:footer='620' w:gutter='0'/>"+
    "</w:sectPr></w:body></w:document>");
  }
 }
}
}
