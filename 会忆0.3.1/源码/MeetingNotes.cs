using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace Shiyan {
public class MeetingPoint{
 public int Id;
 public string Topic="",Kind="",Text="",Scope="",Evidence="",Owner="",Deadline="",Time="";
 public List<string> People=new List<string>();
}

public class MeetingSection{
 public string Title="",Summary="";
 public List<int> Ids=new List<int>();
}

public class MeetingTopic{
 public string Title="";
 public List<MeetingSection> Sections=new List<MeetingSection>();
}

public class MeetingNotes{
 public string Title="",Overview="";
 public bool Draft;
 public List<MeetingTopic> Topics=new List<MeetingTopic>();
 public List<MeetingSection> Chapters=new List<MeetingSection>();
 public List<int> Decisions=new List<int>(),Actions=new List<int>(),Superseded=new List<int>();

 internal const string ExtractPrompt=
  "B · 从按时间排序的原始逐字稿片段提取会议要点。只返回 JSON 对象。格式为 " +
  "{\"points\":[{\"topic\":\"议题\",\"kind\":\"决议、任务、建议、举例、事实或待确认之一\",\"text\":\"一句关键内容\",\"scope\":\"适用小组或对象\",\"evidence\":\"连续照抄的原文\",\"owner\":\"责任人原文\",\"deadline\":\"期限原文\",\"people\":[\"原文中的个人姓名或称呼\"],\"time\":\"原文明示的章节时间戳\"}]}。" +
  "议题名应写出具体讨论对象，例如“职业规划项目的学生定位”。每个议题先提结论。事实、决议、任务与个人建议、试探方案、举例分开。明确谁在什么时候做什么才写责任人和期限，无法确认时留空。" +
  "保留发言顺序和后文的修正。原文称呼照抄，不校正或推断姓名。责任人和期限必须包含在该条原文证据中。每条证据使用一段连续原话，最多 180 字，禁止改写或用省略号拼接。记录本片段出现的个人姓名和称呼，尤其是该条涉及的人，照抄而不推断。topic、text、scope 写成无个人姓名的表述，可保留小组或职能。仅在证据开头确有逐字稿时间戳时填写 time，并在 evidence 中一同引用。各文字字段使用纯文本。";

 internal const string OrganizePrompt=
  "C · 把按时间排序的会议要点编成分层纪要。只返回 JSON 对象，格式为 " +
  "{\"title\":\"概括本次会议的标题\",\"overview\":\"一两句会议概述\",\"topics\":[{\"title\":\"议题\",\"sections\":[{\"title\":\"子议题\",\"summary\":\"一两句归纳性正文\",\"ids\":[1,2]}]}],\"decisions\":[1],\"actions\":[2],\"superseded\":[],\"chapters\":[{\"title\":\"阶段标题\",\"summary\":\"一两句说明这段讨论了什么、有什么结果\",\"ids\":[1,2]}]}。" +
  "数组只使用输入中的 id。总标题用一句短语概括这次会议的核心内容。议题和子议题标题写清具体对象或结论，例如“两周 Demo 的交付范围”，避免使用“项目讨论”“议题一”等通用标题，也不要把建议写成已决定的事。主题先放当前交付与重要结论，其余按议题归并。每条有效要点归到一个子议题。概述交代会议目的和核心结果。正文按议题归纳，保留关键信息、适用对象和条件，去掉反复陈述和泛泛评价。子议题 summary 写具体结论与必要背景，避免重复决策和任务栏目。所有标题和正文禁止使用人名或发言人编号，可用原文支持的小组或职能。" +
  "decisions 只选最终拍板的决议，精简去重。actions 收录全部仍有效的明确行动任务，每项只选一次，由程序显示期限和依据编号。按原文区分小组，不把建议和举例当行动任务。" +
  "只有后文明确撤销或缩小范围时，才把被替代的旧要点 id 放进 superseded。没有任何决策或行动任务时，相应数组留空。chapters 生成按发言顺序排列的智能摘要，按真实话题转折合并成若干阶段，短会可以只有一段。每段用有内容的标题和一两句摘要，ids 引用该段要点。相邻阶段不要重复。时间戳由程序读取，禁止自己生成。";

 static readonly string[] Kinds={"决议","任务","建议","举例","事实","待确认"};
 static string OneLine(string value){return Regex.Replace(value??"",@"\s+"," ").Trim();}
 static string Display(string value){return OneLine(value).Replace("|","｜").Replace("**","");}

 static string Heading(string value){
  return Local.Cut(Display(value).Trim('#','：',':','。','，',' '),36);
 }

 static bool HasSubject(string title){
  return title!=""&&!Regex.IsMatch(title,
   @"^(会议纪要|会议总结|会议概述|会议讨论|项目讨论|总结|要点|讨论事项|相关内容|其他(事项)?|议题[一二三四五六七八九十\d]+)$");
 }

 internal static List<MeetingPoint> ReadPoints(string json,string source){
  var result=Local.Json().Deserialize<D>(json);
  object value;
  if(result==null||!result.TryGetValue("points",out value)||!(value is System.Collections.IList))
   throw new FormatException("缺少要点列表。");
  var rows=(System.Collections.IList)value;
  var normalizedSource=OneLine(source);
  var points=new List<MeetingPoint>();
  foreach(D row in rows.OfType<D>()){
   var quote=OneLine(Local.S(row,"evidence"));
   var kind=Local.S(row,"kind");
   var statement=OneLine(Local.S(row,"text"));
   if(quote.Length==0||quote.Length>180||normalizedSource.IndexOf(quote,StringComparison.Ordinal)<0||
      statement.Length==0||!Kinds.Contains(kind))continue;
   var topic=Heading(Local.S(row,"topic"));
   points.Add(new MeetingPoint{
    Topic=HasSubject(topic)?topic:Heading(statement),Kind=kind,Text=statement,Scope=OneLine(Local.S(row,"scope")),Evidence=quote,
    Owner=kind=="任务"?CitedField(row,"owner",quote):"",Deadline=kind=="任务"?CitedField(row,"deadline",quote):"",
    People=ReadNames(row,normalizedSource),Time=ReadTime(Local.S(row,"time"),quote)
   });
  }
  if(rows.Count>0&&points.Count==0)throw new FormatException("要点缺少可核对的原文。");
  return points;
 }

 static List<string> ReadNames(D row,string source){
  object value;
  if(!row.TryGetValue("people",out value)||!(value is System.Collections.IList))return new List<string>();
  return ((System.Collections.IList)value).OfType<string>().Select(OneLine)
   .Where(name=>name.Length>=2&&name.Length<=32&&source.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0)
   .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
 }

 static string ReadTime(string value,string quote){
  if(!Regex.IsMatch(value,@"^(?:[0-9]{1,3}:)?[0-9]{1,2}:[0-5][0-9]$"))return "";
  return Regex.IsMatch(quote,@"^\[?"+Regex.Escape(value)+@"(?:\]|\s|$)")?value:"";
 }

 internal static Func<string,string> Anonymizer(IEnumerable<MeetingPoint> points){
  var names=points.SelectMany(p=>(p.People??new List<string>()).Concat(new[]{p.Owner}))
   .Where(n=>!string.IsNullOrWhiteSpace(n)&&!Regex.IsMatch(n,@"组$|团队$|部门$|学校$|学院$|^(导师|老师|助教|负责人|主持人|全体|大家|未明确|未提及)$")).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(n=>n.Length)
   .Select(n=>Regex.IsMatch(n,@"^[A-Za-z]")?@"(?<![A-Za-z0-9])"+Regex.Escape(n)+@"(?![A-Za-z0-9])":Regex.Escape(n))
   .Concat(new[]{@"(?:说话人|发言人|Speaker)\s*\d+"});
  var pattern=new Regex(string.Join("|",names),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  return value=>pattern.Replace(value??"","相关人员");
 }

 static string CitedField(D row,string field,string quote){
  var value=OneLine(Local.S(row,field));
  return value.Length>0&&quote.IndexOf(value,StringComparison.Ordinal)>=0?value:"";
 }

 internal static MeetingNotes Read(string json,IList<MeetingPoint> points){
  var fields=Local.Json().Deserialize<D>(json);
  object value;
  if(fields==null||!new[]{"topics","decisions","actions","chapters"}.Any(
   key=>fields.TryGetValue(key,out value)&&value is System.Collections.IList))
   throw new FormatException("纪要缺少栏目。");
  var notes=Local.Json().Deserialize<MeetingNotes>(json);
  if(notes==null)throw new FormatException("纪要缺少栏目。");
  notes.Draft=false;
  return Organize(notes,points);
 }

 internal static MeetingNotes FromSavedPoints(IList<MeetingPoint> points){
  return Organize(new MeetingNotes{
   Draft=true,Overview="已按保存的要点整理初稿。涉及时序修正的决策和任务，请结合原文复核。"
  },points);
 }

 static MeetingNotes Organize(MeetingNotes notes,IList<MeetingPoint> points){
  var redact=Anonymizer(points);
  var byId=points.ToDictionary(p=>p.Id);
  var superseded=new HashSet<int>((notes.Superseded??new List<int>()).Where(byId.ContainsKey));
  var used=new HashSet<int>();
  var topics=new List<MeetingTopic>();
  foreach(var topic in (notes.Topics??new List<MeetingTopic>()).Where(t=>t!=null&&OneLine(t.Title)!=""&&t.Sections!=null)){
   var ordered=new MeetingTopic{Title=Heading(redact(topic.Title))};
   foreach(var section in topic.Sections.Where(s=>s!=null&&OneLine(s.Title)!=""&&s.Ids!=null)){
    var ids=section.Ids.Where(id=>byId.ContainsKey(id)&&!superseded.Contains(id)&&used.Add(id)).ToList();
    if(ids.Count==0)continue;
    var title=Heading(redact(section.Title));
    ordered.Sections.Add(new MeetingSection{Title=HasSubject(title)?title:Heading(redact(byId[ids[0]].Text)),Summary=OneLine(redact(section.Summary)),Ids=ids});
   }
   if(ordered.Sections.Count==0)continue;
   if(!HasSubject(ordered.Title))ordered.Title=Heading(redact(byId[ordered.Sections[0].Ids[0]].Topic));
   topics.Add(ordered);
  }
  foreach(var group in points.Where(p=>!used.Contains(p.Id)&&!superseded.Contains(p.Id)).GroupBy(p=>Heading(redact(p.Topic)))){
   var topic=topics.FirstOrDefault(t=>t.Title==group.Key);
   if(topic==null){topic=new MeetingTopic{Title=group.Key};topics.Add(topic);}
   foreach(var kind in group.GroupBy(p=>p.Kind))
    topic.Sections.Add(new MeetingSection{Title=Heading(redact(kind.First().Text)),Ids=kind.Select(p=>p.Id).ToList()});
  }
  if(topics.Count==0)throw new FormatException("纪要没有可用议题。");
  notes.Title=Heading(redact(notes.Title));
  if(!HasSubject(notes.Title))notes.Title=topics[0].Title;
  notes.Overview=OneLine(redact(notes.Overview));
  notes.Topics=topics;
  notes.Decisions=(notes.Decisions??new List<int>()).Where(id=>byId.ContainsKey(id)&&!superseded.Contains(id)&&byId[id].Kind=="决议").Distinct().ToList();
  notes.Actions=(notes.Actions??new List<int>()).Where(id=>byId.ContainsKey(id)&&!superseded.Contains(id)&&byId[id].Kind=="任务").Distinct().ToList();
  notes.Chapters=(notes.Chapters??new List<MeetingSection>()).Where(c=>c!=null&&c.Ids!=null)
   .Select(c=>new MeetingSection{
    Title=Heading(redact(c.Title)),Summary=OneLine(redact(c.Summary)),
    Ids=c.Ids.Where(id=>byId.ContainsKey(id)&&!superseded.Contains(id)).Distinct().OrderBy(id=>id).ToList()
   }).Where(c=>c.Ids.Count>0&&c.Summary!="").OrderBy(c=>c.Ids[0]).ToList();
  foreach(var chapter in notes.Chapters)
   if(!HasSubject(chapter.Title))chapter.Title=Heading(redact(byId[chapter.Ids[0]].Topic));
  if(notes.Chapters.Count==0){
   notes.Chapters=topics.Select(topic=>{
    var ids=topic.Sections.SelectMany(section=>section.Ids).OrderBy(id=>id).ToList();
    return new MeetingSection{Title=topic.Title,Ids=ids,Summary=redact(Statement(byId[ids[0]]))};
   }).OrderBy(chapter=>chapter.Ids[0]).ToList();
  }
  return notes;
 }

 static string Statement(MeetingPoint point){
  var scope=Display(point.Scope);
  return (scope==""?"":"【"+scope+"】")+Display(point.Text);
 }

 internal string Render(IList<MeetingPoint> points,bool detailed,Func<MeetingTopic,string> afterTopic=null){
  if(detailed)return RenderPoints(points,true);
  var byId=points.ToDictionary(p=>p.Id);
  var redact=Anonymizer(points);
  var text=new StringBuilder();
  if(Overview!="")text.AppendLine(Draft?"## 初稿 · 待复核":"## 会议概述").AppendLine(Display(redact(Overview))).AppendLine();
  if(Chapters.Count>0){
   text.AppendLine("## 智能摘要");
   foreach(var chapter in Chapters){
    var time=byId[chapter.Ids[0]].Time;
    text.AppendLine("### "+(string.IsNullOrEmpty(time)?"":time+"　")+Display(redact(chapter.Title)));
    text.AppendLine(Display(redact(chapter.Summary)));
   }
   text.AppendLine();
  }
  if(Decisions.Count>0){
   text.AppendLine("## 关键决策");
   foreach(int id in Decisions)text.AppendLine("- "+redact(Statement(byId[id])));
   text.AppendLine();
  }
  if(Actions.Count>0){
   text.AppendLine("## 行动任务");
   foreach(int id in Actions){
    var point=byId[id];
    text.AppendLine("- **"+redact(Statement(point))+"**");
    text.AppendLine("  - 期限："+(point.Deadline==""?"原文未明确":Display(redact(point.Deadline))));
   }
   text.AppendLine();
  }
  var featured=new HashSet<int>(Decisions.Concat(Actions));
  foreach(var topic in Topics){
   var sections=topic.Sections.Where(s=>s.Ids.Any(id=>!featured.Contains(id))).ToList();
   bool featuredOnly=sections.Count==0;
   if(featuredOnly)sections=topic.Sections;
   if(sections.Count==0)continue;
   text.AppendLine("## "+Display(redact(topic.Title)));
   foreach(var section in sections){
    text.AppendLine("### "+Display(redact(section.Title)));
    if(section.Summary!=""){
     text.AppendLine("- "+Display(redact(section.Summary)));
     continue;
    }
    foreach(int id in section.Ids.Where(id=>featuredOnly||!featured.Contains(id))){
     var point=byId[id];
     var label="";
     if(Draft)
      label="【"+(point.Kind=="决议"?"决策候选":point.Kind=="任务"?"任务候选":point.Kind)+"】";
     text.AppendLine("- "+label+redact(Statement(point)));
    }
   }
   if(afterTopic!=null)text.AppendLine().AppendLine(afterTopic(topic));
   text.AppendLine();
  }
  return text.ToString().Trim();
 }

 internal string RenderPoints(IList<MeetingPoint> points,bool includeEvidence){
  var byId=points.ToDictionary(p=>p.Id);
  var text=new StringBuilder();
  // Group by topic and use the transcript order for the groups and items on this page.
  foreach(var topic in Topics.OrderBy(t=>t.Sections.SelectMany(section=>section.Ids).Min())){
   text.AppendLine("## "+Display(topic.Title));
   foreach(var section in topic.Sections.OrderBy(s=>s.Ids.Min())){
    text.AppendLine("### "+Display(section.Title));
    foreach(int id in section.Ids.OrderBy(id=>id)){
     var point=byId[id];
     text.AppendLine("- "+Statement(point));
     if(includeEvidence&&point.Evidence!="")
      text.AppendLine("  - 原文：“"+Display(point.Evidence)+"”");
    }
   }
   text.AppendLine();
  }
  return text.ToString().Trim();
 }

 internal List<string[]> TopicRows(MeetingTopic topic,IList<MeetingPoint> points,bool table){
  var byId=points.ToDictionary(p=>p.Id);
  var redact=Anonymizer(points);
  if(!table)return topic.Sections.Take(4).Select(section=>new[]{
   Display(redact(section.Title)),
   Display(redact(section.Summary!=""?section.Summary:Statement(byId[section.Ids[0]])))
  }).ToList();
  return topic.Sections.SelectMany(section=>section.Ids.Select(id=>byId[id])).Take(5).Select(point=>new[]{
   Display(redact(point.Scope!=""?point.Scope:point.Kind)),
   Display(redact(point.Text))+(point.Deadline==""?"":"（期限："+Display(redact(point.Deadline))+"）")
  }).ToList();
 }

 internal bool TopicUsesTable(MeetingTopic topic,IList<MeetingPoint> points){
  var ids=new HashSet<int>(topic.Sections.SelectMany(section=>section.Ids));
  var subset=points.Where(point=>ids.Contains(point.Id)).ToList();
  return topic.Sections.Count<2||subset.Any(point=>point.Deadline!="")||
   subset.Where(point=>point.Scope!="").Select(point=>point.Scope).Distinct().Count()>1;
 }

 internal string TopicTable(MeetingTopic topic,IList<MeetingPoint> points){
  var redact=Anonymizer(points);
  var text=new StringBuilder("### "+Display(redact(topic.Title))+"\n\n| 对象或类别 | 要点 |\n| --- | --- |\n");
  foreach(var row in TopicRows(topic,points,true))text.AppendLine("| "+row[0]+" | "+row[1]+" |");
  return text.ToString();
 }

 internal IEnumerable<KeyValuePair<string,List<string>>> Highlights(IList<MeetingPoint> points){
  var byId=points.ToDictionary(p=>p.Id);
  var redact=Anonymizer(points);
  foreach(var topic in Topics.Take(4)){
   var ids=topic.Sections.SelectMany(s=>s.Ids).OrderBy(id=>Actions.Contains(id)||Decisions.Contains(id)?0:1);
   var lines=ids.Select(id=>redact(Statement(byId[id]))).Distinct().Take(2).ToList();
   if(lines.Count>0)yield return new KeyValuePair<string,List<string>>(Display(redact(topic.Title)),lines);
  }
 }
}
}
