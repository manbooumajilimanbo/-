using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace Shiyan {
// Public feeds and user-requested public keyword searches share no credentials,
// browser cookies or text from the user's documents.
static class Discovery {
 const string Latest="https://www.chinanews.com.cn/rss/scroll-news.xml";
 const string Chart="https://top.baidu.com/board?tab=realtime";
 const string Search="https://sou.chinanews.com.cn/search.do?q=";
 internal sealed class Source {
  internal string Title,Link,Site,Text;
  internal DateTime Time;
  internal string Label {get{return Site+"  ·  "+Time.ToString("MM-dd HH:mm");}}
  internal string Cite {get{return Title+"  ·  "+Site+"  ·  "+Time.ToString("yyyy-MM-dd HH:mm")+"\n"+Link+"\n"+Text;}}
 }
 static DateTime Now {get{return DateTime.UtcNow.AddHours(8);}}
 static readonly HttpClient FeedClient=Client();
 static HttpClient Client(){
  var c=new HttpClient(new HttpClientHandler{UseCookies=false,AllowAutoRedirect=false,
   AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate});
  c.DefaultRequestHeaders.UserAgent.ParseAdd("Huiyi/0.3.1 (Windows; RSS reader)");
  c.DefaultRequestHeaders.AcceptLanguage.ParseAdd("zh-CN,zh;q=0.9");
  c.Timeout=TimeSpan.FromSeconds(10);c.MaxResponseContentBufferSize=3*1024*1024;
  return c;
 }
 static async Task<string> Get(string url,CancellationToken token){
  try{
   using(var response=await FeedClient.GetAsync(url,token).ConfigureAwait(false)){
    response.EnsureSuccessStatusCode();
    byte[] data=await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    token.ThrowIfCancellationRequested();
    return Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
   }
  }catch(TaskCanceledException){token.ThrowIfCancellationRequested();throw new IOException("来源响应超时，请稍后刷新。");}
  catch(HttpRequestException){throw new IOException("暂时无法连接公开来源，请检查网络后刷新。");}
 }
 static string Clean(string html){
  string plain=WebUtility.HtmlDecode(Regex.Replace(html??"","<[^>]{1,512}>",""));
  return Regex.Replace(plain,@"\s+"," ").Trim();
 }
 // Extract the lead sentence(s) supplied by the publisher, preserving dates and numbers.
 internal static string Brief(string body){
  string cleaned=Regex.Replace(body??"", @"^(?:中新网|中新社)[^。！？]{0,19}?\d{1,2}日电\s*(?:[（(][^）)]{1,32}[）)])?\s*","");
  if(cleaned.Length<18)cleaned=body??"";
  if(cleaned.Length<=88)return cleaned;
  string shortText=Local.Cut(cleaned,88);
  int end=shortText.LastIndexOfAny(new[]{'。','！','？'});
  if(end>=26)return shortText.Substring(0,end+1);
  int comma=shortText.LastIndexOfAny(new[]{'，','；','、'});
  return (comma>=46?shortText.Substring(0,comma):shortText)+"…";
 }
 static Source Make(string title,string url,string site,string description,DateTime date,bool hot,int maxDays){
  title=Clean(title);description=Clean(description);
  if(title.Length<3||description.Length<8||title==description||
     date>Now.AddMinutes(5)||date<Now.AddDays(-maxDays))return null;
  if(url.StartsWith("http://www.chinanews.com.cn/",StringComparison.OrdinalIgnoreCase))url="https"+url.Substring(4);
  if(!Researcher.PublicLink(url))return null;
  string host=new Uri(url).Host;
  if(hot?host!="www.baidu.com":host!="www.chinanews.com.cn"&&host!="www.chinanews.com")return null;
  return new Source{Title=Local.Cut(title,130),Link=url,Site=site,Text=Local.Cut(description,1800),Time=date};
 }
 static string Field(XmlNode item,string name){return item[name]!=null?item[name].InnerText:"";}
 internal static IEnumerable<Source> News(string xml){
  var doc=new XmlDocument{XmlResolver=null};
  using(var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=3145728}))doc.Load(reader);
  foreach(XmlNode row in doc.SelectNodes("/rss/channel/item")){
   DateTimeOffset date;
   if(!DateTimeOffset.TryParse(Field(row,"pubDate"),CultureInfo.InvariantCulture,DateTimeStyles.AllowWhiteSpaces,out date))continue;
   var entry=Make(Field(row,"title"),Field(row,"link"),"中国新闻网",Field(row,"description"),date.UtcDateTime.AddHours(8),false,30);
   if(entry!=null)yield return entry;
  }
 }
 internal static IEnumerable<Source> Trends(string html){
  int start=html.IndexOf("<!--s-data:",StringComparison.Ordinal);
  if(start<0)yield break;
  start+="<!--s-data:".Length;
  int end=html.IndexOf("-->",start,StringComparison.Ordinal);
  if(end<=start)yield break;
  var doc=Local.Json().Deserialize<D>(html.Substring(start,end-start));
  object data;if(doc==null||!doc.TryGetValue("data",out data))yield break;
  foreach(var card in Local.Rows(data as D,"cards"))foreach(var row in Local.Rows(card,"content")){
   var entry=Make(Local.S(row,"word"),Local.S(row,"rawUrl"),"百度实时热榜",Local.S(row,"desc"),Now,true,7);
   if(entry!=null)yield return entry;
  }
 }
 internal static IEnumerable<Source> SearchResults(string html,int days){
  var list=Regex.Match(html,@"(?m)^\s*var\s+docArr\s*=\s*(\[[^\r\n]*\])\s*;");
  if(!list.Success)yield break;
  var rows=Local.Json().Deserialize<D[]>(list.Groups[1].Value);
  foreach(var row in rows??new D[0]){
   DateTime date;
   if(!DateTime.TryParseExact(Local.S(row,"createtime"),"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out date))continue;
   var entry=Make(Local.S(row,"title"),Local.S(row,"url"),"中国新闻网",Local.S(row,"content_without_tag"),date,false,days);
   if(entry!=null)yield return entry;
  }
 }
 internal static List<Source> Unique(IEnumerable<Source> rows){
  var titles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var links=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  return rows.Where(x=>titles.Add(Regex.Replace(x.Title,@"[\s\p{P}]",""))&&links.Add(x.Link)).ToList();
 }
 internal static async Task<List<Source>> Browse(bool hot,string query,CancellationToken token){
  string q=Local.Cut((query??"").Trim(),120);
  try{
   token.ThrowIfCancellationRequested();
   string text=await Get(q.Length>0?Search+Uri.EscapeDataString(q):hot?Chart:Latest,token).ConfigureAwait(false);
   token.ThrowIfCancellationRequested();
   IEnumerable<Source> entries=q.Length>0?SearchResults(text,hot?7:30):hot?Trends(text):News(text);
   var results=Unique(entries);
   if(q.Length>0||!hot)results=results.OrderByDescending(x=>x.Title.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0).ThenByDescending(x=>x.Time).ToList();
   return results;
  }catch(OperationCanceledException){throw;}
  catch(IOException){throw;}
  catch(Exception ex){throw new IOException("公开来源格式发生变化，请稍后刷新或手动输入检索词。",ex);}
 }
 internal static string Citations(IEnumerable<Source> entries){
  return string.Join("\n\n",entries.Select((x,i)=>"["+(i+1)+"] "+x.Cite));
 }
 internal static Job Snapshot(bool hot,string term,List<Source> entries){
  var top=entries.Take(5).ToList();
  string summary=string.Join("\n\n",top.Select((x,i)=>"## "+(i+1)+"  "+x.Title+"\n\n"+Brief(x.Text)+"\n\n"+x.Label+"  "+x.Link));
  return new Job{Mode="检索记录",Title=(hot?"热点 · ":"新闻 · ")+Local.Cut(term,32),Topic=term,Query=term,Medium="检索摘录",
   Done=true,MapEnabled=false,ArtCount=0,Summary=summary,News=Citations(top),Raw=Citations(top)};
 }
 internal static string RecordText(Job j){
  string body=new[]{j.EditedMarkdown,j.Article,j.Summary,j.News,j.Clean,j.Original,j.Raw,j.Points}.FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x));
  return Local.Cut((body??"").Trim(),60000);
 }
 internal static string RecordTitle(Job j){
  return Local.Cut(new[]{j.Title,j.Topic,j.Query,"未命名记录"}.First(x=>!string.IsNullOrWhiteSpace(x)),90);
 }
 internal static string RecordDate(Job j){
  DateTime date;
  return DateTime.TryParseExact(Local.Cut(j.Id,14),"yyyyMMddHHmmss",CultureInfo.InvariantCulture,DateTimeStyles.None,out date)
    ?date.ToString("yyyy-MM-dd HH:mm"):"";
 }
 internal static Job Reuse(Job source,bool analyze,bool rewrite,string publicQuery){
  string title=RecordTitle(source);
  return new Job{Mode="本地记录",UseWeb=analyze,Query=analyze?publicQuery.Trim():title,
   Topic=analyze?title+" · "+publicQuery.Trim():title,Original=RecordText(source),Title=Local.Cut(title,36),
   Angle=analyze?(rewrite?"先对照本地材料和最近七天的报道，核实变化与分歧，再换角度写一篇原创文章。":"以本地材料为起点分析最近七天的变化、关注原因和影响，分开陈述旧材料和新报道。"):
    "依据所选本地材料重新组织观点和文章结构，用新的角度独立撰写。没有新来源时不可补写最新进展。"};
 }
}
}
