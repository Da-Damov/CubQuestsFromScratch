using System;
using System.Collections.Generic;
using System.Linq;

namespace CubQuestsFromScratch.Core;

/// <summary>
/// Экспорт XML квеста 1:1 с HTML questXML/nodeXML/attrStr
/// (включая пустую строку после &lt;quest&gt; и между шагами).
/// </summary>
public sealed class QuestXmlWriter
{
    private static readonly string[] InlineTextTags = { "intro", "desc", "finish" };
    private static readonly string[] ParamColorAttrs = { "r", "g", "b", "a" };

    private readonly Registry _registry;

    public QuestXmlWriter(Registry registry) => _registry = registry;

    public static QuestXmlWriter FromData() => new(Registry.Load(DataPaths.Registry));

    public string QuestXml(ProjectNode quest)
    {
        var lines = new List<string>
        {
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>",
            $"<quest npc=\"{EscAttr(quest.Npc)}\" title=\"{EscAttr(quest.Title)}\">",
        };

        var gate = quest.Gate;
        if (gate is not null && (!string.IsNullOrEmpty(gate.Quest) || !string.IsNullOrEmpty(gate.Step)))
        {
            var attrs = "";
            if (!string.IsNullOrEmpty(gate.Quest))
            {
                attrs += $" quest=\"{EscAttr(gate.Quest)}\"";
            }

            if (!string.IsNullOrEmpty(gate.Step))
            {
                attrs += $" step=\"{EscAttr(gate.Step)}\"";
            }

            lines.Add($"  <complete{attrs}/>");
        }

        if (quest.Daily)
        {
            lines.Add("  <daily/>");
        }

        lines.Add("");
        lines.Add(string.Join("\n\n", quest.Steps.Select(s => NodeXml(s, 1))));
        lines.Add("</quest>");
        return string.Join("\n", lines);
    }

    public string NodeXml(QuestBlock block, int depth)
    {
        var definition = _registry.Find(block.Tag)
            ?? throw new InvalidOperationException($"Неизвестный тег <{block.Tag}> — нет в реестре");

        var pad = new string(' ', depth * 2);
        var at = AttrStr(block);
        var kids = string.Join("\n", block.Children.Select(c => NodeXml(c, depth + 1)));
        var text = block.Text ?? "";
        var isInlineText = InlineTextTags.Contains(block.Tag);

        if (definition.IsText)
        {
            if (isInlineText && text.Length > 0 && kids.Length == 0)
            {
                return $"{pad}<{block.Tag}{at}>{Esc(text)}</{block.Tag}>";
            }

            var inner = isInlineText
                ? (text.Length > 0 ? Esc(text) : "") + (kids.Length > 0 ? (text.Length > 0 ? "\n" : "") + kids : "")
                : (kids.Length > 0 ? kids + "\n" : "") + (text.Length > 0 ? Esc(text) : "");

            if (inner.Length == 0)
            {
                return $"{pad}<{block.Tag}{at}></{block.Tag}>";
            }

            var indented = string.Join("\n", inner.Split('\n')
                .Select(line => line.Length > 0 ? pad + "  " + line : line));
            return $"{pad}<{block.Tag}{at}>\n{indented}\n{pad}</{block.Tag}>";
        }

        if (block.Children.Count == 0)
        {
            return $"{pad}<{block.Tag}{at}/>";
        }

        return $"{pad}<{block.Tag}{at}>\n{kids}\n{pad}</{block.Tag}>";
    }

    public string AttrStr(QuestBlock block)
    {
        var definition = _registry.Find(block.Tag)
            ?? throw new InvalidOperationException($"Неизвестный тег <{block.Tag}> — нет в реестре");

        var attrs = block.Attrs;
        var isAuto = attrs.ContainsKey("auto");
        var parts = new List<string>();

        foreach (var field in definition.Attributes)
        {
            var value = attrs.GetValueOrDefault(field.Key);
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            if (block.Tag == "option")
            {
                if (isAuto && (field.Key == "to" || field.Key == "text"))
                {
                    continue;
                }

                if (!isAuto && (field.Key is "auto" or "check" or "start"))
                {
                    continue;
                }
            }

            if (block.Tag == "complete" && attrs.TryGetValue("count", out var count) && count.Length > 0 &&
                (field.Key == "quest" || field.Key == "step"))
            {
                continue;
            }

            if (block.Tag == "reward")
            {
                var mode = attrs.GetValueOrDefault("mode") is { Length: > 0 } m ? m : "exp";
                if (mode == "exp" && field.Key != "exp")
                {
                    continue;
                }

                if (mode == "item" && field.Key is not ("item" or "count"))
                {
                    continue;
                }

                if (mode == "recipe" && field.Key is not ("recipe" or "type"))
                {
                    continue;
                }

                if (field.Key == "mode")
                {
                    continue;
                }
            }

            if (block.Tag == "color" && attrs.GetValueOrDefault("name") is { Length: > 0 } &&
                ParamColorAttrs.Contains(field.Key))
            {
                continue;
            }

            parts.Add($"{field.Key}=\"{EscAttr(value)}\"");
        }

        return parts.Count > 0 ? " " + string.Join(" ", parts) : "";
    }

    public static string Esc(string? value) => (value ?? "")
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);

    public static string EscAttr(string? value) => Esc(value).Replace("\"", "&quot;", StringComparison.Ordinal);
}
