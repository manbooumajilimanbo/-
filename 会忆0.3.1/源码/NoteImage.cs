using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using Microsoft.Web.WebView2.Core;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
namespace Shiyan {
internal static class NoteImage {
 // Detect only the currently displayed note image. A screenshot is cropped in RAM and never saved.
 const string Bounds=@"(function(){
  if(!/^(www\.)?xiaohongshu\.com$/.test(location.hostname))return null;
  const visible=e=>e&&e.getClientRects().length&&(!e.checkVisibility||e.checkVisibility({checkOpacity:true,checkVisibilityCSS:true}))&&!e.closest('[hidden],[aria-hidden=true],form');
  if(Array.from(document.querySelectorAll('.login-modal,.login-container,.login-mask,.login-modal-wrapper,.captcha-container,.verify-container,#js_verify_container,.verify-content,dialog[open]')).some(visible))return null;
  const candidates=document.querySelectorAll('.note-slider .swiper-slide-active img,.note-container .swiper-slide-active img,.note-detail .swiper-slide-active img,.note-slider img,.note-detail .image-container img,.note-container .media-container img,.note-detail img.note-image,#noteContainer .swiper-slide-active img,.note-container .swiper-slide-active .img,.note-slider .swiper-slide-active .img,.note-slider .swiper-slide-active,.note-container .swiper-slide-active,#noteContainer .swiper-slide-active,.note-detail-mask .swiper-slide-active img');
  let best=0,box=null;
  for(const el of candidates){
   if(!visible(el)||el.closest('aside,nav,.comment-item,.comments-container,.avatar,.author-wrapper'))continue;
   let r=el.getBoundingClientRect(),l=Math.max(0,r.left),t=Math.max(0,r.top),w=Math.min(innerWidth,r.right)-l,h=Math.min(innerHeight,r.bottom)-t;
   if(w<140||h<120||w*h<=best||w*h<r.width*r.height*.65)continue;
   let hit=document.elementFromPoint(l+w*.5,t+h*.5);
   if(!hit||(!el.contains(hit)&&!hit.contains(el)&&!hit.closest('.swiper-slide-active,.note-slider,.image-container,.media-container')))continue;
   best=w*h;box={x:l/innerWidth,y:t/innerHeight,w:w/innerWidth,h:h/innerHeight};
  }
  return box;
 })()";
 internal static async Task<string> Read(CoreWebView2 web,Uri page){
  const string fail="请先完成登录或验证，把要识别的笔记配图完整显示在左侧，再试一次。";
  if(!Workspace.IsArticle(page)||!Workspace.IsRed(page))throw new IOException(fail);
  string first=await web.ExecuteScriptAsync(Bounds);
  var r=Local.Json().Deserialize<Dictionary<string,double>>(first);
  if(r==null||web.Source!=page.AbsoluteUri)throw new IOException(fail);
  using(var data=new MemoryStream()){
   await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,data);
   if(await web.ExecuteScriptAsync(Bounds)!=first||web.Source!=page.AbsoluteUri)throw new IOException("网页已变化，请等图片稳定后再识别。");
   data.Position=0;
   using(var shot=new Bitmap(data)){
    var box=Rectangle.Intersect(new Rectangle(0,0,shot.Width,shot.Height),new Rectangle(
     (int)(r["x"]*shot.Width),(int)(r["y"]*shot.Height),(int)(r["w"]*shot.Width),(int)(r["h"]*shot.Height)));
    if(box.Width<80||box.Height<60)throw new IOException(fail);
    using(var region=shot.Clone(box,PixelFormat.Format32bppArgb))return await Recognize(region);
   }
  }
 }
 internal static async Task<string> Recognize(Bitmap region){
  var engine=OcrEngine.TryCreateFromUserProfileLanguages();
  if(engine==null)throw new IOException("未找到 Windows 文字识别语言包，请先安装中文语言包，或直接粘贴文字。");
  double scale=Math.Min(2.0,Math.Min(2400,OcrEngine.MaxImageDimension)/(double)Math.Max(region.Width,region.Height));
  int w=(int)(region.Width*scale),h=(int)(region.Height*scale);
  byte[] pixels=new byte[w*h*4];
  using(var frame=new Bitmap(w,h,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(frame)){
    g.Clear(Color.White);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
    g.DrawImage(region,new Rectangle(0,0,w,h));
   }
   var area=frame.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
   try{System.Runtime.InteropServices.Marshal.Copy(area.Scan0,pixels,0,pixels.Length);}
   finally{frame.UnlockBits(area);}
  }
  using(var bitmap=SoftwareBitmap.CreateCopyFromBuffer(pixels.AsBuffer(),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)){
   var result=await engine.RecognizeAsync(bitmap);
   string text=string.Join("\n",result.Lines.Select(line=>Regex.Replace(line.Text,@"(?<=[\u3400-\u9fff]) +(?=[\u3400-\u9fff])","").Trim())).Trim();
   if(!Regex.IsMatch(text,@"[\p{L}\p{N}]")||Links.OnlyLinks(text))throw new IOException("没有识别到清晰文字，请换到文字更清晰的配图，或手动输入正文。");
   return Links.Scrub(text);
  }
 }
}
}