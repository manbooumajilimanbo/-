using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Shiyan {
internal sealed class PublicPage {
 internal string Title,Body,Source;
 const int MaxBytes=4*1024*1024,MaxText=80000,MaxRedirects=5;
 const string InvalidUrl="请使用不含登录信息的公开 HTTPS 文章链接，或直接粘贴正文。";
 const string Blocked="该网页需要登录、验证或授权，请在浏览器中查看后粘贴正文。";
 const string NoText="未读到完整的文章正文。若网页需要动态加载或仅含图片、视频，请直接粘贴原文。";
 const string TooBig="网页过大或正文超过 8 万字，请粘贴需要整理的段落。";
 sealed class PageError:IOException {internal PageError(string message):base(message){}}

 internal static async Task<PublicPage> Read(string url,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct)){
   deadline.CancelAfter(TimeSpan.FromSeconds(20));
   try{
    var page=await Fetch(url,deadline.Token).ConfigureAwait(false);
    deadline.Token.ThrowIfCancellationRequested();
    return page;
   }catch(Exception ex){
    ct.ThrowIfCancellationRequested();
    if(deadline.IsCancellationRequested)throw new IOException("网页读取超时，请稍后重试或直接粘贴正文。");
    if(ex is PageError)throw;
    var web=ex as WebException;
    if(web!=null&&web.Response!=null){
     using(var response=(HttpWebResponse)web.Response){
      int code=(int)response.StatusCode;
      if(code==401||code==403)throw new IOException(Blocked);
      throw new IOException("网页无法读取（HTTP "+code+"），请检查链接或直接粘贴正文。");
     }
    }
    throw new IOException("无法读取网页，请检查网络与文章链接，或直接粘贴正文。");
   }
  }
 }

 internal static Uri CheckUrl(string url){
  if(!Researcher.PublicLink(url))throw new PageError(InvalidUrl);
  var uri=new Uri(url);
  string host=uri.IdnHost.TrimEnd('.');
  if(!host.Contains(".")||Uri.CheckHostName(host)!=UriHostNameType.Dns||
     !Researcher.PublicLink("https://"+host+"/")||Links.IsPlatform("https://"+host+"/"))
   throw new PageError(InvalidUrl);
  string path=WebUtility.UrlDecode(uri.AbsolutePath);
  if(Regex.IsMatch(path,@"(?i)(?:^|/)(?:login|signin|sign-in|passport|oauth2?|captcha|verify)(?:[./;]|$)"))
   throw new PageError(Blocked);
  string decoded=WebUtility.UrlDecode(path+WebUtility.UrlDecode(uri.Query));
  if(decoded.Any(char.IsControl)||Regex.IsMatch(decoded,@"(?i)(?:^|[/?&;])(?:[\w-]*token|jsessionid|sessionid|api[_-]?key|secret|password|signature|credential|jwt|passwd|auth)(?:/|=)"))
   throw new PageError(InvalidUrl);
  return uri;
 }

 internal static Uri Redirect(Uri previous,string location,int hops){
  Uri next;
  if(hops>=MaxRedirects||string.IsNullOrWhiteSpace(location)||location.Length>8192||
     location.Contains("\\")||location.Any(char.IsControl)||!Uri.TryCreate(previous,location,out next))
   throw new PageError("网页跳转异常，请直接粘贴最终的公开文章链接。");
  return CheckUrl(next.AbsoluteUri);
 }

 // Accept global unicast only. Refuse mixed DNS answers, including mapped IPv4 and tunnels.
 internal static bool PublicAddress(IPAddress ip){
  if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
  byte[] b=ip.GetAddressBytes();
  if(ip.AddressFamily==AddressFamily.InterNetworkV6){
   if((b[0]&0xe0)!=0x20||ip.ScopeId!=0)return false;
   if(b[0]==0x20&&(b[1]==2||b[1]==1&&(b[2]<2||b[2]==0x0d&&b[3]==0xb8)))return false;
   return !(b[0]==0x3f&&b[1]==0xff&&(b[2]&0xf0)==0);
  }
  int a=b[0],s=b[1],t=b[2];
  return !(a==0||a==10||a==127||a>=224||a==100&&s>=64&&s<=127||a==169&&s==254||
   a==172&&s>=16&&s<=31||a==192&&(s==168||s==0&&(t==0||t==2)||s==88&&t==99)||
   a==198&&(s==18||s==19||s==51&&t==100)||a==203&&s==0&&t==113);
 }

 internal static HttpWebRequest Request(Uri uri,IPAddress[] addresses){
  if(addresses.Length==0||!addresses.All(PublicAddress))throw new PageError(InvalidUrl);
  // Pin the checked address. Framework 4.8 uses Host for SNI and certificate identity.
  var address=addresses.FirstOrDefault(ip=>ip.AddressFamily==AddressFamily.InterNetwork)??addresses[0];
  var endpoint=new UriBuilder(uri){Host=address.ToString(),Fragment=""};
  var req=WebRequest.CreateHttp(endpoint.Uri);
  req.Host=uri.IdnHost;
  req.Proxy=null;
  req.AllowAutoRedirect=false;
  req.KeepAlive=false;
  req.CachePolicy=new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
  req.UserAgent="Huiyi/0.3.1 (Windows; article reader)";
  req.Accept="text/html, application/xhtml+xml, text/plain";
  req.Headers[HttpRequestHeader.AcceptLanguage]="zh-CN,zh;q=0.9,en;q=0.7";
  req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
  req.MaximumResponseHeadersLength=64;
  return req;
 }

 static async Task<PublicPage> Fetch(string url,CancellationToken ct){
  Uri uri=CheckUrl(url);
  var cancelled=Task.Delay(Timeout.Infinite,ct);
  for(int hops=0;;hops++){
   ct.ThrowIfCancellationRequested();
   var dns=Dns.GetHostAddressesAsync(uri.IdnHost);
   await Task.WhenAny(dns,cancelled).ConfigureAwait(false);
   ct.ThrowIfCancellationRequested();
   var req=Request(uri,await dns.ConfigureAwait(false));
   using(ct.Register(req.Abort))
   using(var response=(HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false)){
    int code=(int)response.StatusCode;
    if(code==301||code==302||code==303||code==307||code==308){
     uri=Redirect(uri,response.Headers[HttpResponseHeader.Location],hops);
     continue;
    }
    if(code!=200)throw new PageError(NoText);
    Plain(response.ContentType);
    if(response.ContentLength>MaxBytes)throw new PageError(TooBig);
    using(var stream=response.GetResponseStream()){
     byte[] bytes=await ReadBytes(stream,ct).ConfigureAwait(false);
     ct.ThrowIfCancellationRequested();
     return Parse(uri,bytes,response.ContentType,ct);
    }
   }
  }
 }

 internal static async Task<byte[]> ReadBytes(Stream stream,CancellationToken ct){
  using(var output=new MemoryStream()){
   var buffer=new byte[16384];
   int n;
   while((n=await stream.ReadAsync(buffer,0,buffer.Length,ct).ConfigureAwait(false))!=0){
    ct.ThrowIfCancellationRequested();
    if(output.Length+n>MaxBytes)throw new PageError(TooBig);
    output.Write(buffer,0,n);
   }
   return output.ToArray();
  }
 }

 internal static bool Plain(string type){
  string media=(type??"").Split(';')[0].Trim().ToLowerInvariant();
  if(media=="text/plain")return true;
  if(media=="text/html"||media=="application/xhtml+xml")return false;
  throw new PageError("链接内容不是 HTML 网页或纯文本，请粘贴文章正文。");
 }

 static string Decode(byte[] data,string type,bool plain){
  const string charset=@"(?i)\bcharset\s*=\s*['""]?\s*([\w.-]+)";
  var encoding=Regex.Match(type,charset);
  if(!encoding.Success&&!plain){
   string start=Encoding.ASCII.GetString(data,0,Math.Min(8192,data.Length));
   encoding=Regex.Match(start,@"(?i)<meta\b[^>]{0,512}?"+charset);
  }
  Encoding codec=null;
  if(data.Length>=3&&data[0]==239&&data[1]==187&&data[2]==191)codec=Encoding.UTF8;
  else if(data.Length>=2&&data[0]==255&&data[1]==254)codec=Encoding.Unicode;
  else if(data.Length>=2&&data[0]==254&&data[1]==255)codec=Encoding.BigEndianUnicode;
  else if(encoding.Success){
   string name=encoding.Groups[1].Value.ToLowerInvariant();
   if(name=="gb2312"||name=="gbk"||name=="gb_2312-80")name="GB18030";
   try{codec=Encoding.GetEncoding(name);}catch(ArgumentException){}
  }
  if(codec==null){
   try{return new UTF8Encoding(false,true).GetString(data);}
   catch(DecoderFallbackException){codec=Encoding.GetEncoding("GB18030");}
  }
  return codec.GetString(data).TrimStart('\uFEFF');
 }

 static readonly Regex Gate=new Regex(@"(?i)请先登录|请登录后|登录后(?:才可|方可|继续|即可|可|查看|阅读)|扫码登录|仅限会员|订阅后(?:可|才)|请完成(?:安全|人机|滑块)?验证|请拖动滑块|环境异常|访问过于频繁|访问受限|页面(?:不存在|已失效|无法访问)|内容已被删除|人机验证|verify (?:that )?you are (?:a )?human|just a moment\W*$|checking your browser|access denied|(?:log ?in|sign ?in|subscribe) to (?:read|continue|view)|enable javascript (?:and cookies |to )");
 static readonly Regex ErrorTitle=new Regex(@"(?i)^(?:(?:error\s*)?(?:40[01349]|429|50[0-4])\b|(?:page )?not found\b|forbidden\b|bad gateway\b|service unavailable\b|internal server error\b|security check\b|captcha\b|sign ?in\b|log ?in\b|登录|安全验证|验证码|请求失败|出错了)");
 static string Normalize(string text){
  return Regex.Replace(Regex.Replace(text,@"[^\S\n]+"," "),@" *\n[\n ]*","\n").Trim();
 }
 internal static PublicPage Parse(Uri uri,byte[] data,string type,CancellationToken ct){
  ct.ThrowIfCancellationRequested();
  bool plain=Plain(type);
  string input=Decode(data,type,plain);
  if(input.IndexOf('\0')>=0)throw new PageError(NoText);
  var page=new PublicPage{Source=uri.GetLeftPart(UriPartial.Path),Title=""};
  if(plain)page.Body=Normalize(input.Replace("\r\n","\n").Replace('\r','\n'));
  else new Article().Extract(input,page,ct);
  ct.ThrowIfCancellationRequested();
  string lead=page.Body.Substring(0,Math.Min(page.Body.Length,500));
  if(Gate.IsMatch(page.Title)||Gate.IsMatch(lead)||ErrorTitle.IsMatch(page.Title)||
     Regex.IsMatch(page.Body,@"(?i)(?:登录|订阅|付费).{0,6}(?:查看|阅读|解锁)(?:全部|全文|剩余|完整)|(?:sign in|subscribe) to (?:keep|continue) reading")||
     page.Body.Length<1000&&ErrorTitle.IsMatch(lead))
   throw new PageError("网页提示登录、验证或访问错误。请打开链接确认后粘贴完整正文。");
  if(page.Body.Length>MaxText)throw new PageError(TooBig);
  if(page.Body.Length<12||page.Body==page.Title||Links.OnlyLinks(page.Body)||
     !Regex.IsMatch(page.Body,@"\p{L}")||page.Body.Count(c=>c=='\uFFFD')>page.Body.Length/20)
   throw new PageError(NoText);
  if(page.Title.Length>180)page.Title=page.Title.Substring(0,180);
  page.Title=Links.Scrub(page.Title);
  page.Body=Links.Scrub(page.Body);
  return page;
 }

 // A single pass over inert HTML. Keep offsets into one text buffer so nested
 // article containers do not duplicate text or rescan the rest of the page.
 sealed class Article {
  static readonly HashSet<string> Void=new HashSet<string>("area base br col embed hr img input link meta param source track wbr".Split(' '));
  static readonly HashSet<string> Skip=new HashSet<string>("aside button canvas dialog footer form iframe nav noscript object option script select style svg template textarea video audio".Split(' '));
  static readonly HashSet<string> Block=new HashSet<string>("address article blockquote br dd div dl dt figcaption figure h1 h2 h3 h4 h5 h6 header hr li main ol p pre section table td th tr ul".Split(' '));
  static readonly Regex Attr=new Regex(@"\s([a-zA-Z0-9:_-]+)(?:\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+)))?");
  static readonly Regex Noise=new Regex(@"(?:^|[\s_-])(?:ads?|adsense|advert(?:isement|ising)?|adslot|banner|breadcrumb|comments?|cookie|disqus|footer|menu|nav(?:igation|bar)?|newsletter|pagination|popup|promo|recommend(?:ed|ation|ations)?|related|replies|share|sharing|sidebar|social|sponsor(?:ed)?|toolbar)(?:$|[\s_-])");
  static readonly Regex Content=new Regex(@"(?:^|\s)(?:(?:article|post|entry|story|news|detail|rich)[_-]?(?:body|content|text)|js_content|main[_-]?content|article)(?:$|\s)");
  sealed class Frame {
   internal string Name;
   internal bool Ignore;
   internal int Rank,Start;
  }
  readonly List<Frame> stack=new List<Frame>();
  readonly StringBuilder text=new StringBuilder();
  int rank,start,length;
  bool hasArticle;
  string title="",heading="",metaTitle="";
  bool Ignoring {get{return stack.Count!=0&&stack[stack.Count-1].Ignore;}}

  void Close(int index){
   for(int p=stack.Count-1;p>=index;p--){
    var f=stack[p];
    stack.RemoveAt(p);
    if(f.Ignore)continue;
    int size=text.Length-f.Start;
    if(f.Name=="h1"&&heading==""&&size<=512)heading=text.ToString(f.Start,size).Trim();
    if(f.Rank>0&&size>=12&&(f.Rank>rank||f.Rank==rank&&size>length)){
     rank=f.Rank;start=f.Start;length=size;
    }
    if(Block.Contains(f.Name))Break();
   }
  }
  void Break(){
   if(text.Length>0&&text[text.Length-1]!='\n')text.Append('\n');
  }
  void Open(string name,string attributes,bool selfClosing){
   if(name=="body"){Close(0);text.Clear();rank=start=length=0;heading="";hasArticle=false;}
   if(name=="p"&&stack.Count>0&&stack[stack.Count-1].Name=="p")Close(stack.Count-1);
   bool ignore=Ignoring||Skip.Contains(name);
   string labels="",property="",value="";
   if(!ignore){
    foreach(Match m in Attr.Matches(attributes)){
     string key=m.Groups[1].Value.ToLowerInvariant();
     string v=m.Groups[2].Value+m.Groups[3].Value+m.Groups[4].Value;
     if(key=="class"||key=="id"||key=="role"||key=="itemprop")labels+=" "+v.ToLowerInvariant();
     if(key=="property"||key=="name")property=v.ToLowerInvariant();
     if(key=="content")value=v;
     if(key=="hidden"||key=="aria-hidden"&&v.ToLowerInvariant()=="true"||
        key=="style"&&Regex.IsMatch(v,@"(?i)(?:display\s*:\s*none|visibility\s*:\s*hidden)"))ignore=true;
    }
    if(name=="meta"&&property=="og:title")metaTitle=WebUtility.HtmlDecode(value);
    if(Noise.IsMatch(labels)||name=="header"&&!stack.Any(f=>f.Rank>0))ignore=true;
   }
   if(Block.Contains(name)&&!Ignoring)Break();
   if(Void.Contains(name)||selfClosing)return;
   if(stack.Count>=256)throw new PageError(NoText);
   if(!ignore&&name=="article")hasArticle=true;
   int priority=name=="article"?3:Content.IsMatch(labels)?2:name=="main"||labels.Split(' ').Contains("main")?1:0;
   stack.Add(new Frame{Name=name,Ignore=ignore,Rank=priority,Start=text.Length});
  }
  internal void Extract(string html,PublicPage page,CancellationToken ct){
   int cursor=0;
   while(cursor<html.Length){
    ct.ThrowIfCancellationRequested();
    int tag=html.IndexOf('<',cursor);
    if(tag<0)tag=html.Length;
    if(!Ignoring&&tag>cursor){
     string part=WebUtility.HtmlDecode(html.Substring(cursor,tag-cursor));
     text.Append(part.Replace('\r',' ').Replace('\n',' '));
    }
    if(tag==html.Length)break;
    cursor=tag+1;
    if(String.CompareOrdinal(html,tag,"<!--",0,4)==0){
     int stop=html.IndexOf("-->",cursor,StringComparison.Ordinal);
     if(stop<0)break;
     cursor=stop+3;continue;
    }
    bool closing=cursor<html.Length&&html[cursor]=='/';
    if(closing)cursor++;
    int begin=cursor;
    while(cursor<html.Length&&(Char.IsLetterOrDigit(html[cursor])||html[cursor]=='-'||html[cursor]==':'))cursor++;
    if(begin==cursor&&cursor<html.Length&&html[cursor]!='!'&&html[cursor]!='?'){
     if(!Ignoring)text.Append('<');continue;
    }
    string name=html.Substring(begin,cursor-begin).ToLowerInvariant();
    int attrs=cursor;
    char quote='\0';
    for(;cursor<html.Length;cursor++){
     char c=html[cursor];
     if(quote!='\0'){if(c==quote)quote='\0';}
     else if(c=='>'||c=='<')break;
     else if(c=='"'||c=='\'')quote=c;
    }
    if(cursor==html.Length)break;
    if(html[cursor]!='>')continue;
    int end=cursor++;
    if(name=="")continue;
    if(closing){
     int p=stack.FindLastIndex(f=>f.Name==name);
     if(p>=0)Close(p);
     continue;
    }
    if(name=="script"||name=="style"||name=="title"||name=="textarea"){
     int stop=html.IndexOf("</"+name,cursor,StringComparison.OrdinalIgnoreCase);
     if(stop<0)break;
     if(name=="title"&&!Ignoring&&title==""&&stop-cursor<1024)
      title=WebUtility.HtmlDecode(html.Substring(cursor,stop-cursor));
     cursor=stop;continue;
    }
    if(end-attrs>65536)throw new PageError(TooBig);
    Open(name,html.Substring(attrs,end-attrs),html[end-1]=='/');
   }
   Close(0);
   if(hasArticle&&rank<3)throw new PageError(NoText);
   heading=Normalize(heading);
   page.Title=Normalize(title.Trim()!=""?title:metaTitle.Trim()!=""?metaTitle:heading);
   page.Body=Normalize(rank==0?text.ToString():text.ToString(start,length));
   if(heading!=""&&page.Body.StartsWith(heading+"\n",StringComparison.Ordinal)){
    page.Body=page.Body.Substring(heading.Length).Trim();
    if(page.Title=="")page.Title=heading;
   }
   if(page.Body==heading)throw new PageError(NoText);
  }
 }
}
}
