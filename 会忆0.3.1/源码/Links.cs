using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Net;
namespace Shiyan {
internal static class Links {
 // The navigation address is transient. Keep queries and fragments out of notes and prompts.
 static readonly Regex Pattern=new Regex(@"(?:https?://|(?<![a-z0-9_@./])(?:www\.|(?:xhslink\.com|xiaohongshu\.com|mp\.weixin\.qq\.com)/))[^\s<>""'，。；、！？（）【】《》「」“”‘’\u200b\ufeff]+",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static readonly Regex Command=new Regex(@"总结|提炼|整理|概括|分析|提取|归纳|解读|梳理|读一|读下|要点|翻译|摘要|写一|帮我|字以内|个重点|summari[sz]e|tldr",RegexOptions.IgnoreCase);
 static readonly Regex Share=new Regex(@"复制.{0,8}(?:打开|前往|到)|打开.{0,5}小红书|小红书.{0,8}(?:查看|分享)|发布了.{0,6}笔记|发现一篇|分享给你|快来看|小红书[！!]",RegexOptions.IgnoreCase);
 static string Normalize(string hit){
  var s=WebUtility.HtmlDecode(hit.TrimEnd('.','!',']',',',';',':','}'));
  if(s.EndsWith(")")&&s.Count(c=>c=='(')<s.Count(c=>c==')'))s=s.TrimEnd(')');
  if(!s.Contains("://"))s="https://"+s;
  if(s.StartsWith("http://",StringComparison.OrdinalIgnoreCase))s="https://"+s.Substring(7);
  return s;
 }
 internal static string[] Find(string text){
  return Pattern.Matches(text??"").Cast<Match>().Select(m=>Normalize(m.Value)).Distinct(StringComparer.Ordinal).ToArray();
 }
 internal static bool OnlyLinks(string text){
  return Pattern.IsMatch(text??"")&&!Regex.IsMatch(Pattern.Replace(text??"",""),@"[\p{L}\d]");
 }
 internal static bool IsLinkInput(string text){
  if(string.IsNullOrWhiteSpace(text)||!Pattern.IsMatch(text))return false;
  string rest=Pattern.Replace(text," ").Trim();
  if(!Regex.IsMatch(rest,@"[\p{L}\d]"))return true;
  if(rest.Length>1200)return false;
  if(Share.IsMatch(rest))return true;
  if(Regex.Matches(rest,@"(?m)^\s*[^\r\n：:]{1,14}[：:]").Count>=2)return false;
  if(Command.IsMatch(rest)&&rest.Length<=400)return true;
  if(Regex.Replace(rest,@"我的|网页|文章|原文|笔记|分享|地址|链接|网址|内容|小红书|微信|公众号|请看|见|来自|source|url|link|[\s\d\p{P}]", "",RegexOptions.IgnoreCase).Length==0)return true;
  if(rest.Length>120||rest.IndexOfAny(new[]{'\r','\n'})>=0||Regex.IsMatch(rest,@"[。！？；]|^.{1,12}[：:]\s*\S"))return false;
  return rest.Length<=20||Regex.IsMatch(text,@"(?i)xhslink\.com/|xiaohongshu\.com/|mp\.weixin\.qq\.com/");
 }
 internal static string Request(string text,string more){
  string extra=Pattern.Replace(text??""," ").Trim(' ','\n','\r','\t','，',',','：',':','。','【','】','(',')','<','>');
  if(Share.IsMatch(extra))extra=string.Join("\n",Regex.Split(extra,@"[\r\n]+").Where(x=>!Share.IsMatch(x)&&Command.IsMatch(x)));
  else if(!Command.IsMatch(extra)&&!Regex.IsMatch(extra,@"\d+\s*字|分.{0,4}点|用.{1,6}文|列出|改写|写成|缩写"))extra="";
  return Scrub(string.Join("\n",new[]{extra.Trim(),(more??"").Trim()}.Where(x=>x.Length>0).Distinct()));
 }
 internal static string Scrub(string text){
  return Pattern.Replace(text??"",m=>{
   Uri u;
   if(!Uri.TryCreate(Normalize(m.Value),UriKind.Absolute,out u)||u.UserInfo!=""||u.Host.Length==0)return "（链接）";
   if(Workspace.IsArticle(u))return Workspace.PublicSource(u);
   if(u.Host=="xhslink.com"||u.Host=="www.xhslink.com")return "（小红书分享）";
   return m.Value.IndexOfAny(new[]{'?','#'})<0?m.Value:u.GetLeftPart(UriPartial.Path);
  });
 }
 internal static bool IsPlatform(string url){
  Uri u;return Uri.TryCreate(url,UriKind.Absolute,out u)&&(Workspace.IsRed(u)||u.Host=="mp.weixin.qq.com");
 }
 internal static bool IsPublic(string raw){
  Uri u;
  if(string.IsNullOrWhiteSpace(raw)||raw.Length>8192||raw.Contains("\\")||raw.Any(char.IsControl)||
   !Uri.TryCreate(raw,UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo!=""||u.IsLoopback||!u.IsDefaultPort||u.HostNameType!=UriHostNameType.Dns||
   !u.Host.Contains(".")||Regex.IsMatch(u.Host,@"(?:^|\.)(?:local|localhost|internal|intranet|home|lan|corp|arpa)\.?$",RegexOptions.IgnoreCase))return false;
  foreach(var pair in WebUtility.UrlDecode(u.Query.TrimStart('?')).Split('&',';')){
   string key=pair.Split('=')[0].Trim();
   if(Regex.IsMatch(key,@"(?i)token|auth|secret|passw(?:or)?d|pwd|credential|ticket|signature|session|cookie|api[_-]?key|private[_-]?key|x-amz-|^(?:key|code|sig|sid|jwt|sk|sign)$"))return false;
  }
  return true;
 }
}
}
