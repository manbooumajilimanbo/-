#if CHECK
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace Shiyan {
partial class Studio {
 // Test build only. Serve static fixtures for every WebView request; no account, login or external posting.
 void InstallPlatformFixtures(CoreWebView2 browser){
  browser.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
  browser.WebResourceRequested+=(s,e)=>{
   Uri page=new Uri(e.Request.Uri);
   string html="<!doctype html><meta charset=utf-8><style>[contenteditable]{min-height:28px}</style>";
   if(page.Host=="xhslink.com"){
    html+="<script>setTimeout(()=>location.replace('https://www.xiaohongshu.com/discovery/item/202612261112?from=test'),140);</script>";
   }else if(page.AbsolutePath.EndsWith("/202612261112")){
    html+="<div id=detail-title>看展路线</div><div class=note-content></div><aside>评论</aside>"+
       "<script>setTimeout(()=>document.querySelector('.note-content').innerHTML='<div class=desc>周末书展从南门进入，九点开放。</div>',450)</script>";
   }else if(page.AbsolutePath.EndsWith("/202612261113")){
    html+="<div id=detail-desc>不能读取</div><div class=login-modal>请登录</div>";
   }else if(page.AbsolutePath.EndsWith("/202612261114")){
    html+="<div class=note-content><div id=detail-desc>#书展 #推荐</div></div><article>你可能喜欢</article>";
   }else if(page.AbsolutePath.EndsWith("/202612261115")){
    html+="<div class='note-slider'><img id=poster style='width:480px;height:250px'></div><script>"+
      "const canvas=document.createElement('canvas');canvas.width=960;canvas.height=500;const ctx=canvas.getContext('2d');"+
      "ctx.fillStyle='white';ctx.fillRect(0,0,960,500);ctx.fillStyle='black';ctx.font='bold 84px Microsoft YaHei';ctx.fillText('周末书展',60,175);ctx.fillText('上午九点开放',60,340);document.querySelector('#poster').src=canvas.toDataURL();</script>";
   }else if(page.Host=="mp.weixin.qq.com"&&Workspace.IsArticle(page))
    html+="<h1 id=activity-name>展览</h1><div id=js_content>本周有展览<span style='display:none'>隐藏</span></div><aside>其他</aside>";
   else if(page.Host=="www.xiaohongshu.com"&&Workspace.IsArticle(page))
    html+="<div id=detail-title>书展</div><p id=detail-desc>明天上午开幕</p><aside>评论</aside>";
   else if(Workspace.IsEditor(page))
    html+=Workspace.IsRed(page)?"<input type=text placeholder='请输入标题'><div class='tiptap ProseMirror' contenteditable=true></div>":
     "<input id=title type=text><div id=js_editor><div class=ProseMirror contenteditable=true></div></div>";
   else html+="<form><input value='表单'></form><div id=js_content>非正文</div>";
   e.Response=browser.Environment.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(html)),200,"OK","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
  };
 }
 static async Task WaitPlatform(Func<bool> done,string step){
  for(int i=0;i<250;i++){if(done())return;await Task.Delay(60);}
  throw new Exception("Platform test timeout: "+step);
 }
 static async Task LoadPlatform(WebView2 browser,string url){
  var core=browser.CoreWebView2;
  bool finished=false;
  EventHandler<CoreWebView2NavigationCompletedEventArgs> done=(s,e)=>{finished=e.IsSuccess&&core.Source==url;};
  try{core.NavigationCompleted+=done;core.Navigate(url);await WaitPlatform(()=>finished,"load "+url);}
  finally{core.NavigationCompleted-=done;}
 }
 async Task PlatformProof(){
  const string note="https://www.xiaohongshu.com/explore/202612261111";
  const string article="https://mp.weixin.qq.com/s/abc";
  Uri u;
  Require(!Workspace.Official("https://mp.weixin.qq.com.example.org/s/a",out u),"unapproved host");
  Require(Workspace.SharedArticle("分享 http://xhslink.com/a/AbC 。")=="https://xhslink.com/a/AbC","red short link");
  Require(Workspace.SharedArticle("https://mp.weixin.qq.com/cgi-bin/home")=="","dashboard cannot be pasted");
  Require(Workspace.PublicSource(new Uri(note+"?from=test#part"))==note,"clean public address");
  Require(Workspace.PublicSource(new Uri("https://mp.weixin.qq.com/s?ref=public"))=="","query-only link removed");
  var manuscript=Workspace.Manuscript(new Job{EditedMarkdown="# 新标题\n\n**文章**\n\n![配图](test.png)",Post=new PublishedPost{Title="旧稿"}});
  Require(manuscript[0]=="新标题"&&manuscript[1]=="文章","publish revised article");
  await ReadPlatform();
  var win=tools["platform"];
  try{
   Require(w.IsEnabled&&win.IsVisible,"nonmodal reading workspace");
   win.UpdateLayout();
   var web=Elements(win).OfType<WebView2>().Single();
   await WaitPlatform(()=>web.CoreWebView2!=null&&!string.IsNullOrEmpty(web.CoreWebView2.Source)&&web.CoreWebView2.Source.StartsWith(Workspace.WechatHome),"WebView2 initialization");
   await LoadPlatform(web,Workspace.WechatHome);
   Require(await web.ExecuteScriptAsync(Workspace.PickScript)=="null","login page ignored");
   await LoadPlatform(web,article);
   var button=Elements(win).OfType<Button>().First(b=>b.Content as string=="读取正文或选中的段落");
   Press(button);await WaitPlatform(()=>button.IsEnabled,"read article");
   Require(Elements(win).OfType<TextBox>().Any(t=>t.Text=="本周有展览"),"article extraction");
   await LoadPlatform(web,note);
   var read=await web.ExecuteScriptAsync(Workspace.PickScript);
   Require(read.Contains("明天上午开幕")&&!read.Contains("评论"),"note extraction");
   await web.ExecuteScriptAsync("const r=document.createRange();const b=document.querySelector('#detail-desc').firstChild;r.setStart(b,0);r.setEnd(b,2);getSelection().addRange(r);");
   var selected=await web.ExecuteScriptAsync(Workspace.PickScript);
   Require(selected.Contains("明天")&&!selected.Contains("上午开幕"),"manual selection");
   var body=Elements(win).OfType<TextBox>().Single(t=>t.Name=="ArticleBody");
   var req=Elements(win).OfType<TextBox>().Single(t=>t.Name=="ArticleRequest");
   var url=Elements(win).OfType<TextBox>().Single(t=>t.Name=="ArticleUrl");
   var run=Elements(win).OfType<Button>().Single(b=>b.Name=="ProcessArticle");
   var status=Elements(win).OfType<TextBlock>().Single(t=>t.Name=="ArticleStatus");
   await LoadPlatform(web,Workspace.RedNoteHome);
   body.Text="一起去看书展 http://xhslink.com/a/AbC 复制本条信息，打开小红书查看！";
   Require((string)run.Content=="读取链接正文","body share switches to extraction");
   Press(run);
   await WaitPlatform(()=>run.IsEnabled&&body.Text.Contains("南门"),"short link redirect and delayed article");
   Require(body.Text=="周末书展从南门进入，九点开放。"&&url.Text.EndsWith("202612261112")&&!tools.ContainsKey("settings"),"real body before summary");
   body.Text="https://www.xiaohongshu.com/explore/202612261113?xsec_token=example";
   Press(run);await WaitPlatform(()=>run.IsEnabled&&status.Text.Contains("验证"),"login gate");
   Require(body.Text==""&&running==null,"login stops before model");
   await LoadPlatform(web,"https://www.xiaohongshu.com/explore/202612261114");
   Require((await web.ExecuteScriptAsync(Workspace.PickScript)).Contains("empty"),"image only not read as comments");
   await LoadPlatform(web,"https://www.xiaohongshu.com/explore/202612261115");
   var ocr=Elements(win).OfType<Button>().First(b=>b.Content as string=="识别当前配图");
   await Task.Delay(420);
   Press(ocr);
   await WaitPlatform(()=>ocr.IsEnabled,"local image recognition");
   Require(body.Text.Contains("书展")&&body.Text.Contains("九点"),"picture-only OCR: "+status.Text+" "+body.Text);
   var firstImage=body.Text;
   Press(ocr);await WaitPlatform(()=>ocr.IsEnabled,"repeat recognition");
   Require(body.Text==firstImage,"do not duplicate image text");
   Console.WriteLine("PASS visible image Chinese OCR: "+firstImage);
   body.Clear();
   Reset(new Job());
   Box("Input").Text="帮我总结 "+note+"?xsec_token=example&from=local";
   Box("Req").Text="限制为三点";
   await Go();
   await WaitPlatform(()=>body.Text=="明天上午开幕"&&run.IsEnabled,"home -> existing reader");
   Require(req.Text.Contains("三点")&&req.Text.Contains("总结")&&!req.Text.Contains("xsec")&&url.Text==note,"home requests kept");
   body.Clear();url.Text=article;
   Press(Elements(win).OfType<Button>().First(b=>(string)(b.Content as string)=="打开并读取"));
   await WaitPlatform(()=>body.Text=="本周有展览"&&run.IsEnabled,"address bar automatic article");
   foreach(var editor in new[]{Workspace.RedNotePublish,Workspace.WechatHome+"cgi-bin/appmsg"}){
    await LoadPlatform(web,editor);
    var filled=await web.ExecuteScriptAsync(Workspace.FillScript("标题 ' 1","内容\n第二段"));
    Require(filled.Contains("标题正文"),"fill visible editor "+editor);
    Require(await web.ExecuteScriptAsync(Workspace.FillScript("替换","替换"))=="\"\"","preserve draft");
   }
   Console.WriteLine("Platform OK: offline articles, selection, edited draft, both editors, nonmodal login.");
  }finally{win.Close();}
  Reset(new Job{Original=note+"?xsec_token=EXAMPLE",Request="帮我概括"});
  await Go();
  win=tools["platform"];
  try{
   await WaitPlatform(()=>Elements(win).OfType<TextBox>().Any(t=>t.Name=="ArticleBody"&&t.Text=="明天上午开幕"),"home -> fresh reader");
   var run=Elements(win).OfType<Button>().Single(b=>b.Name=="ProcessArticle");
   string savedKey=prefs.Key; prefs.Key="";
   try {
    Press(run);await WaitPlatform(()=>tools.ContainsKey("settings"),"reviewed article before API setup");
    Require(draft.Original=="明天上午开幕"&&draft.SourceUrl==note&&draft.Topic=="书展"&&
     draft.Mode=="平台文章"&&draft.Request=="帮我概括"&&!Local.Json().Serialize(draft).Contains("EXAMPLE"),"reviewed clean draft");
   }finally{CloseTool("settings");prefs.Key=savedKey;}
  }finally{if(win.IsVisible)win.Close();Reset(new Job());}
  Console.WriteLine("PASS platform link from body, address and home, redirects, delayed content, login, images and parameter stripping.");
 }
}
}
#endif
