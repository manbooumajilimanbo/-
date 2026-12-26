using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Shiyan
{
    internal static class Visuals
    {

        static readonly Color Ink = Color.FromArgb(15,55,49), Green = Color.FromArgb(9,121,105),
            Sea = Color.FromArgb(5,87,74), Mint = Color.FromArgb(222,241,229),
            Line = Color.FromArgb(191,218,209), Paper = Color.FromArgb(250,250,243),
            Pale = Color.FromArgb(239,248,241), Gold = Color.FromArgb(255,191,94),
            Muted = Color.FromArgb(64,99,89), White = Color.White;

        sealed class Sheet : IDisposable
        {
            readonly Bitmap bitmap;
            readonly Graphics g;
            readonly StringFormat format = StringFormat.GenericTypographic;
            readonly Dictionary<int,Font> fonts = new Dictionary<int,Font>();

            public Sheet(int width = 1, int height = 1)
            {
                bitmap = new Bitmap(width,height,PixelFormat.Format24bppRgb);
                g = Graphics.FromImage(bitmap);
                g.Clear(Paper);
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                format.FormatFlags |= StringFormatFlags.NoWrap;
            }

            public void Dispose()
            {
                foreach (var f in fonts.Values) f.Dispose();
                format.Dispose();
                g.Dispose();
                bitmap.Dispose();
            }

            public byte[] Save()
            {
                using (var stream = new MemoryStream())
                {
                    bitmap.Save(stream,ImageFormat.Png);
                    return stream.ToArray();
                }
            }

            Font FontAt(int size,bool bold)
            {
                int key = bold ? -size : size;
                if (!fonts.ContainsKey(key))
                    fonts[key] = new Font("Microsoft YaHei",size,bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
                return fonts[key];
            }

            public float Width(string text,int size,bool bold = false)
            {
                return g.MeasureString(text,FontAt(size,bold),PointF.Empty,format).Width;
            }

            public void Text(string text,float x,float y,int size,Color color,bool bold = false)
            {
                using (var brush = new SolidBrush(color))
                    g.DrawString(text,FontAt(size,bold),brush,x,y,format);
            }

            public void Center(string text,float x,float y,int size,Color color,bool bold = false)
            {
                Text(text,x-Width(text,size,bold)/2,y,size,color,bold);
            }

            public void Block(IEnumerable<string> lines,int x,int y,int size,int leading,Color color,bool bold = false)
            {
                foreach (string line in lines)
                {
                    Text(line,x,y,size,color,bold);
                    y += leading;
                }
            }

            public void Rect(int x,int y,int w,int h,Color color,int r = 0)
            {
                using (var brush = new SolidBrush(color))
                {
                    if (r == 0) { g.FillRectangle(brush,x,y,w,h); return; }
                    int d = 2 * Math.Min(r,Math.Min(w,h)/2);
                    using (var shape = new GraphicsPath())
                    {
                        shape.AddArc(x,y,d,d,180,90);
                        shape.AddArc(x+w-d,y,d,d,270,90);
                        shape.AddArc(x+w-d,y+h-d,d,d,0,90);
                        shape.AddArc(x,y+h-d,d,d,90,90);
                        shape.CloseFigure();
                        g.FillPath(brush,shape);
                    }
                }
            }

            public void Link(int x1,int y1,int x2,int y2,Color color,int thickness)
            {
                using (var pen = new Pen(color,thickness))
                    g.DrawLine(pen,x1,y1,x2,y2);
            }

            public void Ring(int x,int y,int radius,int thickness,Color color)
            {
                using (var pen = new Pen(color,thickness))
                    g.DrawEllipse(pen,x-radius,y-radius,2*radius,2*radius);
            }

            // Split only at text-element boundaries. Prefer keeping Latin words and punctuation together.
            public string[] Wrap(string text,int size,int width,bool bold = false)
            {
                var result = new List<string>();
                foreach (string original in text.Replace("\r","").Split('\n'))
                {
                    string s = original.Trim();
                    if (s.Length == 0) continue;
                    int[] borders = StringInfo.ParseCombiningCharacters(s).Concat(new[]{s.Length}).ToArray();
                    int last = borders.Length - 1;
                    for (int begin = 0; begin < last;)
                    {
                        int low = begin+1,high = Math.Min(last,begin+Math.Max(16,6*width/size));
                        while (low < high)
                        {
                            int mid = (low+high+1)/2;
                            if (Width(s.Substring(borders[begin],borders[mid]-borders[begin]),size,bold) <= width-3)
                                low = mid;
                            else high = mid-1;
                        }
                        int end = low;
                        if (end < last)
                        {
                            if ("，、。；？：！）》”】…,.!?;:)]".IndexOf(s[borders[end]]) >= 0 && end-begin > 1)
                                --end;
                            if ("（“《【([".IndexOf(s[borders[end-1]]) >= 0 && end-begin > 1)
                                --end;
                            int word = end;
                            while (word > begin && IsLatin(s[borders[word]]) && IsLatin(s[borders[word-1]])) --word;
                            if (word > begin + (end-begin)/2) end = word;
                        }
                        string line = s.Substring(borders[begin],borders[end]-borders[begin]).Trim();
                        if (line.Length > 0) result.Add(line);
                        begin = end;
                    }
                }
                return result.ToArray();
            }

            public string[] Heading(string value,int size,int width)
            {
                var lines = Wrap(value,size,width,true);
                if (lines.Length <= 1 || value.Contains("\n") || lines.Length > 6) return lines;
                var balanced = Wrap(value,size,Math.Min(width,(int)(Width(value,size,true)/lines.Length + size)),true);
                if (balanced.Length == lines.Length) lines = balanced;
                if (lines.Length == 2)
                    for (int i = 0; i < value.Length-1; i++)
                    {
                        if ("，、：？。".IndexOf(value[i]) < 0) continue;
                        string a = value.Substring(0,i+1), b = value.Substring(i+1);
                        if (Width(a,size,true) < width-3 && Width(b,size,true) < width-3)
                            return new[]{a,b};
                    }
                return lines;
            }

            static bool IsLatin(char c) { return c < 128 && Char.IsLetterOrDigit(c); }
        }

        static string Plain(string text)
        {
            string s = (text ?? "").Trim().Replace("**","").Replace("__","").Replace("\u0060","");
            s = Regex.Replace(s,@"<br\s*/?>","\n",RegexOptions.IgnoreCase);
            return Regex.Replace(s,@"\[([^\]]+)\]\([^)]+\)","$1");
        }

        static string[] Cells(string line)
        {
            string s = line.Trim().TrimStart('|');
            if (s.EndsWith("|") && !s.EndsWith("\\|")) s = s.Substring(0,s.Length-1);
            return Regex.Split(s,@"(?<!\\)\|").Select(x => Plain(x.Replace("\\|","|"))).ToArray();
        }

        static string Page(int current,int total)
        {
            return current.ToString("00") + "   /   " + Math.Max(current,total).ToString("00");
        }


        sealed class Row
        {
            public string[][] Columns;
            public int Height;
            public bool Alt;
            public Row(string[][] data,bool alt)
            {
                Columns = data;
                Height = Math.Max(1,data.Max(x=>x.Length))*44 + 44;
                Alt = alt;
            }
        }

        public static List<byte[]> Tables(string markdown)
        {
            var images = new List<byte[]>();
            string[] lines = (markdown ?? "").Replace("\r","").Split('\n');
            string title = "";
            for (int i = 0; i+1 < lines.Length; ++i)
            {
                string s = lines[i].Trim();
                if (!s.Contains("|"))
                {
                    if (s.Length > 0 && s.Length < 90 && !s.StartsWith("\u0060\u0060\u0060"))
                        title = Plain(s.TrimStart('#',' ')).TrimEnd('：',':');
                    continue;
                }
                string[] header = Cells(s), marks = Cells(lines[i+1]);
                if (marks.Length != header.Length || !marks.All(x=>Regex.IsMatch(x,@"^:?-+:?$"))) continue;
                ++i;
                var rows = new List<string[]> {header};
                while (i+1 < lines.Length && lines[i+1].Contains("|"))
                {
                    if (i+2 < lines.Length && Cells(lines[i+2]).All(x=>Regex.IsMatch(x,@"^:?-+:?$"))) break;
                    string[] row = Cells(lines[++i]);
                    if (row.Length > header.Length)
                        row[header.Length-1] = String.Join(" | ",row.Skip(header.Length-1));
                    Array.Resize(ref row,header.Length);
                    rows.Add(row);
                }
                if (rows.Count == 1) continue;
                for (int first = 1; first < Math.Max(2,header.Length); first += 6)
                {
                    var columns = new[]{0}.Concat(Enumerable.Range(first,Math.Min(6,header.Length-first))).ToArray();
                    DrawTable(images,title.Length == 0 ? "内容整理" : title,rows,columns);
                }
                title = "";
            }
            return images;
        }

        static void DrawTable(List<byte[]> result,string title,List<string[]> rows,int[] columns)
        {
            const int maxWidth = 1552;
            int count = columns.Length;
            int[] widths = new int[count];
            string[] caption;
            var all = new List<List<Row>>();
            using (var measure = new Sheet())
            {
                caption = measure.Wrap(title,39,1290,true);
                var weights = columns.Select(col => Math.Sqrt(20 + rows.Take(120).Average(r=>
                    Math.Min(640,measure.Width((r[col] ?? "").Substring(0,Math.Min((r[col]??"").Length,45)),29))))).ToArray();
                for (int n = 0; n < count; ++n)
                    widths[n] = 152 + (int)((maxWidth-count*152)*weights[n]/weights.Sum());
                widths[count-1] += maxWidth-widths.Sum();
                var head = new Row(columns.Select((c,n)=>measure.Wrap(rows[0][c],29,widths[n]-42,true)).ToArray(),false);
                int maxLines = Math.Max(4,(1770-head.Height)/44);
                int pageHeight = 0;
                List<Row> page = null;
                for (int i = 1; i < rows.Count; ++i)
                {
                    var data = columns.Select((col,n)=>measure.Wrap(rows[i][col]??"",29,widths[n]-42,n==0)).ToArray();
                    int total = Math.Max(1,data.Max(x=>x.Length));
                    for (int start = 0; start < total; start += maxLines)
                    {
                        var row = new Row(data.Select(x=>x.Skip(start).Take(maxLines).ToArray()).ToArray(),(i%2)==0);
                        if (page == null || pageHeight + row.Height > 1820)
                        {
                            page = new List<Row>{head};
                            pageHeight = head.Height;
                            all.Add(page);
                        }
                        page.Add(row);
                        pageHeight += row.Height;
                    }
                }
            }
            for (int p = 0; p < all.Count; p++)
            {
                int y = 93 + 55*caption.Length;
                using (var sheet = new Sheet(1680,y+all[p].Sum(r=>r.Height)+65))
                {
                    sheet.Rect(64,56,13,40,Green,6);
                    sheet.Block(caption,101,48,39,55,Ink,true);
                    sheet.Text(Page(p+1,all.Count),1450,59,27,Muted,true);
                    bool head = true;
                    foreach (var row in all[p])
                    {
                        sheet.Rect(64,y,maxWidth,row.Height,head ? Sea : (row.Alt ? Pale : White));
                        int x = 64;
                        for (int n=0; n<count; ++n)
                        {
                            var lines = row.Columns[n];
                            if (n>0) sheet.Rect(x,y,2,row.Height,head ? Green : Line);
                            sheet.Block(lines,x+21,y+(row.Height-lines.Length*44)/2 + 2,29,44,
                                head ? White : (n==0 ? Sea : Ink),head || n==0);
                            x += widths[n];
                        }
                        y += row.Height;
                        sheet.Rect(64,y-2,maxWidth,2,Line);
                        head = false;
                    }
                    result.Add(sheet.Save());
                }
            }
        }


        sealed class Branch
        {
            public string[] Label, Body;
            public int Number;
            public int Height { get { return 64 + 50*Label.Length + 43*Body.Length; } }
        }

        public static List<byte[]> Map(string title, List<string[]> nodes)
        {
            var result = new List<byte[]>();
            var pages = new List<List<Branch>>();
            List<Branch> page = null;
            int height = 0, number = 0;
            string[] subject;
            using (var m = new Sheet())
            {
                subject = m.Heading(Plain(title),45,334);
                if (subject.Length == 0) subject = new []{"对话梳理"};
                foreach (var node in nodes)
                {
                    if (node == null || node.Length == 0) continue;
                    var label = m.Wrap(Plain(node[0]),34,838,true);
                    var body = m.Wrap(Plain(node.ElementAtOrDefault(1)),29,838);
                    if (body.Length == 0 && label.Length == 0) continue;
                    ++number;
                    for (int j=0; j < Math.Max(1,body.Length); j+=26)
                    {
                        var item = new Branch{Label=label,Body=body.Skip(j).Take(26).ToArray(),Number=number};
                        if (page == null || page.Count >= 6 || height+item.Height > 1700)
                        {
                            page = new List<Branch>(); pages.Add(page); height=0;
                        }
                        page.Add(item); height += item.Height+22;
                    }
                }
            }
            for (int p=0; p<pages.Count; ++p)
            {
                int content = pages[p].Sum(b=>b.Height+22)-22;
                int root = 148+subject.Length*63;
                int h = Math.Max(650,Math.Max(root,content)+184);
                int mid = h/2+28;
                using (var s = new Sheet(1680,h))
                {
                    s.Text("主题结构",62,40,32,Green,true);
                    s.Rect(229,63,1170,2,Line);
                    s.Text(Page(p+1,pages.Count),1442,45,26,Muted,true);
                    int top = mid-root/2;
                    s.Rect(62,top,406,root,Sea,28);
                    s.Rect(100,top+52,64,9,Gold,4);
                    s.Block(subject,100,top+79,45,63,White,true);
                    s.Link(468,mid,535,mid,Green,5);
                    int y=mid-content/2;
                    int from=y+pages[p].First().Height/2,to=y+content-pages[p].Last().Height/2;
                    if (to>from) s.Link(535,from,535,to,Green,5);
                    foreach (var branch in pages[p])
                    {
                        int center = y+branch.Height/2;
                        s.Link(535,center,608,center,Green,5);
                        s.Rect(528,center-7,14,14,Green,7);
                        s.Rect(606,y,1008,branch.Height,Line,24);
                        s.Rect(608,y+2,1004,branch.Height-4,White,22);
                        s.Rect(640,y+29,68,54,Mint,16);
                        s.Center(branch.Number.ToString("00"),674,y+38,25,Sea,true);
                        s.Block(branch.Label,737,y+30,34,50,Ink,true);
                        s.Block(branch.Body,737,y+37+50*branch.Label.Length,29,43,Muted);
                        y+=branch.Height+22;
                    }
                    result.Add(s.Save());
                }
            }
            return result;
        }

        public static byte[] VideoFrame(string title,string scene,string message,string caption,int index,int count)
        {
            using (var sheet=new Sheet(720,1280))
            {
                sheet.Rect(0,0,720,250,Sea);
                sheet.Rect(54,51,48,6,Gold,3);
                sheet.Block(sheet.Wrap(title,32,610,true),54,79,32,43,White,true);
                for(int i=0;i<count;i++)
                    sheet.Rect(54+i*48,208,38,6,i==index-1?Gold:Mint,3);
                sheet.Rect(49,297,622,582,White,26);
                var heading=sheet.Heading(scene,46,534);
                sheet.Block(heading,92,347,46,60,Ink,true);
                int y=386+heading.Length*60;
                sheet.Rect(92,y,66,6,Green,3);
                sheet.Block(sheet.Wrap(message,36,528),92,y+42,36,51,Sea);
                sheet.Rect(0,944,720,336,Sea);
                var subtitles=sheet.Wrap(caption,33,604,true);
                int baseline=1098-subtitles.Length*46/2;
                foreach(var line in subtitles){
                    sheet.Center(line,360,baseline,33,White,true);
                    baseline+=46;
                }
                return sheet.Save();
            }
        }

        internal static byte[] PublicationCover(PublishedPost post)
        {
            using(var sheet=new Sheet(900,500))
            {
                sheet.Rect(0,0,900,500,Sea);
                sheet.Ring(795,411,146,3,Mint);
                sheet.Ring(795,411,114,3,Mint);
                sheet.Rect(58,53,76,8,Gold,4);
                var title=sheet.Heading(post.Title,60,740);
                sheet.Block(title,58,92,60,75,White,true);
                return sheet.Save();
            }
        }

        internal static byte[] ArticlePointGraphic(string heading,string section)
        {
            var points=Regex.Split(Plain(section),@"(?<=[。！？；])|\r?\n")
                .Select(line=>Regex.Replace(line.Trim(),@"^(?:[-*•]\s+|\d+[.、)]\s*)",""))
                .Where(line=>line.Length>0).Distinct().Take(3)
                .Select(line=>line.Length>76?Local.Cut(line,76)+"…":line).ToList();
            const int width=1080;
            string title=Local.Cut(Plain(heading),70);
            using(var measure=new Sheet()){
                var titleLines=measure.Heading(title,52,900);
                var rows=points.Select(point=>measure.Wrap(point,36,858)).ToList();
                int height=132+titleLines.Length*66+rows.Sum(row=>row.Length*52+24);
                using(var sheet=new Sheet(width,height)){
                    sheet.Rect(0,0,width,height,Pale);
                    sheet.Rect(32,28,1016,height-56,White,26);
                    sheet.Rect(69,67,60,7,Green,3);
                    sheet.Block(titleLines,68,92,52,66,Ink,true);
                    int y=102+titleLines.Length*66;
                    foreach(var row in rows){
                        sheet.Rect(75,y+16,13,13,Green,6);
                        sheet.Block(row,105,y,36,52,Ink);
                        y+=row.Length*52+24;
                    }
                    return sheet.Save();
                }
            }
        }

        internal static readonly string[] RedThemes={"暖杏杂志","蓝白简报","青绿手帐"};

        internal static string RedTheme(string theme)
        {
            return RedThemes.Contains(theme)?theme:RedThemes[0];
        }

        internal static byte[] RedCard(PublishCard card,string theme)
        {
            int palette=Array.IndexOf(RedThemes,RedTheme(theme));
            var accent=new[]{Color.FromArgb(168,59,63),Color.FromArgb(37,68,155),Color.FromArgb(26,101,76)}[palette];
            var background=new[]{Color.FromArgb(255,248,245),Color.FromArgb(243,246,254),Color.FromArgb(247,250,236)}[palette];
            var tint=new[]{Color.FromArgb(255,232,230),Color.FromArgb(222,233,254),Color.FromArgb(217,240,213)}[palette];
            var secondary=new[]{Color.FromArgb(247,218,202),Color.FromArgb(210,227,242),Color.FromArgb(237,232,194)}[palette];
            using(var sheet=new Sheet(1080,1440))
            {
                sheet.Rect(0,0,1080,1440,background);
                if(palette==1){
                    sheet.Rect(0,0,1080,24,accent);
                    sheet.Rect(1015,0,65,1440,tint);
                }else if(palette==2){
                    for(int rule=32;rule<1440;rule+=42)sheet.Rect(0,rule,1080,2,tint);
                    sheet.Rect(40,30,3,1375,secondary);
                }
                sheet.Rect(66,70,89,12,accent,6);
                var title=sheet.Heading(card.Title,card.Layout=="cover"?88:67,910);
                int y=135+title.Length*(card.Layout=="cover"?109:84);
                sheet.Block(title,72,132,card.Layout=="cover"?88:67,card.Layout=="cover"?109:84,Ink,true);
                if(card.Layout=="cover"){
                    sheet.Rect(70,y+65,932,1440-y-135,tint,39);
                    sheet.Ring(820,1065,100,5,accent);
                    sheet.Ring(820,1065,143,4,accent);
                    sheet.Block(sheet.Wrap(card.Lines[0],52,760,true),126,y+135,52,71,accent,true);
                    return sheet.Save();
                }
                if(card.Layout=="compare"){
                    for(int index=0;index<2;index++){
                        var item=card.Lines[index];
                        int x=70+index*480;
                        sheet.Rect(x,y+72,452,510,index==0?tint:secondary,24);
                        sheet.Block(sheet.Wrap(item,43,372,true),x+39,y+124,43,61,Ink,true);
                    }
                    return sheet.Save();
                }
                for(int index=0;index<card.Lines.Count;index++){
                    var lines=sheet.Wrap(card.Lines[index],43,810);
                    int height=lines.Length*58+49;
                    sheet.Rect(72,y+35,932,height,index%2==0?tint:White,22);
                    if(card.Layout=="steps"){
                        sheet.Rect(99,y+58,50,50,accent,25);
                        sheet.Center((index+1).ToString(),124,y+65,27,White,true);
                    }else sheet.Rect(105,y+64,22,22,accent,6);
                    sheet.Block(lines,174,y+53,43,58,Ink,card.Layout=="takeaway");
                    y+=height+16;
                }
                return sheet.Save();
            }
        }

        public static byte[] Card(string category,string title,string body,int index,int count)
        {
            using (var s = new Sheet(1080,1440))
            {
                int num = Math.Max(index,1);
                category = Regex.Replace(Plain(category),@"\s+"," ").Trim();
                title = Regex.Replace(Plain(title),@"\s+"," ").Trim();
                body = Regex.Replace(Plain(body),@"\s+"," ").Trim();
                if (category.Length==0) category = "对话摘记";
                int categorySize = 32;
                while (categorySize>16 && s.Width(category,categorySize,true)>658) categorySize--;
                string[] tag = s.Wrap(category,categorySize,658,true);
                int band = (int)Math.Ceiling(tag.Max(x=>s.Width(x,categorySize,true)))+66;
                s.Rect(64,65,band,70,Sea,35);
                s.Text(tag[0],97,100-(int)(categorySize*.71),categorySize,White,true);
                s.Text(Page(num,count),806,72,35,Sea,true);
                int ts = 91;
                string[] head;
                while (true)
                {
                    head = s.Heading(title,ts,922);
                    if (ts<=48 || (head.Length<=3 && (head.Length<2 || s.Width(head.Last(),ts,true)>ts*2))) break;
                    ts-=2;
                }
                int block = (int)(ts*1.31);
                int y = 228 + (3-Math.Min(3,head.Length))*24;
                s.Block(head,72,y,ts,block,Ink,true);
                int bottom = y+head.Length*block+34;
                s.Rect(78,bottom,169,15,Gold,7);
                s.Rect(262,bottom,36,15,Green,7);
                int available = 1206-bottom;
                int bs = 55, leading;
                string[] lines;
                while (true)
                {
                    leading = (int)(bs*1.64);
                    lines=s.Wrap(body,bs,910);
                    if (bs<=22 || lines.Length*leading<=available) break;
                    bs--;
                }
                s.Block(lines,79,bottom+64+Math.Max(0,(available-lines.Length*leading)/5),bs,leading,Sea);
                s.Rect(0,1321,1080,119,Mint);
                int ticks = Math.Min(Math.Max(1,count),18);
                for (int i=0;i<ticks;i++)
                    s.Rect(78+35*i,1373,22,12,i==(num-1)%ticks ? Green : Color.FromArgb(159,199,180),6);
                s.Rect(741,1321,339,119,Sea);
                for (int r=44;r<265;r+=35) s.Ring(1021,1488,r,5,Paper);
                s.Rect(701,1291,80,80,Gold,40);
                return s.Save();
            }
        }

    }
}
