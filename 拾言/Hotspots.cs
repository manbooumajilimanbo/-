using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Shiyan {
public sealed class HotspotSource{
 public string Title="",Url="",Date="",Excerpt="",Site="";
}

public sealed class HotspotReport{
 public int TopicIndex;
 public string Topic="",Point="",Query="",CheckedOn="",Update="",Connection="";
 public List<HotspotSource> Sources=new List<HotspotSource>();

 internal string Render(bool links){
  var text=new StringBuilder((links?"### ":"")+Topic);
  text.AppendLine().AppendLine().AppendLine((links?"#### ":"")+"纪要精华").AppendLine(Point)
   .AppendLine().AppendLine((links?"#### ":"")+"近期热点").AppendLine(Update);
  if(Connection!="")text.AppendLine().AppendLine((links?"#### ":"")+"与议题的关系").AppendLine(Connection);
  text.AppendLine().AppendLine("检索日期 "+CheckedOn+"　范围 近 30 天　关键词 "+Query);
  if(links&&Sources.Count>0){
   text.AppendLine().AppendLine("#### 报道来源");
   foreach(var source in Sources)
    text.AppendLine("- "+source.Date+"　"+source.Title+"  <"+source.Url+">");
  }
  return text.ToString().TrimEnd();
 }
}

static class Hotspots{
 const string PickPrompt=
  "从给定会议要点选择一个适合追踪公开新闻、新进展或案例的关键观点。保留会议观点原意。" +
  "为它写一个短的公开网络检索关键词组合，不包含人名、单位内部名称、会议标题、网址、项目内部时间或 search 运算符。" +
  "仅输出 JSON，例如 {\"id\":3,\"query\":\"高校职业规划 AI 工具 最新应用\"}。";
 const string ReviewPrompt=
  "结合给定会议要点和公开搜索摘要写简短追踪。只选直接相关且有事实依据的近期动态，最多两条，同一事件只留较权威的来源。" +
  "update 用一两句交代外部发生了什么，connection 用一句说明为何与会议观点相关或有哪些差异。" +
  "区分外部事实和本项目情况。不得编造链接、数据或事实。如没有直接相关动态，ids 留空。" +
  "仅输出 JSON，格式 {\"ids\":[1,2],\"update\":\"外部进展\",\"connection\":\"关联说明\"}。";

 sealed class Focus{
  public Focus(){}
  public int Id=0;
  public string Query="";
 }
 sealed class Review{
  public Review(){}
  public List<int> Ids=new List<int>();
  public string Update="",Connection="";
 }

 internal static async Task<HotspotReport> Run(Job job,int topicIndex,Deep api,DateTime today,Action<string> status,CancellationToken ct){
  var topic=job.Notes.Topics[topicIndex];
  var redact=MeetingNotes.Anonymizer(job.MeetingPoints);
  var ids=new HashSet<int>(topic.Sections.SelectMany(section=>section.Ids));
  var points=job.MeetingPoints.Where(p=>ids.Contains(p.Id)).OrderBy(p=>p.Id)
   .Select(p=>new{p.Id,p.Kind,Text=Clean(redact(p.Text),220)}).Where(p=>p.Text!="").Take(18).ToList();
  if(points.Count==0)throw new IOException("这个议题还没有可追踪的要点。");
  status("正在从纪要提取追踪重点…");
  var focus=Local.Json().Deserialize<Focus>(await api.Chat(PickPrompt,Local.Json().Serialize(points),true));
  var point=focus==null?null:points.FirstOrDefault(p=>p.Id==focus.Id);
  string query=focus==null?"":Clean(redact(focus.Query),90);
  query=Regex.Replace(query,@"[^\p{L}\p{N} /-]+"," ").Replace("相关人员","").Trim();
  query=Regex.Replace(query,@"\s+"," ");
  if(point==null||query=="")throw new IOException("没有提取出可用的公开检索词，请重试。");

  string pointText=job.Notes.Draft&&(point.Kind=="决议"||point.Kind=="任务")?"（待复核）"+point.Text:point.Text;
  var report=new HotspotReport{TopicIndex=topicIndex,Topic=Clean(redact(topic.Title),70),Point=pointText,
   Query=query,CheckedOn=today.ToString("yyyy-MM-dd"),Update="近 30 天内未找到可核对且直接相关的公开动态。"};
  ct.ThrowIfCancellationRequested();
  status("正在搜索近 30 天的公开资料…");
  var sources=Recent(await api.SearchSources(query+" after:"+today.AddDays(-30).ToString("yyyy-MM-dd"),6),today);
  if(sources.Count==0)return report;

  ct.ThrowIfCancellationRequested();
  status("正在核对热点与会议要点的关系…");
  var material=new{Point=pointText,Sources=sources.Select((s,i)=>new{Id=i+1,s.Title,s.Date,s.Site,s.Excerpt})};
  var review=Local.Json().Deserialize<Review>(await api.Chat(ReviewPrompt,Local.Json().Serialize(material),true));
  if(review==null||review.Ids==null)throw new IOException("热点总结格式不完整，请重试。");
  if(review.Ids.Count==0)return report;
  if(review.Ids.Any(id=>id<1||id>sources.Count))throw new IOException("热点总结引用了无效来源，请重试。");
  var update=Clean(redact(review.Update),200);
  if(update=="")throw new IOException("热点总结缺少正文，请重试。");
  report.Sources=review.Ids.Distinct().Take(2).Select(id=>sources[id-1]).ToList();
  report.Update=update;
  report.Connection=Clean(redact(review.Connection),130);
  return report;
 }

 internal static List<HotspotSource> Recent(IEnumerable<HotspotSource> sources,DateTime today){
  var recent=new List<HotspotSource>();
  var seen=new HashSet<string>(StringComparer.Ordinal);
  foreach(var source in sources){
   DateTimeOffset published;
   Uri url;
   if(!DateTimeOffset.TryParse(source.Date,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out published)||
      published.UtcDateTime.Date<today.Date.AddDays(-29)||published.UtcDateTime.Date>today.Date||
      !Uri.TryCreate(source.Url,UriKind.Absolute,out url)||(url.Scheme!="https"&&url.Scheme!="http")||
      url.UserInfo!=""||!seen.Add(new UriBuilder(url){Fragment=""}.Uri.AbsoluteUri))continue;
   recent.Add(new HotspotSource{Title=Clean(source.Title,150),Url=url.AbsoluteUri,
    Date=published.UtcDateTime.ToString("yyyy-MM-dd"),Excerpt=Clean(source.Excerpt,480),
    Site=source.Site==""?url.Host:Clean(source.Site,90)});
  }
  return recent;
 }

 static string Clean(string value,int max){
  value=Regex.Replace(value??"",@"\[[^\]]*\]\([^)]+\)|https?://\S+","",RegexOptions.IgnoreCase);
  return Local.Cut(Regex.Replace(value,@"\s+"," ").Trim(),max);
 }
}
}
