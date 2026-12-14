using System;
using System.Collections.Generic;

namespace CubQuestsFromScratch.Core;

/// <summary>
/// Индивидуальные оттенки тегов — карта <c>TINT</c> из desktop-HTML (SPEC §3).
/// Значения только здесь; UI берёт цвет через <see cref="HexFor"/>.
/// </summary>
public static class TagTint
{
    /// <summary>Тег → HEX. Для отсутствующих тегов цвет берётся из категории темы.</summary>
    public static IReadOnlyDictionary<string, string> Map { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["step"] = "#FFAA00",
        ["killstep"] = "#FF7A1A",
        ["collectstep"] = "#FF8C2B",
        ["removestep"] = "#F0640F",
        ["craftstep"] = "#FF9838",
        ["consumestep"] = "#E86F1F",
        ["notify"] = "#2E7CE6",
        ["kill"] = "#FF4D6D",
        ["death"] = "#E63E5C",
        ["collect"] = "#FF6B71",
        ["remove"] = "#F0435F",
        ["place"] = "#FF5C86",
        ["breakblock"] = "#E85570",
        ["craft"] = "#FF7059",
        ["mount"] = "#F65E86",
        ["consume"] = "#FF8A70",
        ["pet"] = "#F2557D",
        ["speak"] = "#E94F8A",
        ["complete"] = "#FF6595",
        ["existmobs"] = "#D94A66",
        ["inverse"] = "#C94058",
        ["click"] = "#FF7A9A",
        ["window"] = "#E85C7A",
        ["useteleporter"] = "#F0688C",
        ["look"] = "#FF5F74",
        ["walk"] = "#EF5470",
        ["jump"] = "#FF6E82",
        ["condition"] = "#D9556F",
        ["spawn"] = "#26B36A",
        ["clearmobs"] = "#37C97E",
        ["spawnmobs"] = "#1FA85F",
        ["start"] = "#45D08C",
        ["attention"] = "#29BB74",
        ["teleport"] = "#1E9E58",
        ["delay"] = "#3AD189",
        ["reward"] = "#2FBF71",
        ["intro"] = "#00D9A6",
        ["desc"] = "#00B8D4",
        ["finish"] = "#009FC2",
        ["label"] = "#1FC4DE",
        ["row"] = "#0AA9C6",
        ["image"] = "#12B7D2",
        ["info"] = "#A855F7",
        ["journal"] = "#9333EA",
        ["replace"] = "#B06AF5",
        ["append"] = "#9D4EDD",
        ["rewards"] = "#FFD500",
        ["fade"] = "#E452C8",
        ["lerp"] = "#D648C0",
        ["from"] = "#EE6AD2",
        ["to"] = "#C93FB4",
        ["scale"] = "#F05ED0",
        ["position"] = "#DA4AC4",
        ["rotation"] = "#E968CE",
        ["color"] = "#CF44BC",
        ["persist"] = "#F277D6",
    };

    /// <summary>--ink категорий из CSS <c>.cat-*</c>: цвет текста на плашке блока.</summary>
    public static IReadOnlyDictionary<string, string> CategoryInk { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["step"] = "#1A1200",
        ["tpl"] = "#1A0E00",
        ["option"] = "#FFFFFF",
        ["cond"] = "#FFFFFF",
        ["act"] = "#03180C",
        ["text"] = "#03222A",
        ["journal"] = "#FFFFFF",
        ["reward"] = "#1A1500",
        ["fx"] = "#FFFFFF",
    };

    /// <summary>HEX оттенка тега или null, если тег наследует цвет категории.</summary>
    public static string? HexFor(string tag) => Map.TryGetValue(tag, out var hex) ? hex : null;

    /// <summary>HEX текста категории; неизвестная категория — цвет основного текста темы.</summary>
    public static string InkFor(string category) =>
        CategoryInk.TryGetValue(category, out var ink) ? ink : "#EAF0FA";
}
