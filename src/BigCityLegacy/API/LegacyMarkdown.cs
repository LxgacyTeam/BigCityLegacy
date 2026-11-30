using System;
using System.Collections.Generic;
using System.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using UnityEngine;
using BigCityLegacy.UI;

namespace BigCityLegacy.Api
{
    public sealed class LegacyMarkdownLink
    {
        public string Text, Url;
    }

    public sealed class LegacyMarkdownDocument
    {
        public string RichText;
        public IReadOnlyList<LegacyMarkdownLink> Links;
        public float Draw(Rect area)
        {
            var style = new GUIStyle(LegacyUI.Styles.Label)
            {
                richText = true,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft
            };
            float h = style.CalcHeight(new GUIContent(RichText), area.width);
            LegacyUI.StyledLabel(new Rect(area.x, area.y, area.width, h), RichText, style);
            float y = area.y + h;
            foreach (var link in Links)
            {
                if (LegacyUI.Button(new Rect(area.x, y, area.width, 26), link.Text))
                    Application.OpenURL(link.Url);
                y += 30;
            }

            return y - area.y;
        }
    }

    public static class LegacyMarkdown
    {
        static string Safe(string s) => (s ?? "").Replace("<", "‹").Replace(">", "›");
        public static LegacyMarkdownDocument Parse(string markdown)
        {
            if (markdown == null)
                markdown = "";
            if (markdown.Length > 1048576)
                throw new ArgumentException("Markdown exceeds 1 MiB.");
            var links = new List<LegacyMarkdownLink>();
            var text = new StringBuilder();
            Render(Markdown.Parse(markdown), text, links);
            return new LegacyMarkdownDocument
            {
                RichText = text.ToString(),
                Links = links.AsReadOnly()
            };
        }

        public static string ToRichText(string markdown) => Parse(markdown).RichText;
        static void Inline(ContainerInline c, StringBuilder s, List<LegacyMarkdownLink> links)
        {
            if (c == null)
                return;
            foreach (var i in c)
            {
                if (i is LiteralInline l)
                    s.Append(Safe(l.Content.ToString()));
                else if (i is EmphasisInline e)
                {
                    string tag = e.DelimiterCount >= 2 ? "b" : "i";
                    s.Append('<').Append(tag).Append('>');
                    Inline(e, s, links);
                    s.Append("</").Append(tag).Append('>');
                }
                else if (i is LinkInline a)
                {
                    var label = new StringBuilder();
                    Inline(a, label, links);
                    s.Append(label);
                    if (!a.IsImage && Uri.TryCreate(a.Url, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https"))
                        links.Add(new LegacyMarkdownLink { Text = label.ToString(), Url = u.AbsoluteUri });
                }
                else if (i is LineBreakInline)
                    s.Append('\n');
                else if (i is CodeInline code)
                    s.Append(Safe(code.Content));
                else if (i is ContainerInline nested)
                    Inline(nested, s, links);
            }
        }

        static void Render(ContainerBlock blocks, StringBuilder s, List<LegacyMarkdownLink> links)
        {
            foreach (var b in blocks)
            {
                if (b is HeadingBlock h)
                {
                    s.Append(h.Level == 1 ? "<size=24><b>" : "<size=18><b>");
                    Inline(h.Inline, s, links);
                    s.Append("</b></size>\n\n");
                }
                else if (b is ThematicBreakBlock)
                    s.Append("────────────────────\n\n");
                else if (b is ListBlock list)
                {
                    foreach (var item in list)
                    {
                        s.Append("• ");
                        if (item is ContainerBlock cb)
                            Render(cb, s, links);
                    }
                }
                else if (b is LeafBlock leaf)
                {
                    Inline(leaf.Inline, s, links);
                    s.Append("\n\n");
                }
                else if (b is ContainerBlock container)
                    Render(container, s, links);
            }
        }
    }
}
