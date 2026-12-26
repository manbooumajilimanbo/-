using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Shiyan {
static class Workspace {
 internal const string WechatHome="https://mp.weixin.qq.com/";
 internal const string RedNoteHome="https://www.xiaohongshu.com/explore";
 internal const string RedNotePublish="https://creator.xiaohongshu.com/publish/publish";
 internal static string Start(bool red,bool publish){return red?(publish?RedNotePublish:RedNoteHome):WechatHome;}
 internal static bool IsRed(Uri uri){return uri.Host=="xiaohongshu.com"||uri.Host.EndsWith(".xiaohongshu.com",StringComparison.Ordinal)||uri.Host=="xhslink.com"||uri.Host=="www.xhslink.com";}
 internal static bool Official(string value,out Uri url){
  return Uri.TryCreate(value,UriKind.Absolute,out url)&&url.Scheme=="https"&&url.IsDefaultPort&&url.UserInfo.Length==0&&
   new[]{"mp.weixin.qq.com","open.weixin.qq.com","weixin.qq.com","support.weixin.qq.com","www.xiaohongshu.com","xiaohongshu.com","creator.xiaohongshu.com","xhslink.com","www.xhslink.com"}.Contains(url.Host);
 }
 internal static bool IsArticle(Uri url){
  if(url.Host=="mp.weixin.qq.com")return Regex.IsMatch(url.AbsolutePath,@"^/s(?:/[\w-]+)?/?$");
  return (url.Host=="www.xiaohongshu.com"||url.Host=="xiaohongshu.com")&&
   Regex.IsMatch(url.AbsolutePath,@"^/(?:explore|discovery/item|search_result|user/profile/[a-zA-Z0-9_-]+)/[a-zA-Z0-9_-]{8,}/?$");
 }
 // Accept the official share text (including short links). Use the original address only to navigate.
 internal static string SharedArticle(string text){
  string[] links=Links.Find(text);
  if(links.Length!=1)return "";
  Uri url;string value=links[0];
  if(value.Length<=8192&&Official(value,out url)&&(IsArticle(url)||
     ((url.Host=="xhslink.com"||url.Host=="www.xhslink.com")&&url.AbsolutePath.Trim('/').Length>0)))return url.AbsoluteUri;
  return "";
 }
 // Never retain an authentication, tracking or sharing query string in a task or AI prompt.
 internal static string PublicSource(Uri url){
  if(!IsArticle(url))return "";
  string path=url.AbsolutePath.TrimEnd('/');
  if(!IsRed(url))return path=="/s"?"":WechatHome+path.TrimStart('/');
  return RedNoteHome+"/"+path.Substring(path.LastIndexOf('/')+1);
 }
 internal static bool IsEditor(Uri url){
  return (url.Host=="creator.xiaohongshu.com"&&Regex.IsMatch(url.AbsolutePath,@"^/publish/publish/?$"))||
   (url.Host=="mp.weixin.qq.com"&&Regex.IsMatch(url.AbsolutePath,@"^/cgi-bin/(?:appmsg|appmsg_edit|operate_appmsg)/?$"));
 }
 internal static string[] Manuscript(Job job){
  if(job==null)return new[]{"",""};
  if(job.EditedMarkdown==null&&job.Post!=null)return new[]{job.Post.Title??"",job.Post.Body??""};
  string text=job.EditedMarkdown??(string.IsNullOrWhiteSpace(job.Article)?job.Summary:job.Article)??"";
  return new[]{Markdown.Title(text,job.Title??""),Markdown.PlainText(Markdown.WithoutTitle(text))};
 }
 internal static string Images(Job job){
  var images=Flow.Pictures(job,"发布配图");
  var photos=job.Post==null?null:job.Post.Photos;
  if(images.Count==0&&(photos==null||photos.Count==0))return null;
  string path=Path.Combine(Local.At("导出"),"发布配图-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
  Directory.CreateDirectory(path);
  for(int i=0;i<images.Count;i++)File.WriteAllBytes(Path.Combine(path,"配图-"+(i+1).ToString("00")+".png"),images[i]);
  if(photos!=null)for(int i=0;i<photos.Count;i++)File.WriteAllBytes(Path.Combine(path,photos[i].FileName(i)),photos[i].Bytes());
  return path;
 }

 // The public discovery page exposes login as a dialog, not a stable separate URL.
 internal const string RedLoginScript=@"(function(){
  if(location.origin!=='https://www.xiaohongshu.com'||location.pathname!=='/explore')return;
  if(document.querySelector('.login-modal,.login-container,.login-mask'))return;
  const entry=Array.from(document.querySelectorAll('button.login-btn,.login-btn button,.login-btn'))
    .find(el=>!el.closest('form')&&el.getClientRects().length&&el.innerText.trim()==='登录');
  if(entry)entry.click();
 })()";

 // Restrict extraction to visible article elements. No page state, form values, comments or login data.
 internal const string PickScript=@"(function(){
 const red=/^(www\.)?xiaohongshu\.com$/.test(location.hostname);
 const wx=location.hostname==='mp.weixin.qq.com';
 if(location.protocol!=='https:' || !(wx && /^\/s(\/[\w-]+)?\/?$/.test(location.pathname) ||
    red && /^\/(explore|discovery\/item|search_result|user\/profile\/[\w-]+)\/[\w-]{8,}\/?$/.test(location.pathname)))return null;
 const visible=el=>el&&el.getClientRects().length&&(!el.checkVisibility||el.checkVisibility({checkOpacity:true,checkVisibilityCSS:true}))&&
   !el.closest('form,input,textarea,[contenteditable=true],[hidden],[aria-hidden=true]');
 const find=sel=>Array.from(document.querySelectorAll(sel)).find(visible);
 if(find('.login-modal,.login-container,.login-mask,.login-modal-wrapper,.captcha-container,.verify-container,#js_verify_container,.verify-content'))return {issue:'login'};
 const err=find('.access-wrapper,.error-message,.error-content,#js_msg_title,.weui-msg__title,.note-not-found');
 if(err&&/登录|验证|访问|异常|频繁/.test(err.innerText))return {issue:'login'};
 if(err&&/删除|失效|不存在|不可见|无法查看|无法浏览|不见了/.test(err.innerText))return {issue:'gone'};
 const title=find(wx?'#activity-name,.rich_media_title':'#detail-title,.note-content .title,.note-detail .title,.note-detail-title,.note-container h1');
 const name=title?(title.innerText||'').trim().slice(0,140):'';
 const article=wx?(find('#js_content')||find('.rich_media_content')||find('article')):
   (find('#detail-desc')||find('.note-content .desc,.note-detail .desc,.note-detail-desc,.note-content .note-desc,.note-text,.note-detail .description')||
   find('article[itemprop=articleBody],.note-content .content,.note-detail .note-text-wrapper'));
 const selection=window.getSelection();
 if(selection&&!selection.isCollapsed&&selection.rangeCount){
   const area=selection.getRangeAt(0), box=area.commonAncestorContainer;
   const region=box.nodeType===1?box:box.parentElement;
   if(visible(region)&&(article?article.contains(region):region.closest('.note-content,.rich_media_content,article'))&&
      !region.closest('.comments-container,.comment-item,aside,nav,footer,form')&&!region.querySelector('input,textarea,form,[contenteditable=true]'))
    return {title:name,body:selection.toString().trim().slice(0,80001),picked:true};
 }
 const noText=()=>({issue:red&&find('.note-slider img,.note-container .swiper-slide-active,.note-slider .swiper-slide-active,#noteContainer .swiper-slide-active,.note-detail .image-container img,.note-detail img.note-image,.note-detail-mask .swiper-slide-active img')?'image':'empty'});
 if(!article||article.querySelector('input,textarea,form,[contenteditable=true]')||article.closest('aside,.comment-item,.comments-container'))return noText();
 const text=(article.innerText||'').replace(/[\u200b\ufeff]/g,'').trim();
 if(/^(?:请先登录|请完成验证|登录后查看|登录后即可查看|请在微信客户端打开|访问过于频繁|环境异常|内容已被删除|该笔记暂时无法浏览)/.test(text))return {issue:'login'};
 const plain=text.replace(/#[^\s#]+/g,'').replace(/\[[^\]]{1,12}\]/g,'').trim();
 if(!/[\p{L}\p{N}]/u.test(plain))return noText();
 return {title:name,body:text.slice(0,80001),picked:false};
})()";

 // Only write empty, visible draft fields on the platform's composition page. No button clicks or submission.
 internal static string FillScript(string title,string body){
  return @"(function(title,body){
 const red=location.hostname==='creator.xiaohongshu.com'&&/^\/publish\/publish\/?$/.test(location.pathname);
 const wx=location.hostname==='mp.weixin.qq.com'&&/^\/cgi-bin\/(appmsg|appmsg_edit|operate_appmsg)\/?$/.test(location.pathname);
 if(location.protocol!=='https:'||(!red&&!wx))return '';
 const find=sel=>Array.from(document.querySelectorAll(sel)).find(el=>el.getClientRects().length&&el.checkVisibility({checkOpacity:true,checkVisibilityCSS:true})&&
    !el.closest('[hidden],[aria-hidden=true]')&&!el.disabled&&!el.readOnly);
 const a=find(red?'input[type=text][placeholder*=标题],.title-container input:not([type]),.titleInput input[type=text]':
    'input#title[type=text],textarea#title,#title[contenteditable=true]');
 const b=find(red?'.tiptap.ProseMirror[contenteditable=true],.ql-editor[contenteditable=true],.editor-content [contenteditable=true]':
    '#ueditor_0[contenteditable=true],#js_editor .ProseMirror[contenteditable=true],#ueditor_area [contenteditable=true],.edui-editor-body .ProseMirror[contenteditable=true]');
 function insert(el,text){
   if(!el||!text)return false;
   if(el.isContentEditable){
     if(el.innerText.trim()||el.querySelector('img,video,audio,iframe'))return false;
     el.focus();
     const selection=getSelection(),r=document.createRange();
     r.selectNodeContents(el);r.collapse(true);selection.removeAllRanges();selection.addRange(r);
     return document.execCommand('insertText',false,text)&&el.innerText.trim().length>0;
   }
   if(el.value.trim()||el.maxLength>=0&&el.maxLength<text.length)return false;
   const type=el instanceof HTMLTextAreaElement?HTMLTextAreaElement:HTMLInputElement;
   Object.getOwnPropertyDescriptor(type.prototype,'value').set.call(el,text);
   el.dispatchEvent(new Event('input',{bubbles:true}));
   el.dispatchEvent(new Event('change',{bubbles:true}));
   return el.value===text;
 }
 return (insert(a,title)?'标题':'')+(insert(b,body)?'正文':'');
})("+Local.Json().Serialize(title)+","+Local.Json().Serialize(body)+")";
 }
}
}
