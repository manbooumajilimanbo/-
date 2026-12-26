#if CHECK
using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Collections.Generic;
namespace Shiyan {
partial class Studio {
 sealed class SummaryStub:HttpMessageHandler {
  public int Count;
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage m,CancellationToken ct){
   Require(m.RequestUri.AbsolutePath.EndsWith("chat/completions"),"no delegated link fetch");
   string text=await m.Content.ReadAsStringAsync();
   Require(!text.Contains("EXAMPLE_PARAM")&&!text.Contains("xsec_token")&&!text.Contains("https://"),"no raw link in article analysis");
   if(Count==0)Require(text.Contains("九点开放")&&text.Contains("三点")&&text.Contains("原文编辑"),"prompt is about the article");
   var reply=new[]{"周末书展九点开放。","## 参观安排\n周末书展九点开放。","| 活动 | 时间 |\n|---|---|\n|书展|九点开放|",
    "{\"title\":\"书展\",\"nodes\":[{\"name\":\"活动\",\"detail\":\"书展\"},{\"name\":\"开门\",\"detail\":\"九点开放\"}],\"cards\":[]}"};
   var json=Local.Json().Serialize(new{choices=new[]{new{message=new{content=reply[Count++]},finish_reason="stop"}}});
   return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json,Encoding.UTF8,"application/json")};
  }
 }
 void LinksProof(){
  const string note="https://www.xiaohongshu.com/discovery/item/202612261112?xsec_token=EXAMPLE_PARAM&source=share";
  const string article="https://example.org/story?from=EXAMPLE_PARAM#section";
  const string content="周末书展在新馆举行，南门九点开放。";
  Require(Links.IsLinkInput(note)&&Links.Find("看这条笔记（"+note+"）。").Single()==note,"share punctuation");
  Require(Links.IsLinkInput("请帮我概括 "+article)&&Links.IsLinkInput("复制到小红书打开 http://xhslink.com/a/AbC"),"short shares");
  Require(!Links.IsLinkInput("甲：请看这份材料 "+article+"\n乙：我明天再总结。"),"conversation should not be treated as a link");
  Require(!Researcher.PublicLink("https://example.org/a?t%6fken=EXAMPLE_PARAM")&&!Researcher.PublicLink("https://127.0.0.1/"),"reject private query and address");
  Require(!Links.Scrub("甲："+note).Contains("EXAMPLE_PARAM"),"no tracking in conversation");
  Reset(new Job());
  Box("Input").Text="甲：请看这篇文章 "+article+"\n乙：我明天再总结。";
  Job selected;
  Require(PrepareLink(out selected)&&selected==null&&B("LinkChoice").IsVisible,"keep transcript with URL");
  Press(B("LinkChoice"));Require(PrepareLink(out selected)&&selected!=null,"manual switch to article");
  Box("Input").Text=article+"\n"+note;
  Require(!PrepareLink(out selected)&&!tools.ContainsKey("platform"),"one article at a time");
  Box("Input").Text=article;
  Box("Req").Text="总结成三点";
  Require(PrepareLink(out selected)&&selected.Mode=="链接"&&selected.Medium=="只做总结"&&selected.Query==article,"home link summary");
  WindowImage(w,"home-link");
  var saved=selected;
  var ct=CancellationToken.None;
  try{
   Researcher.TestPage=(url,c)=>Task.FromResult(new PublicPage{Source=article,Title="周末书展",Body=content});
   foreach(var job in new[]{selected,new Job{Mode="平台文章",SourceUrl=note,Title="书展",Medium="只做总结",Request="三点",Original=content,ArtCount=0}}){
    var stub=new SummaryStub();
    using(var api=new Deep(new Prefs{Key="test"},ct,stub)){
     Task.Run(()=>Flow.Run(job,api,(i,msg)=>{},ct)).GetAwaiter().GetResult();
    }
    Require(stub.Count==4&&job.Raw==content&&job.Done&&job.Summary.Contains("九点")&&job.Nodes.Count==2&&job.Designs.Count==0,"summary pipeline");
    var copy=Local.Read<Job>(Local.Place(job));
    Require(!Local.Json().Serialize(copy).Contains("EXAMPLE_PARAM")&&copy.Query==""&&copy.SourceUrl.IndexOf('?')<0,"saved job omits query");
    Require(Flow.Pictures(copy,"表格").Count==1,"table image even without cards");
   }
   Researcher.TestPage=(url,c)=>Task.FromResult(new PublicPage{Source=article,Title="网页",Body=article});
   var noText=new Job{Mode="链接",Query=article,Medium="只做总结"};
   bool refused=false;
   try{Researcher.Gather(noText,null,msg=>{},ct).GetAwaiter().GetResult();}
   catch(IOException){refused=true;}
   Require(refused&&!File.Exists(Local.Place(noText)),"URL-only content rejected");
  }finally{Researcher.TestPage=null;}
  Reset(new Job());View(saved,false);
  ChoosePage("表格");
  Require(F<StackPanel>("Images").Children.OfType<Image>().Any(),"rendered table");
  WindowImage(w,"article-table");
  ChoosePage("带回编辑");
  Require(draft.SingleArticle&&Box("Input").Text==content&&!preferLink,"reopen extracted article as text");
  Reset(new Job{Mode="链接",Original=article,Query=article,Medium="只做总结"});
  Box("Input").Clear();
  Require(!PrepareLink(out selected),"clearing a link prevents reuse of previous address");
  Reset(new Job());
  View(new Job{Mode="平台文章",Medium="只做总结",Raw=note,Topic=note,Summary="旧的错误总结",Done=true},false);
  ChoosePage("带回编辑");
  Require(preferLink&&!draft.Research&&draft.Topic==""&&Box("Input").Text==note&&B("Start").Content.ToString().Contains("读取原文"),"retry legacy article link");
  Reset(new Job());
  Console.WriteLine("PASS home URL, shares, conversation switching, local article extraction, summary, table, editing and privacy checks.");
 }
}
}
#endif