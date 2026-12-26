using System;
using System.Linq;
using System.Text.RegularExpressions;
namespace Shiyan {
partial class Studio {
 bool preferLink,showLinkStages;
 void RefreshInput(bool detect){
  string input=Box("Input").Text;
  Show("Hint",input.Length==0);
  bool eligible=!draft.Research||draft.SingleArticle;
  var addresses=eligible?Links.Find(input):new string[0];
  bool hasLinks=addresses.Length>0;
  if(detect)preferLink=hasLinks&&Links.IsLinkInput(input)&&(!draft.SingleArticle||draft.Original!=input||Links.OnlyLinks(input)||Links.IsLinkInput(draft.Topic));
  bool reading=preferLink&&hasLinks&&draft.Paths.Count==0;
  bool platform=reading&&Links.IsPlatform(addresses[0]);
  if(eligible)B("Options").Content=(reading&&draft.Medium=="对话纪要"?"只做总结":draft.Medium)+"   ▾";
  Show("LinkChoice",hasLinks&&draft.Paths.Count==0&&(!Links.OnlyLinks(input)||!preferLink));
  B("LinkChoice").Content=reading?"只整理文字":"读取链接";
  T("Count").Text=hasLinks&&draft.Paths.Count==0?"" : input.Length>0?input.Length.ToString("N0")+" 字":"";
  if(running==null)B("Start").Content=platform?"读取原文   ↑":reading?"读取并整理   ↑":"开始整理   ↑";
  B("Start").ToolTip=platform?"在官方页面读取并核对正文  ·  Ctrl + Enter":reading?"先在本机读取网页正文，再交给 DeepSeek 整理  ·  Ctrl + Enter":"Ctrl + Enter";
  if(reading){
   if(!showLinkStages)Steps(-2,new Job{Mode="链接",Medium="只做总结"});
   Notify(addresses.Length>1?"检测到多个链接，请每次保留一个要读取的链接。":platform?
    "将在平台页读取原文。请核对正文后再开始整理。":"将先在本机读取公开网页，再把正文和要求发给 DeepSeek。");
  }else if(eligible&&running==null){
   if(showLinkStages)Steps(-2);
   Notify(hasLinks?"按输入文字整理，不打开其中的网址。":"开始整理后，正文、要求和录音将发送至 DeepSeek。记录保存在本机。");
  }
  showLinkStages=reading;
 }
 // Only called by an explicit Start / Ctrl+Enter action. Never request a URL while pasting or editing.
 bool PrepareLink(out Job article){
  article=null;
  if(draft.Research&&!draft.SingleArticle)return true;
  string input=Box("Input").Text.Trim();
  bool online=draft.Mode=="链接";
  if(online&&input==""){Notify("请先粘贴要读取的文章链接。");Box("Input").Focus();return false;}
  var addresses=Links.Find(input);
  if(!online&&addresses.Length==0){
   if(Regex.IsMatch(input,@"^(?:https?:/{0,2}|(?:file|ftp|javascript|data)://)\S*$",RegexOptions.IgnoreCase)){
    Notify("链接不完整或格式不受支持，请粘贴公开的 HTTPS 网页地址。");return false;
   }
   return true;
  }
  if(!online&&!preferLink&&!Links.OnlyLinks(input))return true;
  if(draft.Paths.Count!=0){Notify("链接和录音请分开整理。请先移除录音或把文章正文粘贴进来。");return false;}
  if(addresses.Length!=1){Notify("每次可以读取一篇文章，请只保留一个完整链接。");Box("Input").Focus();return false;}
  string url=addresses[0],request=Links.Request(input,Box("Req").Text);
  if(Links.IsPlatform(url)){
   string link=Workspace.SharedArticle(url);
   if(link==""){Notify("请复制具体的小红书笔记或公众号文章链接，主页和登录页无法整理。");return false;}
   PlatformWindow(null,link,request);
   return false;
  }
  if(!Researcher.PublicLink(url)){
   Notify("请粘贴不含登录参数的公开 HTTPS 文章链接，或直接粘贴正文。");return false;
  }
  bool summary=draft.Medium=="对话纪要"||draft.Medium=="只做总结";
  article=new Job{Mode="链接",Query=url,Request=request,Medium=summary?"只做总结":draft.Medium,
   Angle=Links.Scrub(draft.Angle),Topic=online?"":Links.Scrub(draft.Topic),Target=draft.Target,
   MapEnabled=online?draft.MapEnabled:true,ArtCount=online?draft.ArtCount:summary?0:3,
   RedTheme=draft.RedTheme,Style=draft.Style,ImageNote=draft.ImageNote};
  return true;
 }
}
}