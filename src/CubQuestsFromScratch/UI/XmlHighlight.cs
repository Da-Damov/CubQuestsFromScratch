using System;
using System.Text.RegularExpressions;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Выделение XML для <c>pre class="xml"</c> (html hlXML): комментарии, имена тегов,
/// имена атрибутов и значения атрибутов получают разные цвета.
/// </summary>
public static class XmlHighlight
{
    private static readonly Regex TagStart = new Regex(@"^<(\/?)([\w#?]+)", RegexOptions.Compiled);
    private static readonly Regex AttrPart = new Regex(@"^\s*([\w:-]+)=", RegexOptions.Compiled);

    public static InlineCollection Highlight(string xml)
    {
        var inlines = new InlineCollection();
        var i = 0;
        while (i < xml.Length)
        {
            if (IsCommentStart(xml, i))
            {
                var end = xml.IndexOf("-->", i + 4);
                if (end < 0)
                {
                    AddText(xml, i, xml.Length, inlines, Themes.TokenBrush("tx"));
                    break;
                }

                AddRun(inlines, xml[i..(end + 3)], Themes.TokenBrush("dim"));
                i = end + 3;
                continue;
            }

            if (xml[i] == '<')
            {
                var gt = xml.IndexOf('>', i);
                if (gt < 0)
                {
                    AddText(xml, i, xml.Length, inlines, Themes.TokenBrush("tx"));
                    break;
                }

                HighlightTagSegment(xml[i..(gt + 1)], inlines);
                i = gt + 1;
                continue;
            }

            var next = xml.IndexOf('<', i);
            if (next < 0)
            {
                AddText(xml, i, xml.Length, inlines, Themes.TokenBrush("tx"));
                break;
            }

            AddText(xml, i, next, inlines, Themes.TokenBrush("tx"));
            i = next;
        }

        return inlines;
    }

    private static bool IsCommentStart(string xml, int i)
    {
        return i + 4 <= xml.Length
            && xml[i] == '<'
            && xml[i + 1] == '!'
            && xml[i + 2] == '-'
            && xml[i + 3] == '-';
    }

    private static void HighlightTagSegment(string seg, InlineCollection inlines)
    {
        var m = TagStart.Match(seg);
        if (!m.Success || m.Index != 0)
        {
            AddText(seg, 0, seg.Length, inlines, Themes.TokenBrush("tx"));
            return;
        }

        AddRun(inlines, "<", Themes.TokenBrush("dim"));
        if (m.Groups[1].Value.Length > 0)
        {
            AddRun(inlines, "/", Themes.TokenBrush("dim"));
        }

        AddRun(inlines, m.Groups[2].Value, Themes.TokenBrush("info"));
        var k = m.Length;
        while (k < seg.Length)
        {
            var rest = seg[k..];
            if (rest.StartsWith("/>"))
            {
                AddRun(inlines, "/>", Themes.TokenBrush("dim"));
                break;
            }

            if (rest.StartsWith(">"))
            {
                AddRun(inlines, ">", Themes.TokenBrush("dim"));
                break;
            }

            var am = AttrPart.Match(rest);
            if (am.Success)
            {
                AddRun(inlines, am.Groups[1].Value, Themes.TokenBrush("warn"));
                AddRun(inlines, "=", Themes.TokenBrush("dim"));
                var valueStart = am.Index + am.Length;
                var valueEnd = rest.IndexOf('"', valueStart);
                if (valueEnd < 0)
                {
                    break;
                }

                var value = rest[valueStart..(valueEnd + 1)];
                AddRun(inlines, value, Themes.TokenBrush("ok"));
                k += am.Index + am.Length + (valueEnd - valueStart + 1);
                continue;
            }

            k++;
        }
    }

    private static void AddRun(InlineCollection inlines, string text, IBrush brush)
    {
        var run = new Run(text);
        run.Foreground = brush;
        inlines.Add(run);
    }

    private static void AddText(string text, int start, int end, InlineCollection inlines, IBrush brush)
    {
        if (end > start)
        {
            AddRun(inlines, text[start..end], brush);
        }
    }
}
