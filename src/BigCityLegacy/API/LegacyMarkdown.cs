using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using Markdig.Extensions.Tables;
using UnityEngine;
using BigCityLegacy.UI;

namespace BigCityLegacy.Api
{
    public sealed class LegacyMarkdownLink { public string Text, Url; }
    public sealed class LegacyMarkdownDocument
    {
        public string RichText;
        public IReadOnlyList<LegacyMarkdownLink> Links;
        internal MarkdownDocument Syntax;
        private LegacyMarkdownLayout layout;
        public LegacyMarkdownLayout CreateLayout() => new LegacyMarkdownLayout(this);
        public float Draw(Rect area) => (layout ?? (layout=CreateLayout())).Draw(area);
    }
    public sealed class LegacyMarkdownLayout
    {
        private readonly LegacyMarkdownDocument document;
        internal LegacyMarkdownLayout(LegacyMarkdownDocument document) { this.document=document; }
        public float Measure(float width) => Render(new Rect(0,0,Mathf.Max(1,width),0),false);
        public float Draw(Rect area) => Render(area,true);
        private float Render(Rect area,bool draw)
        {
            var style=new GUIStyle(LegacyUI.Styles.Label) { richText=false,wordWrap=false,alignment=TextAnchor.UpperLeft };
            if(document.Syntax==null)
            {
                style.richText=true;style.wordWrap=true;
                float height=style.CalcHeight(new GUIContent(document.RichText??""),area.width);
                if(draw)LegacyUI.StyledLabel(new Rect(area.x,area.y,area.width,height),document.RichText??"",style);
                return height;
            }
            return Blocks(document.Syntax,area,style,draw);
        }
        private static float Blocks(ContainerBlock blocks,Rect area,GUIStyle style,bool draw)
        {
            float y=area.y;
            foreach(var block in blocks)
            {
                if(block is Table table)
                {
                    int columns=table.ColumnDefinitions.Count;
                    if(columns==0)continue;
                    float width=area.width/columns;
                    foreach(TableRow row in table)
                    {
                        float height=28;
                        var cellStyle=new GUIStyle(style) {fontStyle=row.IsHeader?FontStyle.Bold:FontStyle.Normal};
                        for(int i=0;i<row.Count;i++)height=Mathf.Max(height,Blocks((TableCell)row[i],new Rect(0,0,Mathf.Max(1,width-16),0),cellStyle,false)+12);
                        for(int i=0;i<row.Count;i++)
                        {
                            var cell=new Rect(area.x+i*width,y,width,height);
                            if(draw)LegacyUI.HintBox(cell,"");
                            Blocks((TableCell)row[i],new Rect(cell.x+8,cell.y+6,Mathf.Max(1,cell.width-16),height-12),cellStyle,draw);
                        }
                        y+=height;
                    }
                    y+=10;
                }
                else if(block is ListBlock list)
                {
                    int number=1;
                    foreach(ContainerBlock item in list)
                    {
                        if(draw)LegacyUI.StyledLabel(new Rect(area.x,y,24,28),list.IsOrdered?(number++)+".":"•",style);
                        y+=Blocks(item,new Rect(area.x+26,y,Mathf.Max(1,area.width-26),0),style,draw);
                    }
                }
                else if(block is ThematicBreakBlock)
                {if(draw)LegacyUI.HintBox(new Rect(area.x,y+5,area.width,2),"");y+=16;}
                else if(block is LeafBlock leaf)
                {
                    var textStyle=new GUIStyle(style);
                    if(block is HeadingBlock heading){textStyle.fontSize=heading.Level==1?24:18;textStyle.fontStyle=FontStyle.Bold;}
                    var spans=new List<Span>();
                    if(leaf.Inline!=null)Inline(leaf.Inline,spans,textStyle.fontStyle,null);
                    else if(block is CodeBlock code)spans.Add(new Span {Text=code.Lines.ToString(),Style=textStyle.fontStyle});
                    y+=Flow(spans,new Rect(area.x,y,area.width,0),textStyle,draw)+8;
                }
                else if(block is ContainerBlock nested)y+=Blocks(nested,new Rect(area.x,y,area.width,0),style,draw);
            }
            return y-area.y;
        }
        private sealed class Span { internal string Text,Url;internal FontStyle Style; }
        private static void Inline(ContainerInline inline,List<Span> spans,FontStyle style,string url)
        {
            foreach(var node in inline)
            {
                if(node is EmphasisInline emphasis)
                {
                    bool bold=style==FontStyle.Bold||style==FontStyle.BoldAndItalic||emphasis.DelimiterCount>=2;
                    bool italic=style==FontStyle.Italic||style==FontStyle.BoldAndItalic||emphasis.DelimiterCount==1;
                    Inline(emphasis,spans,bold?(italic?FontStyle.BoldAndItalic:FontStyle.Bold):(italic?FontStyle.Italic:FontStyle.Normal),url);
                }
                else if(node is LinkInline link)
                {
                    var children=new List<Span>();Inline(link,children,style,null);
                    spans.Add(new Span {Text=string.Concat(children.Select(s=>s.Text)),Url=link.IsImage?null:LegacyMarkdown.SafeUrl(link.Url),Style=style});
                }
                else if(node is LiteralInline literal)spans.Add(new Span {Text=literal.Content.ToString(),Url=url,Style=style});
                else if(node is CodeInline code)spans.Add(new Span {Text=code.Content,Url=url,Style=style});
                else if(node is LineBreakInline)spans.Add(new Span {Text="\n",Style=style});
                else if(node is ContainerInline nested)Inline(nested,spans,style,url);
            }
        }
        private static float Flow(List<Span> spans,Rect area,GUIStyle baseStyle,bool draw)
        {
            float x=0,y=0,lineHeight=Mathf.Max(22,baseStyle.lineHeight+4);
            foreach(var span in spans)
            {
                var style=new GUIStyle(span.Url==null?baseStyle:LegacyUI.Styles.Button) {fontStyle=span.Style,richText=false,fontSize=baseStyle.fontSize};
                if(span.Url!=null)
                {
                    float w=Mathf.Min(area.width,style.CalcSize(new GUIContent(span.Text)).x+28);
                    if(x>0&&x+w>area.width){x=0;y+=lineHeight;}
                    var rect=new Rect(area.x+x,area.y+y,w,lineHeight);
                    if(draw)
                    {
                        if(LegacyUI.StyledButton(rect,"    "+span.Text,style))Application.OpenURL(span.Url);
                        var icon=PluginManagerIcons.Get("link");
                        if(icon)GUI.DrawTexture(new Rect(rect.x+5,rect.y+4,16,16),icon,ScaleMode.ScaleToFit);
                    }
                    x+=w+4;continue;
                }
                foreach(var word in Regex.Split(span.Text,"(\\s+)"))
                {
                    if(word.Length==0)continue;
                    if(word.Contains("\n")){foreach(char c in word)if(c=='\n'){x=0;y+=lineHeight;}continue;}
                    float w=style.CalcSize(new GUIContent(word)).x;
                    if(x>0&&x+w>area.width){x=0;y+=lineHeight;}
                    if(string.IsNullOrWhiteSpace(word)&&x==0)continue;
                    // Split long identifiers and CJK text instead of creating horizontal overflow.
                    if(w>area.width)
                    {
                        foreach(char c in word)
                        {
                            string part=c.ToString();float cw=style.CalcSize(new GUIContent(part)).x;
                            if(x>0&&x+cw>area.width){x=0;y+=lineHeight;}
                            if(draw)LegacyUI.StyledLabel(new Rect(area.x+x,area.y+y,cw,lineHeight),part,style);x+=cw;
                        }
                    }
                    else {if(draw)LegacyUI.StyledLabel(new Rect(area.x+x,area.y+y,w,lineHeight),word,style);x+=w;}
                }
            }
            return y+lineHeight;
        }
    }
    public static class LegacyMarkdown
    {
        private static readonly MarkdownPipeline Pipeline=new MarkdownPipelineBuilder().UsePipeTables().Build();
        internal static string SafeUrl(string value) => Uri.TryCreate(value,UriKind.Absolute,out var uri)&&(uri.Scheme=="http"||uri.Scheme=="https")?uri.AbsoluteUri:null;
        private static string Safe(string value)=>(value??"").Replace("<","‹").Replace(">","›");
        public static LegacyMarkdownLayout CreateLayout(string markdown) => Parse(markdown).CreateLayout();
        public static LegacyMarkdownDocument Parse(string markdown)
        {
            markdown=markdown??"";
            if(markdown.Length>1048576)throw new ArgumentException("Markdown exceeds 1048576 characters.");
            var syntax=Markdown.Parse(markdown,Pipeline);var text=new StringBuilder();var links=new List<LegacyMarkdownLink>();
            RichBlocks(syntax,text,links);
            return new LegacyMarkdownDocument {Syntax=syntax,RichText=text.ToString(),Links=links.AsReadOnly()};
        }
        public static string ToRichText(string markdown)=>Parse(markdown).RichText;
        private static void RichInline(ContainerInline inline,StringBuilder text,List<LegacyMarkdownLink> links)
        {
            foreach(var node in inline)
            {
                if(node is LiteralInline literal)text.Append(Safe(literal.Content.ToString()));
                else if(node is EmphasisInline emphasis){string tag=emphasis.DelimiterCount>=2?"b":"i";text.Append('<').Append(tag).Append('>');RichInline(emphasis,text,links);text.Append("</").Append(tag).Append('>');}
                else if(node is LinkInline link){var label=new StringBuilder();RichInline(link,label,links);var url=SafeUrl(link.Url);if(url!=null&&!link.IsImage){text.Append("<color=#69B8FF>").Append(label).Append("</color>");links.Add(new LegacyMarkdownLink {Text=label.ToString(),Url=url});}else text.Append(label);}
                else if(node is CodeInline code)text.Append(Safe(code.Content));
                else if(node is LineBreakInline)text.Append('\n');
                else if(node is ContainerInline nested)RichInline(nested,text,links);
            }
        }
        private static void RichBlocks(ContainerBlock blocks,StringBuilder text,List<LegacyMarkdownLink> links)
        {
            foreach(var block in blocks)
            {
                if(block is Table table){foreach(TableRow row in table){foreach(TableCell cell in row){var value=new StringBuilder();RichBlocks(cell,value,links);text.Append(value.ToString().Trim()).Append("    ");}text.Append('\n');}text.Append('\n');}
                else if(block is HeadingBlock heading){text.Append(heading.Level==1?"<size=24><b>":"<size=18><b>");RichInline(heading.Inline,text,links);text.Append("</b></size>\n\n");}
                else if(block is ThematicBreakBlock)text.Append("────────────────────\n\n");
                else if(block is ListBlock list){foreach(ContainerBlock item in list){text.Append("• ");RichBlocks(item,text,links);}}
                else if(block is LeafBlock leaf){if(leaf.Inline!=null)RichInline(leaf.Inline,text,links);else if(block is CodeBlock code)text.Append(Safe(code.Lines.ToString()));text.Append("\n\n");}
                else if(block is ContainerBlock nested)RichBlocks(nested,text,links);
            }
        }
    }
}
