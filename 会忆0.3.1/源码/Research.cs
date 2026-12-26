using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using D=System.Collections.Generic.Dictionary<string,object>;
namespace Shiyan {
public partial class Job {
 public string Mode="对话",SourceUrl="",Style="松林",SearchTerms="",ImageNote="";
 public int Limit=12,ArtCount=3;
 public bool MapEnabled=true,RestrictLength=true,UseWeb=false;
 public List<Poster> Designs=new List<Poster>();
 public bool Research {get{return Mode!="对话";}}
 internal bool SingleArticle {get{return Mode=="链接"||Mode=="平台文章"||Mode=="已有文章";}}
 internal bool CompactResearchResults {get{return Done&&Research&&Medium!="只做总结"&&Mode!="平台文章"&&Mode!="已有文章"&&Mode!="检索记录"&&Mode!="本地记录";}}
}
partial class Deep {
 public Task<D> Lookup(string term,int count){return Call("v1/tools/search",new{query=term,count=count,need_content=true});}
}
static class Researcher {
 public static bool PublicLink(string raw){return Links.IsPublic(raw);}
 #if CHECK
 internal static Func<string,CancellationToken,Task<PublicPage>> TestPage;
 #endif
 static string Clip(string value,int n){return Local.Cut(Regex.Replace(value??"",@"\s+"," ").Trim(),n);}
 static string Best(params string[] items){return items.FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x))??"";}
 static string Canonical(Uri u){return u.GetLeftPart(UriPartial.Path).TrimEnd('/')+"?"+string.Join("&",u.Query.TrimStart('?').Split('&').Where(v=>!Regex.IsMatch(v,"^(utm_|spm=|from=|ref=)",RegexOptions.IgnoreCase)));}
 public static async Task<string> Gather(Job j,Deep api,Action<string> info,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  if(j.Mode=="本地记录"){
   if(string.IsNullOrWhiteSpace(j.Original))throw new IOException("这条本地记录没有可用正文，请重新选择。");
   string source="[1] 所选本地记录 · 仅作历史材料\n"+j.Original;
   if(!j.UseWeb)return source;
   if(string.IsNullOrWhiteSpace(j.Query))throw new IOException("请填写用于查找近期报道的公开关键词。");
   // The public search only sees the confirmed keyword, never the private document.
   var lookup=new Job{Mode="热点",Query=j.Query,Limit=Math.Max(2,j.Limit-1)};
   string live=await Gather(lookup,api,info,ct);
   j.SearchTerms=lookup.SearchTerms;
   return source+"\n\n近期公开报道\n"+Regex.Replace(live,@"(?m)^\[(\d{1,2})\] ",m=>"["+(int.Parse(m.Groups[1].Value)+1)+"] ");
  }
  if((j.Mode=="新闻"||j.Mode=="热点")&&PublicLink(j.SourceUrl)&&!string.IsNullOrWhiteSpace(j.Original)){
   j.SearchTerms=j.Query;
   return "[1] "+j.Original;
  }
  if(j.SingleArticle){
   if(j.Mode=="链接"&&String.IsNullOrWhiteSpace(j.Original)){
    if(!PublicLink(j.Query)||Links.IsPlatform(j.Query))throw new IOException("请使用公开 HTTPS 文章链接。公众号和小红书请在平台页打开。");
    info("正在读取公开网页正文…");
    Func<string,CancellationToken,Task<PublicPage>> read=PublicPage.Read;
    #if CHECK
    if(TestPage!=null)read=TestPage;
    #endif
    var page=await read(j.Query,ct);
    ct.ThrowIfCancellationRequested();
    j.Original=page.Body??"";
    j.SourceUrl=page.Source??"";
    string title=Links.IsLinkInput(page.Title)?"":Links.Scrub(page.Title);
    if(String.IsNullOrWhiteSpace(j.Topic)||Links.IsLinkInput(j.Topic))j.Topic=Clip(Best(title,j.Original),100);
    j.Title=Clip(Best(title,j.Topic,j.Original),48);
   }
   if(String.IsNullOrWhiteSpace(j.Original)||Links.OnlyLinks(j.Original))throw new IOException("没有读到正文。请先打开文章确认内容，或粘贴原文再整理。");
   j.SourceUrl=PublicLink(j.SourceUrl)?new Uri(j.SourceUrl).GetLeftPart(UriPartial.Path):"";
   j.Original=Links.Scrub(j.Original).Trim();j.Request=Links.Scrub(j.Request);j.Angle=Links.Scrub(j.Angle);
   j.Query="";j.Topic=Links.IsLinkInput(j.Topic)?"":Links.Scrub(j.Topic);
   if(j.Topic=="")j.Topic=Clip(j.Original,50);
   j.Title=String.IsNullOrWhiteSpace(j.Title)||Links.IsLinkInput(j.Title)?Clip(j.Topic,36):Links.Scrub(j.Title);
   return "[1] "+j.Topic+"\n"+(j.SourceUrl==""?"":j.SourceUrl+"\n")+j.Original;
  }
  string q=Clip(j.Query,300);
  if(q=="")throw new IOException("请先填写检索词或想法。");
  bool recent=j.Mode=="新闻"||j.Mode=="热点";
  if(recent){
   info("正在检索近期公开报道…");
   try{
    var found=await Discovery.Browse(j.Mode=="热点",q,ct);
    if(found.Count>0){
     j.SearchTerms=q;
     return "检索于 "+DateTime.Now.ToString("yyyy-MM-dd HH:mm")+"  ·  "+q+"\n\n"+Discovery.Citations(found.Take(j.Limit));
    }
   }catch(IOException){/* Use the configured search provider if the public feed is unavailable. */}
   ct.ThrowIfCancellationRequested();
  }
  DateTime cutoff=DateTime.Today.AddDays(j.Mode=="热点"?-7:-30);
  string filter=recent?" after:"+cutoff.ToString("yyyy-MM-dd"):"";
  var terms=new List<string>{q};
  if(j.Mode=="想法"){
   info("拆解选题，规划检索关键词");
   string plan=await api.Chat("选题编辑。请把用户的写作想法转为三个短而不同的网页检索词组，分别查找主要问题、可靠数据、不同观点。不要写正文、网址或附加说明。仅返回 JSON 对象 {\"queries\":[{\"q\":\"词组\"}]}。",q,true);
   try{var qs=Local.Rows(Local.Json().Deserialize<D>(plan),"queries").Select(x=>Clip(Local.S(x,"q"),90)).Where(x=>x.Length>0).Distinct().Take(3).ToList();if(qs.Count>0)terms=qs;}catch(ArgumentException){}
  }else if(j.Mode=="热点")terms.Add(q+" 最新进展 讨论 焦点");
  else if(j.Mode=="新闻")terms.Add(q+" 权威报道 最新通报");
  else terms.Add(q+" 研究 数据 来源");
  j.SearchTerms=string.Join(" / ",terms);
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var titles=new HashSet<string>();
  var groups=new List<List<string>>();
  int quota=Math.Max(2,Math.Min(j.Limit,30));
  foreach(var term in terms){
   ct.ThrowIfCancellationRequested();
   info("检索 "+(groups.Count+1)+" / "+terms.Count+"   "+term);
   var result=await api.Lookup(term+filter,Math.Min(30,quota));
   var group=new List<string>();
   foreach(var row in Local.Rows(result,"results")){
    var url=Local.S(row,"url");Uri u;
    if(!Uri.TryCreate(url,UriKind.Absolute,out u)||(u.Scheme!="http"&&u.Scheme!="https")||u.IsLoopback||u.UserInfo!=""||u.HostNameType!=UriHostNameType.Dns)continue;
    string date=Best(Local.S(row,"date"),Local.S(row,"publish_date"));DateTime when;
    if(DateTime.TryParse(date,out when)){if(recent&&(when.Date<cutoff||when.Date>DateTime.Today.AddDays(1)))continue;date=when.ToString("yyyy-MM-dd");}
    else if(recent)continue;else date="日期待核对";
    var content=Clip(Local.S(row,"content"),Math.Min(3600,36000/quota));
    var summary=Clip(Best(Local.S(row,"summary"),Local.S(row,"snippet")),800);
    if(content==""&&summary=="")continue;
    string title=Clip(Best(Local.S(row,"title"),u.Host),130);
    if(!seen.Add(Canonical(u))||!titles.Add(title+"|"+Clip(summary==""?content:summary,32)))continue;
    string material=summary+(content!=""&&content!=summary?"\n正文节选  "+content:"");
    material=Regex.Replace(material,@"https?://[^\s<>\u4e00-\u9fff]+","");
    group.Add(title+"  ·  "+Best(Local.S(row,"site_name"),u.Host)+"  ·  "+date+"\n"+url+"\n"+material);
   }
   groups.Add(group);
  }
  var parts=new List<string>();
  for(int i=0;i<quota;i++)foreach(var group in groups)if(i<group.Count&&parts.Count<quota)parts.Add("["+(parts.Count+1)+"] "+group[i]);
  if(parts.Count==0)throw new IOException(recent?"时段内没有找到日期明确的报道，请尝试资料模式或更换关键词。":"没有可核对的搜索结果。请换个关键词重试。");
  return "检索于 "+DateTime.Today.ToString("yyyy-MM-dd")+"  ·  共 "+parts.Count+" 个去重来源\n"+j.SearchTerms+"\n\n"+string.Join("\n\n",parts);
 }
 public static string Body(string full){return Regex.Split(full??"",@"(?m)^## (?:热点来源|热点参考资料|参考资料|引用来源)\s*$")[0].Trim();}
 public static string Plain(string full){return Regex.Replace(Regex.Replace(full??"",@"(?m)^#{1,6}\s+",""),@"\*\*|__","").Trim();}
 public static string Title(string article,string backup){var m=Regex.Match(article??"",@"(?m)^#\s+([^\r\n]+)");return m.Success?Local.Cut(Plain(m.Groups[1].Value),60):backup;}
 public static int Count(string article){return Regex.Replace(Body(article),@"(?m)^#{1,6}[ \t]+[^\r\n]*|\[\d+\]|[^\p{L}\p{Nd}]","").Length;}
 public static string MaxLength(string body,int limit){
  if(Count(body)<=limit)return body;
  var lines=body.Replace("\r","").Split('\n');int n=0;
  var sb=new StringBuilder();
  foreach(string line in lines){
   if(Regex.IsMatch(line,@"^#{1,6}\s+")){if(n<limit)sb.AppendLine(line);continue;}
   string text=Regex.Replace(line,@"\[\d+\]","");int remain=limit-n;
   var letters=Regex.Matches(text,@"[\p{L}\p{Nd}]");
   if(letters.Count<=remain){n+=letters.Count;sb.AppendLine(line);continue;}
   int end=remain>0?letters[remain-1].Index+1:0;
   string last=text.Substring(0,end).Trim();
   int stop=last.LastIndexOfAny(new[]{'。','？','！','!','?'});
   if(stop>last.Length*.45)last=last.Substring(0,stop+1);else if(last.Length>0)last=last.TrimEnd('，','、','；','：','*')+"。";
   if(last!="")sb.AppendLine(last);
   break;
  }
  return Regex.Replace(sb.ToString().Trim(),@"(?:\s*#{1,6} [^\n]+)+\z","").Trim();
 }
 public static async Task Run(Job j,Deep api,Action<int,string> status,CancellationToken ct){
  Action save=()=>{ct.ThrowIfCancellationRequested();Local.SaveMeeting(j);};
  if(j.Title==""&&!j.SingleArticle)j.Title=Clip(Best(j.Topic,j.Query,j.Original),36);
  if(j.News==""){
   j.News=await Gather(j,api,s=>status(0,s),ct);j.Raw=j.SingleArticle?j.Original:j.News;
   if(j.Topic=="")j.Topic=Clip(j.Query,120);
   j.Clean=j.Raw;save();
  }
  if(j.Points==""){
   if(j.SingleArticle){
    status(1,"从原文提取要点");
    j.Points=await api.Chat("A · 原文编辑。只提取这篇文章或笔记具体说了什么。用简短列表保留原文中的主张、步骤、例子、数字和条件，分清作者观点和事实。按内容取舍，短文可只有一点。不要分析网址、传播方式、平台或页面参数，不要展开核查或补写原文没有的信息。",j.Brief+"\n\n原文开始\n"+j.Original+"\n原文结束");
   }else{
   status(1,"比对来源，提取事实和分歧");
   j.Points=await api.Chat("A · 资料研究员。按主题系统核对以下来源，提取核心事实、关键数字和时间，合并重复报道，标明冲突、尚未核实和信息空白。每一项保留对应的原始 [n] 编号。不要发明参考资料。",j.Brief+"\n"+j.News);
   }
   save();
  }
  if(j.Summary==""){
   if(j.SingleArticle){
    status(2,"整理文章脉络和关键信息");
    j.Summary=await api.Chat("B · 中文编辑。根据原文要点和用户要求写自然、易读的 Markdown 总结。先用一句话说清文章核心，再按原文脉络分组说明具体信息。教程突出操作顺序和注意事项，叙事交代经过与结果，观点文章讲清主张与理由。短笔记直接概括，不凑章节。保留原文有用的数字、前提和限制。不要添加来源核查、争议、网址分析、写作提纲、建议或占位栏目。",j.Brief+"\n\n原文要点\n"+j.Points);
   }else{
   status(2,"整理要点并规划文章结构");
   string structure=j.Mode=="本地记录"&&j.UseWeb?
    "说明原记录的时间背景。按最新变化、为何受到关注、与本地资料的异同、可能影响、待核实之处组织热点分析。报道数量不能直接作为热度指标，不得臆造热度或民意。":
    "分为核心观点、支持证据、争议与局限、写作提纲。";
   j.Summary=await api.Chat("B · 主编。仅根据材料给出 Markdown 分层总结。"+structure+"保留原 [n] 编号。不要补写事实。",j.Brief+"\n"+j.Points);
   }
   save();
  }
  if(j.Medium!="只做总结"&&j.Article==""){
   status(3,"撰写文章并核对字数");
   j.Article=await Writing.Compose(j.Topic,j.Angle,j.Request,j.Medium,j.Target,j.Summary,j.Points,j.News,(r,u)=>api.Chat(r,u),s=>status(3,s),ct);
   j.Title=Title(j.Article,j.Title);save();
  }
  if(j.Tables==""){
   status(3,j.SingleArticle?"整理原文要点表":"整理文章脉络与证据表");
   string columns=j.SingleArticle?"按文章内容选择两到四列，例如要点与具体说明，或步骤、做法与条件。每行给出有信息量的内容。不设置待核实、链接、争议等占位列。":"整理文章的章节、重点、依据、待核实之处。";
   j.Tables=await api.Chat("D · 仅生成一张 Markdown 表格。"+columns+"每行首尾都用竖线，用 |---|---| 形式的表头分隔线。禁止添加新事实。",Body(j.Article)+"\n"+j.Summary);save();
  }
  if(j.ArtCount>0||j.MapEnabled){
   status(4,j.ArtCount==0?"绘制文章结构图":"为成稿设计封面、配图和结构");
   await Art(j,api,ct);
  }
  j.Done=true;save();
 }
 public static async Task Art(Job j,Deep api,CancellationToken ct){
  var article=Body(j.Article);if(article=="")article=j.Summary;
  var prompt="E · 视觉编辑。依据文章中真实出现的重点制作图文。为全文设计一个易读的封面标题，按文章逻辑设计 2 到 6 个节点，按顺序给出 "+Math.Max(1,j.ArtCount)+" 张独立图文，第一张为吸引人的小红书封面，其余每张只讲一个具体信息点。标题不超过 18 字，正文 30 至 65 字，节点名 12 字内，说明 50 字内。每张选择最贴题的插画 motif，可选 book 书本、city 城市、leaf 自然、chart 数据、sun 山川、planet 科技。只返回 JSON {\"title\":\"标题\",\"prompt\":\"排版思路\",\"nodes\":[{\"name\":\"章节\",\"detail\":\"重点\"}],\"cards\":[{\"title\":\"短标题\",\"body\":\"正文\",\"motif\":\"book\"}]}。";
  D data=null;
  for(int pass=0;pass<2;pass++){
   ct.ThrowIfCancellationRequested();
   var response=await api.Chat(prompt,j.ImageNote+"\n"+article,true);
   try{data=Local.Json().Deserialize<D>(response);}catch(ArgumentException){continue;}
   if((!j.MapEnabled||Local.Rows(data,"nodes").Any())&&(j.ArtCount==0||Local.Rows(data,"cards").Any()))break;
  }
  var cards=Local.Rows(data,"cards").Select(x=>new[]{Clip(Local.S(x,"title"),22),Clip(Local.S(x,"body"),85),Local.S(x,"motif")}).Where(x=>x[0]!=""&&x[1]!="").Take(j.ArtCount).ToList();
  var nodes=Local.Rows(data,"nodes").Select(x=>new[]{Clip(Local.S(x,"name"),16),Clip(Local.S(x,"detail"),80)}).Where(x=>x[0]!=""&&x[1]!="").Take(8).ToList();
  if((j.MapEnabled&&nodes.Count==0)||(j.ArtCount>0&&cards.Count==0))throw new IOException("配图内容未生成，请从记录继续。");
  var extra=nodes.Concat(Regex.Split(article,@"\n+").Where(t=>t.Length>16).Select(t=>new[]{Clip(j.Title,18),Clip(Plain(t),70)}));
  foreach(var v in extra){if(cards.Count>=j.ArtCount)break;if(!cards.Any(c=>c[1]==v[1]))cards.Add(new[]{v[0],v[1],"book"});}
  while(cards.Count<j.ArtCount)cards.Add(new[]{Clip(j.Title,18),Clip(Plain(article),65),"sun"});
  j.MapTitle=Clip(Best(Local.S(data,"title"),j.Title),24);j.Prompt=Local.S(data,"prompt");j.Cards=cards;j.Nodes=j.MapEnabled?nodes:new List<string[]>();
  j.Designs=cards.Count==0?new List<Poster>():Posters.Make(j);
 }
}
}
