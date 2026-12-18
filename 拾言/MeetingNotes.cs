using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace Shiyan {
public class MeetingPoint{
 public int Id;
 public string Topic="",Kind="",Text="",Scope="",Evidence="",Owner="",Deadline="";
}

public class MeetingSection{
 public string Title="";
 public List<int> Ids=new List<int>();
}

public class MeetingTopic{
 public string Title="";
 public List<MeetingSection> Sections=new List<MeetingSection>();
}

public class MeetingNotes{
 public string Overview="";
 public List<MeetingTopic> Topics=new List<MeetingTopic>();
 public List<int> Decisions=new List<int>(),Actions=new List<int>(),Superseded=new List<int>();

 internal const string ExtractPrompt=
  "B · 从按时间排序的原始逐字稿片段提取会议要点。只返回 JSON 对象。格式为 " +
  "{\"points\":[{\"topic\":\"议题\",\"kind\":\"决议、任务、建议、举例、事实或待确认之一\",\"text\":\"一句关键内容\",\"scope\":\"适用小组或对象\",\"evidence\":\"连续照抄的原文\",\"owner\":\"责任人原文\",\"deadline\":\"期限原文\"}]}。" +
  "每个议题先提结论。事实、决议、任务与个人建议、试探方案、举例分开。明确谁在什么时候做什么才写责任人和期限，无法确认时留空。" +
  "保留发言顺序和后文的修正。原文称呼照抄，不校正或推断姓名。责任人和期限必须包含在该条原文证据中。每条证据使用一段连续原话，最多 180 字，禁止改写或用省略号拼接。各字段使用纯文本。";

 internal const string OrganizePrompt=
  "C · 把按时间排序的会议要点编成分层纪要。只返回 JSON 对象，格式为 " +
  "{\"overview\":\"一两句会议概述\",\"topics\":[{\"title\":\"议题\",\"sections\":[{\"title\":\"子议题\",\"ids\":[1,2]}]}],\"decisions\":[1],\"actions\":[2],\"superseded\":[]}。" +
  "数组只使用输入中的 id。主题先放当前交付与重要结论，其余按议题归并。每条有效要点归到一个子议题。概述不写人名，不引入新事实。" +
  "decisions 只选最终拍板的决议，精简去重。actions 收录全部仍有效的明确行动任务，每项只选一次，责任人与期限由程序显示。按原文区分小组，不把建议和举例当行动任务。" +
  "只有后文明确撤销或缩小范围时，才把被替代的旧要点 id 放进 superseded。没有任何决策或行动任务时，相应数组留空。";

 static readonly string[] Kinds={"决议","任务","建议","举例","事实","待确认"};
 static string OneLine(string value){return Regex.Replace(value??"",@"\s+"," ").Trim();}
 static string Display(string value){return OneLine(value).Replace("|","｜").Replace("**","");}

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
   var topic=OneLine(Local.S(row,"topic"));
   points.Add(new MeetingPoint{
    Topic=topic.Length==0?"会议讨论":topic,Kind=kind,Text=statement,Scope=OneLine(Local.S(row,"scope")),Evidence=quote,
    Owner=kind=="任务"?CitedField(row,"owner",quote):"",Deadline=kind=="任务"?CitedField(row,"deadline",quote):""
   });
  }
  if(rows.Count>0&&points.Count==0)throw new FormatException("要点缺少可核对的原文。");
  return points;
 }

 static string CitedField(D row,string field,string quote){
  var value=OneLine(Local.S(row,field));
  return value.Length>0&&quote.IndexOf(value,StringComparison.Ordinal)>=0?value:"";
 }

 internal static MeetingNotes Read(string json,IList<MeetingPoint> points){
  var fields=Local.Json().Deserialize<D>(json);
  object value;
  if(fields==null||!new[]{"topics","decisions","actions","superseded"}.All(
   key=>fields.TryGetValue(key,out value)&&value is System.Collections.IList))
   throw new FormatException("纪要缺少栏目。");
  var notes=Local.Json().Deserialize<MeetingNotes>(json);
  if(notes==null||notes.Topics==null||notes.Decisions==null||notes.Actions==null||notes.Superseded==null)
   throw new FormatException("纪要缺少栏目。");
  var byId=points.ToDictionary(p=>p.Id);
  var superseded=new HashSet<int>(notes.Superseded.Where(byId.ContainsKey));
  var used=new HashSet<int>();
  var topics=new List<MeetingTopic>();
  foreach(var topic in notes.Topics.Where(t=>t!=null&&OneLine(t.Title)!=""&&t.Sections!=null)){
   var ordered=new MeetingTopic{Title=OneLine(topic.Title)};
   foreach(var section in topic.Sections.Where(s=>s!=null&&OneLine(s.Title)!=""&&s.Ids!=null)){
    var ids=section.Ids.Where(id=>byId.ContainsKey(id)&&!superseded.Contains(id)&&used.Add(id)).ToList();
    if(ids.Count>0)ordered.Sections.Add(new MeetingSection{Title=OneLine(section.Title),Ids=ids});
   }
   if(ordered.Sections.Count>0)topics.Add(ordered);
  }
  foreach(var group in points.Where(p=>!used.Contains(p.Id)&&!superseded.Contains(p.Id)).GroupBy(p=>p.Topic)){
   var topic=topics.FirstOrDefault(t=>t.Title==group.Key);
   if(topic==null){topic=new MeetingTopic{Title=group.Key};topics.Add(topic);}
   foreach(var kind in group.GroupBy(p=>p.Kind))
    topic.Sections.Add(new MeetingSection{Title=kind.Key,Ids=kind.Select(p=>p.Id).ToList()});
  }
  if(topics.Count==0)throw new FormatException("纪要没有可用议题。");
  notes.Overview=OneLine(notes.Overview);
  notes.Topics=topics;
  notes.Decisions=notes.Decisions.Where(id=>byId.ContainsKey(id)&&!superseded.Contains(id)&&byId[id].Kind=="决议").Distinct().ToList();
  notes.Actions=notes.Actions.Where(id=>byId.ContainsKey(id)&&!superseded.Contains(id)&&byId[id].Kind=="任务").Distinct().ToList();
  return notes;
 }

 static string Statement(MeetingPoint point){
  var scope=Display(point.Scope);
  return (scope==""?"":"【"+scope+"】")+Display(point.Text);
 }

 internal string Render(IList<MeetingPoint> points,bool detailed){
  var byId=points.ToDictionary(p=>p.Id);
  var text=new StringBuilder();
  if(!detailed&&Overview!="")text.AppendLine("## 会议概述").AppendLine(Display(Overview)).AppendLine();
  if(!detailed&&Decisions.Count>0){
   text.AppendLine("## 关键决策");
   foreach(int id in Decisions)text.AppendLine("- "+Statement(byId[id]));
   text.AppendLine();
  }
  if(!detailed&&Actions.Count>0){
   text.AppendLine("## 行动任务");
   foreach(int id in Actions){
    var point=byId[id];
    text.AppendLine("- **"+Statement(point)+"**");
    text.AppendLine("  - 负责人："+(point.Owner==""?"原文未明确":Display(point.Owner))+
     "　期限："+(point.Deadline==""?"原文未明确":Display(point.Deadline))+"　原文见要点 "+point.Id);
   }
   text.AppendLine();
  }
  var featured=new HashSet<int>(Decisions.Concat(Actions));
  foreach(var topic in Topics){
   var sections=topic.Sections.Where(s=>detailed||s.Ids.Any(id=>!featured.Contains(id))).ToList();
   if(sections.Count==0)continue;
   text.AppendLine("## "+Display(topic.Title));
   foreach(var section in sections){
    text.AppendLine("### "+Display(section.Title));
    foreach(int id in section.Ids.Where(id=>detailed||!featured.Contains(id))){
     var point=byId[id];
     text.AppendLine("- "+(detailed?"**要点 "+id+" · "+point.Kind+"**　":"")+Statement(point));
     if(detailed)text.AppendLine("  - 原文：“"+Display(point.Evidence)+"”");
    }
   }
   text.AppendLine();
  }
  return text.ToString().Trim();
 }

 internal IEnumerable<KeyValuePair<string,List<string>>> Highlights(IList<MeetingPoint> points){
  var byId=points.ToDictionary(p=>p.Id);
  foreach(var topic in Topics.Take(4)){
   var ids=topic.Sections.SelectMany(s=>s.Ids).OrderBy(id=>Actions.Contains(id)||Decisions.Contains(id)?0:1);
   var lines=ids.Select(id=>Statement(byId[id])).Distinct().Take(2).ToList();
   if(lines.Count>0)yield return new KeyValuePair<string,List<string>>(Display(topic.Title),lines);
  }
 }
}
}
