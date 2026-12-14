using System;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>
/// Тексты блока: label()/sum() из desktop-HTML, 1:1.
/// </summary>
public static class BlockSummary
{
    /// <summary>Сводка блока (без метки): sum(n) 1:1.</summary>
    public static string Sum(QuestBlock n, TagDefinition d, Func<string, string>? npcRu = null)
    {
        npcRu ??= static name => name;
        var a = n.Attrs;

        string A(string key) => a.TryGetValue(key, out var value) ? value : "";
        string Or(string value, string fallback) => string.IsNullOrEmpty(value) ? fallback : value;

        switch (n.Tag)
        {
            case "step":
                return A("id");
            case "option":
                return a.ContainsKey("auto")
                    ? $"→ {Or(A("auto"), "…")}{(string.IsNullOrEmpty(A("check")) ? "" : $" · {A("check")}с")}"
                    : $"«{A("text")}» → {Or(A("to"), "…")}";
            case "kill":
                return $"{Or(A("enemy"), "…")} ×{Or(A("count"), "1")}";
            case "collect":
            case "remove":
            case "place":
            case "consume":
                return $"{Or(Or(A("item"), A("target")), "…")} ×{Or(A("count"), "1")}";
            case "breakblock":
                return $"{Or(A("type"), "…")} ×{Or(A("count"), "1")}";
            case "craft":
                return $"{Or(A("name"), "…")} · {A("type")}";
            case "item":
                return $"{Or(A("name"), "…")}{(A("count") == "0" ? "" : " ×" + Or(A("count"), "1"))}";
            case "recipe":
                return $"{Or(A("name"), "…")} · {A("type")}";
            case "spawn":
                return $"{Or(A("mob"), "…")} · {Or(A("distance"), "5")} бл.";
            case "complete":
                return string.IsNullOrEmpty(A("count"))
                    ? $"{Or(A("quest"), "…")} · {A("step")}"
                    : $"count {A("count")}";
            case "existmobs":
                return Or(A("name"), "…");
            case "speak":
                return npcRu(Or(A("npc"), "…"));
            case "start":
                return Or(A("quest"), "…");
            case "spawnmobs":
                return A("value");
            case "reward":
            {
                var mode = Or(A("mode"), "exp");
                return mode switch
                {
                    "exp" => $"{Or(A("exp"), "0")} exp",
                    "item" => $"{Or(A("item"), "…")} ×{Or(A("count"), "1")}",
                    _ => $"{Or(A("recipe"), "…")} · {A("type")}",
                };
            }

            case "rewards":
                return Or(A("type"), "(шаблон)");
            case "pet":
                return $"{Or(A("name"), "…")} ур.{Or(A("level"), "?")}";
            case "mount":
                return Or(A("type"), "…");
            case "delay":
                return $"{Or(A("sec"), "?")}с";
            case "fade":
                return $"{Or(A("start"), "3")}с → {Or(A("delay"), "1.5")}с → {Or(A("reverse"), "1")}с";
            case "lerp":
                return $"{Or(A("speed"), "2")}× {(A("loop") == "true" ? "∞" : "")} {(A("reverse") == "true" ? "⇄" : "")}".TrimEnd();
            case "scale":
                return $"{Or(A("x"), "?")}×{Or(A("y"), "?")}";
            case "position":
                return $"{Or(A("x"), "0")}, {Or(A("y"), "0")}";
            case "rotation":
                return $"{Or(A("angle"), "0")}°";
            case "color":
                return string.IsNullOrEmpty(A("name"))
                    ? $"rgba({Or(A("r"), "0")},{Or(A("g"), "0")},{Or(A("b"), "0")},{Or(A("a"), "1")})"
                    : A("name");
            case "image":
                return $"{Or(A("atlas"), "GUI")} · {Or(A("sprite"), "…")}";
            case "click":
            case "window":
                return Or(A("id"), "…");
            case "condition":
                return Or(A("type"), "Сенсор");
            default:
                if (d.HasText)
                {
                    var text = n.Text ?? "";
                    return text.Length <= 46 ? text : text[..46];
                }

                var first = d.Attributes.Count > 0 ? d.Attributes[0].Key : "";
                return first.Length > 0 ? A(first) : "";
        }
    }
}
