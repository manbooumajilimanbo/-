using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Shiyan
{
    internal static class Markdown
    {
        internal static readonly Regex Picture=new Regex(@"^!\[([^\]]*)\]\(([^\s()]+)\)$");
        internal static readonly Regex Heading=new Regex(@"^(#{1,6})[ \t]+(.+)$");
        internal static readonly Regex Bullet=new Regex(@"^([ \t]*)([-+*]|\d+[.)])[ \t]+(.+)$");
        internal static readonly Regex InlineFormat=new Regex(@"(\*\*|__)(.+?)\1|(?<!\*)\*([^*]+)\*|`([^`]+)`|\[([^\]]+)\]\((https?://[^\s()]+)\)|<(https?://[^\s<>]+)>");

        internal static bool EditsResearchArticle(Job job)
        {
            return job.Post==null&&job.Research&&!string.IsNullOrWhiteSpace(job.Article);
        }

        internal static string InitialText(Job job,Action<string,byte[]> addImage)
        {
            if(job.Post==null){
                string body=EditsResearchArticle(job)?job.Article:job.SummaryDocument(Flow.SummaryExportBody(job,addImage));
                var cards=Posters.For(job);
                for(int i=0;i<cards.Count;i++)addImage(Flow.CardFileName(i),Posters.Render(cards[i]));
                return WithCardImages(job.EditedMarkdown??body,cards.Count);
            }
            var post=job.Post;
            if(job.Medium=="微信公众号"){
                for(int i=0;i<post.Photos.Count;i++)addImage(post.Photos[i].FileName(i),post.Photos[i].Bytes());
                return job.EditedMarkdown??"# "+post.Title+"\n\n"+Writing.ArticleMarkdown(post);
            }
            return job.EditedMarkdown??"# "+post.Title+"\n\n"+post.Body;
        }

        internal static string WithCardImages(string text,int count)
        {
            if(count==0)return text;
            var placed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool code=false;
            foreach(string source in Lines(text)){
                string line=source.Trim();
                if(line.StartsWith("```",StringComparison.Ordinal)){code=!code;continue;}
                if(code)continue;
                var link=Picture.Match(line);
                if(link.Success)placed.Add(link.Groups[2].Value);
            }
            var missing=Enumerable.Range(0,count).Where(index=>!placed.Contains(Flow.CardFileName(index))).ToList();
            if(missing.Count==0)return text;
            var images=string.Join("\n\n",missing.Select(index=>"![图文卡 "+(index+1)+"]("+Flow.CardFileName(index)+")"));
            return text.TrimEnd()+(code?"\n```":"")+"\n\n"+images;
        }

        internal static string[] Lines(string text){return text.Replace("\r","").Split('\n');}

        internal static string Title(string text,string fallback)
        {
            var heading=Regex.Match(text.TrimStart(),@"^#[ \t]+([^\r\n]+)");
            return heading.Success?PlainText(heading.Groups[1].Value):fallback;
        }

        internal static string WithoutTitle(string text)
        {
            return Regex.Replace(text.TrimStart(),@"^#[ \t]+[^\r\n]+(?:\r?\n|$)","").TrimStart();
        }

        internal static string PlainText(string text)
        {
            var lines=Lines(text).Where(line=>!Picture.IsMatch(line.Trim())).Select(line=>{
                var heading=Heading.Match(line);
                return InlineFormat.Replace(heading.Success?heading.Groups[2].Value:line,match=>InlineText(match));
            });
            return string.Join("\n",lines).Trim();
        }

        internal static string InlineText(Match match)
        {
            return match.Groups.Cast<Group>().Skip(2).First(group=>group.Success).Value;
        }

        internal static Dictionary<string,string> WeChatImages(PublishedPost post)
        {
            return post.Photos.Select((photo,index)=>new{File=photo.FileName(index),Data=photo.DataUrl()})
                .ToDictionary(item=>item.File,item=>item.Data,StringComparer.OrdinalIgnoreCase);
        }

        internal static string Html(string text,Dictionary<string,string> images)
        {
            var html=new StringBuilder("<section style=\"font-size:16px;line-height:1.85;color:#253b36\">");
            bool code=false;
            foreach(string source in Lines(text)){
                string line=source.Trim();
                if(line.StartsWith("```",StringComparison.Ordinal)){html.Append(code?"</code></pre>":"<pre><code>");code=!code;continue;}
                if(code){html.AppendLine(WebUtility.HtmlEncode(source));continue;}
                if(line=="")continue;
                var pic=Picture.Match(line);
                if(pic.Success){
                    string data;
                    if(images.TryGetValue(pic.Groups[2].Value,out data))
                        html.Append("<figure style=\"margin:12px 0 20px\"><img style=\"max-width:100%;height:auto\" src=\"")
                            .Append(WebUtility.HtmlEncode(data)).Append("\" alt=\"")
                            .Append(WebUtility.HtmlEncode(pic.Groups[1].Value)).Append("\"></figure>");
                    continue;
                }
                var heading=Heading.Match(line);
                var bullet=Bullet.Match(source);
                if(heading.Success){
                    string tag="h"+heading.Groups[1].Length;
                    html.Append("<").Append(tag).Append(">").Append(InlineHtml(heading.Groups[2].Value))
                        .Append("</").Append(tag).Append(">");
                }else if(line.StartsWith("> ",StringComparison.Ordinal)){
                    html.Append("<blockquote>").Append(InlineHtml(line.Substring(2))).Append("</blockquote>");
                }else{
                    string item=bullet.Success?(bullet.Groups[2].Length==1?"• ":bullet.Groups[2].Value+" ")+bullet.Groups[3].Value:line;
                    html.Append("<p>").Append(InlineHtml(item)).Append("</p>");
                }
            }
            if(code)html.Append("</code></pre>");
            return html.Append("</section>").ToString();
        }

        static string InlineHtml(string text)
        {
            var html=new StringBuilder();
            int cursor=0;
            foreach(Match match in InlineFormat.Matches(text)){
                html.Append(WebUtility.HtmlEncode(text.Substring(cursor,match.Index-cursor)));
                string visible=WebUtility.HtmlEncode(InlineText(match));
                if(match.Groups[2].Success)html.Append("<strong>").Append(visible).Append("</strong>");
                else if(match.Groups[3].Success)html.Append("<em>").Append(visible).Append("</em>");
                else if(match.Groups[4].Success)html.Append("<code>").Append(visible).Append("</code>");
                else{
                    string url=WebUtility.HtmlEncode(match.Groups[6].Success?match.Groups[6].Value:match.Groups[7].Value);
                    html.Append("<a href=\"").Append(url).Append("\">").Append(visible).Append("</a>");
                }
                cursor=match.Index+match.Length;
            }
            return html.Append(WebUtility.HtmlEncode(text.Substring(cursor))).ToString();
        }
    }
}
