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

public sealed class HotspotTopic{
 public string Title="",Kind="",Query="";
 public List<int> Ids=new List<int>();
}

public sealed class HotspotReport{
 public int TopicIndex;
 public string Topic="",Point="",Query="",CheckedOn="",Update="",Connection="",Impact="",ScopeId="",ScopeName="",Kind="";
 public List<HotspotSource> Sources=new List<HotspotSource>();

 internal string Render(bool links){
  var text=new StringBuilder((links?"### ":"")+Topic);
  string heading=links?"#### ":"";
  text.AppendLine().AppendLine().AppendLine(heading+"会议背景").AppendLine(Point)
   .AppendLine().AppendLine(heading+(Kind=="schedule"?"时间与节点":Kind=="concept"?"概念与应用":"查到的资料")).AppendLine(Update);
  if(Impact!="")text.AppendLine().AppendLine(heading+"影响到谁").AppendLine(Impact);
  if(Connection!="")text.AppendLine().AppendLine(heading+"对项目的参考").AppendLine(Connection);
  text.AppendLine().AppendLine("检索日期 "+CheckedOn+(Kind==""?"　范围 近 30 天":"")+"　关键词 "+Query);
  if(ScopeName!="")text.AppendLine("来源范围 "+ScopeName);
  if(links&&Sources.Count>0){
   text.AppendLine().AppendLine("#### 参考来源");
   foreach(var source in Sources)
    text.AppendLine("- "+(source.Date==""?"":source.Date+"　")+source.Title+"  <"+source.Url+">");
  }
  return text.ToString().TrimEnd();
 }
}

static class Hotspots{
 const string ExtractPrompt=
  "你会收到整份纪要的匿名化要点和原来的议题标题。挑选最多 6 个值得查资料、能推进项目的具体问题，避免照搬议题标题或例行行动事项。"+
  "遇到竞赛、申报或活动安排，提炼为该活动的时间、申报或评审节点，例如「大创竞赛时间节点」。遇到 To B、To C、RAG 等术语，提炼为它们的定义、差异或实际应用，例如「To B 与 To C 的区别与应用」。"+
  "其余主题可提炼可调研的技术、市场或实践问题。同一问题合并。标题要简短，query 写公开搜索词，不带人名、内部事项、网址或搜索运算符。正式活动名、学校和年份必须来自输入，缺失就留空，不自行猜测。"+
  "kind 用 schedule（时间节点）、concept（概念解释）、research（其他调研）之一。ids 只引用支持该主题的要点编号。输出 JSON：{\"topics\":[{\"title\":\"可检索的主题\",\"kind\":\"concept\",\"query\":\"公开搜索词\",\"ids\":[1,2]}]}。";

 const string ReviewPrompt=
  "根据输入问题、会议背景和公开搜索摘要，用简短中文回答，最多引用 3 个直接相关来源。只引用输入里的来源编号。不要把会议内的暂定安排混写成外部事实。"+
  "时间类：优先赛事主办方、学校通知和官方公告，分清活动、年份、地区及报名、申报、评审等节点。往年资料可以解释流程，必须明确是历史情况。缺少本届正式日期时明确说明，不能拿别校或往年的时间替代。"+
  "概念类：讲明定义、区别及商业或实践用途；可以使用较早但仍有效的可靠资料，优先官方、课程或原始研究。其他类：说明事实、适用条件和项目价值。"+
  "没有可核对的直接相关资料时 ids 返回空数组。update 简明回答问题，connection 用一句给项目的参考。输出 JSON：{\"ids\":[1],\"update\":\"简短回答\",\"connection\":\"对项目的参考\"}。";

 sealed class Candidates{
  public Candidates(){}
  public List<HotspotTopic> Topics=new List<HotspotTopic>();
 }
 sealed class Review{
  public Review(){}
  public List<int> Ids=new List<int>();
  public string Update="",Connection="";
 }

 internal static string TrendsUrl(string query){
  return "https://trends.google.com/trends/explore?date=today%201-m&q="+Uri.EscapeDataString(query);
 }

 internal static async Task<List<HotspotTopic>> Discover(Job job,Deep api,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  var redact=MeetingNotes.Anonymizer(job.MeetingPoints);
  var material=new{
   Meeting=Clean(redact(job.Title),120),
   Headings=job.Notes.Topics.Select(t=>Clean(redact(t.Title),100)),
   Points=job.MeetingPoints.OrderBy(p=>p.Id).Take(100).Select(p=>new{
    p.Id,p.Kind,Topic=Clean(redact(p.Topic),100),Text=Clean(redact(p.Text),240)
   })
  };
  var response=await api.Chat(ExtractPrompt,Local.Json().Serialize(material),true);
  var candidates=Local.Json().Deserialize<Candidates>(response);
  var knownIds=new HashSet<int>(job.MeetingPoints.Select(p=>p.Id));
  var labels=new HashSet<string>(job.Notes.Topics.Select(t=>Clean(redact(t.Title),54)),StringComparer.OrdinalIgnoreCase);
  var topics=new List<HotspotTopic>();
  foreach(var topic in candidates==null||candidates.Topics==null?new List<HotspotTopic>():candidates.Topics){
   if(topic==null||topic.Ids==null)continue;
   topic.Title=Clean(redact(topic.Title),54);
   topic.Query=Regex.Replace(Clean(redact(topic.Query),100),@"[^\p{L}\p{N} /-]+"," ").Replace("相关人员","").Trim();
   topic.Ids=topic.Ids.Where(knownIds.Contains).Distinct().Take(4).ToList();
   if(topic.Title==""||topic.Query==""||topic.Ids.Count==0||!labels.Add(topic.Title))continue;
   if(topic.Kind!="schedule"&&topic.Kind!="concept")topic.Kind="research";
   topics.Add(topic);
   if(topics.Count==6)break;
  }
  return topics;
 }

 internal static async Task<HotspotReport> Run(Job job,HotspotTopic topic,Deep api,DateTime today,Action<string> status,CancellationToken ct){
  var redact=MeetingNotes.Anonymizer(job.MeetingPoints);
  var pointIds=new HashSet<int>(topic.Ids);
  var points=job.MeetingPoints.Where(p=>pointIds.Contains(p.Id)).OrderBy(p=>p.Id)
   .Select(p=>Clean(redact(p.Text),160)).Where(p=>p!="").ToList();
  if(points.Count==0)throw new IOException("这个搜索主题没有对应的纪要内容，请重新提取。");
  var report=new HotspotReport{Topic=topic.Title,Kind=topic.Kind,Query=topic.Query,Point=string.Join(" \n",points),
   CheckedOn=today.ToString("yyyy-MM-dd"),Update="未找到足以回答这个问题的公开资料。"};
  ct.ThrowIfCancellationRequested();
  status("正在搜索公开资料…");
  var sources=ReferenceSources(await api.SearchSources(topic.Query,10));
  if(sources.Count==0)return report;

  ct.ThrowIfCancellationRequested();
  status("正在核对来源并整理答案…");
  var material=new{Question=topic.Title,Kind=topic.Kind,Today=today.ToString("yyyy-MM-dd"),MeetingPoints=points,
   Sources=sources.Select((s,i)=>new{Id=i+1,s.Title,s.Date,s.Site,s.Url,s.Excerpt})};
  var review=Local.Json().Deserialize<Review>(await api.Chat(ReviewPrompt,Local.Json().Serialize(material),true));
  if(review==null||review.Ids==null)throw new IOException("追踪结果格式不完整，请重试。");
  if(review.Ids.Count==0)return report;
  if(review.Ids.Any(id=>id<1||id>sources.Count))throw new IOException("追踪结果引用了无效来源，请重试。");
  var update=Clean(redact(review.Update),410);
  if(update=="")throw new IOException("追踪结果缺少说明，请重试。");
  report.Sources=review.Ids.Distinct().Take(3).Select(id=>sources[id-1]).ToList();
  report.Update=update;
  report.Connection=Clean(redact(review.Connection),180);
  return report;
 }

 internal static List<HotspotSource> ReferenceSources(IEnumerable<HotspotSource> sources){
  var found=new List<HotspotSource>();
  var seen=new HashSet<string>(StringComparer.Ordinal);
  foreach(var source in sources){
   Uri url;
   if(!Uri.TryCreate(source.Url,UriKind.Absolute,out url)||(url.Scheme!="https"&&url.Scheme!="http")||
      url.UserInfo!=""||!seen.Add(new UriBuilder(url){Fragment=""}.Uri.AbsoluteUri))continue;
   DateTimeOffset published;
   string date=DateTimeOffset.TryParse(source.Date,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out published)?
    published.UtcDateTime.ToString("yyyy-MM-dd"):"";
   found.Add(new HotspotSource{Title=Clean(source.Title==""?url.Host:source.Title,150),Url=url.AbsoluteUri,
    Date=date,Excerpt=Clean(source.Excerpt,560),Site=source.Site==""?url.Host:Clean(source.Site,90)});
  }
  return found;
 }

 static string Clean(string value,int max){
  value=Regex.Replace(value??"",@"\[([^\]]*)\]\([^)]+\)","$1");
  value=Regex.Replace(value,@"https?://\S+","",RegexOptions.IgnoreCase);
  return Local.Cut(Regex.Replace(value,@"\s+"," ").Trim(),max);
 }
}
}
