#if CHECK
using System;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
namespace Shiyan {
partial class Studio {
 void PublicPageProof(){
  var ct=CancellationToken.None;
  var uri=PublicPage.CheckUrl("https://example.org/news/23?from=chat#part");
  Func<string,PublicPage> parse=html=>PublicPage.Parse(uri,Encoding.UTF8.GetBytes(html),"text/html",ct);
  Action<Action,string> reject=(call,label)=>{
   try{call();}catch(IOException e){Require(e.Message.Contains("。")&&!e.Message.Contains("secret"),label+" message");return;}
   throw new Exception(label);
  };
  string sample="<html><head><title>研究 &amp; 观察</title><script>const x='<article>脚本内容</article>';</script></head>"+
   "<body><nav>网站导航</nav><main>目录<article><header><h1>研究与观察</h1></header>"+
   "<p data-title='1 > 0'>杭州的<b>第一场</b>雪，气温下降&#x4E24;度。</p>"+
   "<div class='ad-box'>广告</div><div hidden>隐藏</div><p aria-hidden='true'>隐藏</p>"+
   "<p style='display: none'>隐藏</p><style>排版</style><!-- 注释 --><p>第二段&nbsp;文字<br/>第三行。</p>"+
   "<div class='comments'>评论</div><aside>推荐</aside></article>下一篇</main><footer>页脚</footer></body></html>";
  var page=parse(sample);
  Require(page.Title=="研究 & 观察"&&page.Body=="杭州的第一场雪，气温下降两度。\n第二段 文字\n第三行。","article boundaries, breaks, entities and hidden text");
  Require(page.Source=="https://example.org/news/23","safe final source");
  const string body="春天的展览周末开幕，读书会在周日上午十点举行。";
  Require(parse("<header>站点</header><main><p>"+body+"</p></main>结束").Body==body,"main selection");
  string legacy="<meta charset=gbk><div class='post-content'>"+body+"</div>页脚";
  Require(PublicPage.Parse(uri,Encoding.GetEncoding("GB18030").GetBytes(legacy),"text/html",ct).Body==body,"legacy Chinese encoding");
  Require(PublicPage.Plain("text/plain; charset=utf-8")&&!PublicPage.Plain("application/xhtml+xml"),"article types");
  var plain=PublicPage.Parse(uri,Encoding.UTF8.GetBytes("甲 < 乙 &amp;\r\n"+body),"text/plain",ct);
  Require(plain.Body=="甲 < 乙 &amp;\n"+body,"preserve plain text");
  reject(()=>PublicPage.Plain("image/jpeg"),"unsupported media");
  reject(()=>parse("<title>安全验证</title><div>为了保护你的账户安全，请完成验证。</div>"),"captcha");
  reject(()=>parse("<title>404 Not Found</title><main>"+body+"</main>"),"soft error");
  reject(()=>parse("<article>请先登录后查看全部内容，立即注册或扫码。</article>"),"login required");
  reject(()=>parse("<article><h1>标题足够长但没有任何文章正文</h1><img src='a'></article>"),"image only");
  reject(()=>parse("<main>这些内容仅为页面导航或推荐内容<article><img src='a'></article></main>"),"empty article amid other content");
  reject(()=>parse("<article>"+new string('中',800)+"订阅后阅读全文</article>"),"paywall after preview");
  reject(()=>parse("<article>https://example.org/one?from=secret</article>"),"URL only");
  reject(()=>parse("<article>"+new string('中',80001)+"</article>"),"oversize text");
  using(var large=new MemoryStream(new byte[4*1024*1024+1]))
   reject(()=>PublicPage.ReadBytes(large,ct).GetAwaiter().GetResult(),"response byte limit");
  foreach(string address in new[]{"0.0.0.0","127.0.0.1","10.2.3.4","100.65.0.1","169.254.169.254","172.16.2.3","192.168.3.4","198.18.0.1","224.0.0.1","::","::1","::ffff:192.168.2.1","fc00::4","fe80::7","ff02::1","2001:db8::1","2002::a"})
   Require(!PublicPage.PublicAddress(IPAddress.Parse(address)),"nonpublic address "+address);
  var ip=IPAddress.Parse("8.8.8.8");
  Require(PublicPage.PublicAddress(ip)&&PublicPage.PublicAddress(IPAddress.Parse("2606:4700:4700::1111")),"global addresses");
  reject(()=>PublicPage.Request(uri,new[]{ip,IPAddress.Loopback}),"mixed DNS answers");
  var request=PublicPage.Request(uri,new[]{ip});
  Require(request.RequestUri.Host==ip.ToString()&&request.Host=="example.org"&&request.RequestUri.PathAndQuery==uri.PathAndQuery&&
   request.RequestUri.Fragment==""&&request.Proxy==null&&request.CookieContainer==null&&request.Credentials==null&&!request.AllowAutoRedirect,
   "pin endpoint without credentials or implicit redirects");
  Require(PublicPage.Redirect(uri,"../story",1).AbsoluteUri=="https://example.org/story","relative redirect");
  foreach(string target in new[]{"http://example.org/a","https://localhost/a","//192.168.0.1/a","//server.local/","//user:secret@example.org/",
   "//example.org/login","/p?access_token=secret","/p?s%69gnature=secret","/p?next=url%3Ftoken%3Dsecret","/token/secret","https://mp.weixin.qq.com/s/abc"})
   reject(()=>PublicPage.Redirect(uri,target,0),"unsafe redirect "+target);
  reject(()=>PublicPage.Redirect(uri,"/again",5),"redirect limit");
  bool stopped=false;
  try{PublicPage.Read(uri.AbsoluteUri,new CancellationToken(true)).GetAwaiter().GetResult();}
  catch(OperationCanceledException){stopped=true;}
  Require(stopped,"cancel before DNS");
 }
}
}
#endif
