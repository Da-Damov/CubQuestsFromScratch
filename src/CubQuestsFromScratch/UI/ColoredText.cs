using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Цветной текст <c>[RRGGBB]текст[-]</c> — paintText() из desktop-HTML.
/// Незакрытая пара и «[RRGGBB]» без «[-]» остаются текстом, одиночный «[-]» удаляется.
/// </summary>
public static class ColoredText
{
    /// <summary>Фрагмент текста с цветом; null — цвет по умолчанию.</summary>
    public readonly record struct Segment(string Text, Color? Color);

    private static readonly Regex Span = new(@"\[([0-9a-fA-F]{6})\]([\s\S]*?)\[-]", RegexOptions.Compiled);

    public static IReadOnlyList<Segment> Parse(string? text)
    {
        text ??= "";
        var result = new List<Segment>();
        var position = 0;

        foreach (Match match in Span.Matches(text))
        {
            if (match.Index > position)
            {
                AppendPlain(result, text[position..match.Index]);
            }

            var color = Color.Parse("#" + match.Groups[1].Value);
            if (match.Groups[2].Value.Length > 0)
            {
                result.Add(new Segment(match.Groups[2].Value, color));
            }

            position = match.Index + match.Length;
        }

        if (position < text.Length)
        {
            AppendPlain(result, text[position..]);
        }

        return Merge(result);
    }

    /// <summary>Строит Inlines для TextBlock (переводы строк — LineBreak).</summary>
    public static void Apply(TextBlock target, string? text)
    {
        var inlines = new InlineCollection();

        foreach (var segment in Parse(text))
        {
            var lines = segment.Text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > 0)
                {
                    var run = new Run(lines[i]);
                    if (segment.Color is { } color)
                    {
                        run.Foreground = new SolidColorBrush(color);
                    }

                    inlines.Add(run);
                }

                if (i < lines.Length - 1)
                {
                    inlines.Add(new LineBreak());
                }
            }
        }

        target.Inlines = inlines;
    }

    private static void AppendPlain(List<Segment> result, string text)
    {
        var clean = text.Replace("[-]", "", StringComparison.Ordinal);
        if (clean.Length > 0)
        {
            result.Add(new Segment(clean, null));
        }
    }

    private static IReadOnlyList<Segment> Merge(List<Segment> segments)
    {
        if (segments.Count < 2)
        {
            return segments;
        }

        var merged = new List<Segment>(segments.Count);
        foreach (var segment in segments)
        {
            if (merged.Count > 0 && merged[^1].Color == segment.Color)
            {
                merged[^1] = merged[^1] with { Text = merged[^1].Text + segment.Text };
            }
            else
            {
                merged.Add(segment);
            }
        }

        return merged;
    }
}
