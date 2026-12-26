#if CHECK
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
namespace Shiyan {
partial class Studio {
 void DiscoverProof(){
  var rows=Enumerable.Range(1,6).Select(i=>"<item><title>测试新闻"+i+"</title><link>https://www.chinanews.com.cn/test/"+i+".shtml</link><description>一段带有日期和数字的测试摘要 "+i+"。</description><pubDate>"+DateTime.UtcNow.AddHours(-i).ToString("R",CultureInfo.InvariantCulture)+"</pubDate></item>").ToList();
  rows.Add(rows[0]);rows.Add(rows[1].Replace("www.chinanews.com.cn","example.invalid"));
  var news=Discovery.Unique(Discovery.News("<rss><channel>"+string.Concat(rows)+"</channel></rss>"));
  Require(news.Count==6&&news[0].Link.Contains("1.shtml"),"deduplicate and preserve RSS order");
  string html="<!--s-data:"+Local.Json().Serialize(new{data=new{cards=new[]{new{content=Enumerable.Range(1,5).Select(i=>new{word="实时热点"+i,desc="榜单自带的简短内容摘要。",rawUrl="https://www.baidu.com/s?wd="+i}).ToArray()}}}})+"-->";
  Require(Discovery.Trends(html).Count()==5,"parse five trend briefs");
  string result="var docArr = "+Local.Json().Serialize(new[]{new{title="公开<em>报道</em>",content_without_tag="用于手动搜索的摘要内容。",url="http://www.chinanews.com.cn/example",createtime=DateTime.UtcNow.AddHours(7).ToString("yyyy-MM-dd HH:mm:ss")}})+";";
  Require(Discovery.SearchResults(result,7).Single().Title=="公开报道","parse manual search results");
  var snapshot=Discovery.Snapshot(false,"测试搜索",news);
  Require(snapshot.Done&&snapshot.Summary.Contains("测试新闻5")&&!snapshot.Summary.Contains("测试新闻6")&&!snapshot.CompactResearchResults,"save five public results");
  var previous=new Job{Title="旧材料",Article="第一版",EditedMarkdown="用户最新编辑的正文"};
  var rewrite=Discovery.Reuse(previous,false,false,"");
  Require(rewrite.Id!=previous.Id&&rewrite.Original==previous.EditedMarkdown&&!rewrite.UseWeb,"reuse separate record");
  string text=Researcher.Gather(rewrite,null,s=>{},CancellationToken.None).GetAwaiter().GetResult();
  Require(text.Contains(previous.EditedMarkdown)&&!text.Contains(previous.Article),"offline rewrite source");
  var analysis=Discovery.Reuse(previous,true,true,"公开关键词");
  Require(analysis.Query=="公开关键词"&&analysis.Original==previous.EditedMarkdown&&analysis.UseWeb,"separate public and private material");
  var selected=new Job{Mode="新闻",SourceUrl=news[0].Link,Original=news[0].Cite};
  Require(Researcher.Gather(selected,null,s=>{},CancellationToken.None).GetAwaiter().GetResult().Contains(news[0].Link),"use selected result without a second search");
 }
}
}
#endif
