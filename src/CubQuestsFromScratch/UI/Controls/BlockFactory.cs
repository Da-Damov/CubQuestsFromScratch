using System;
using System.Collections.Generic;
using System.Linq;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>
/// Сборка блока по blkHTML(): выбор simple/container/soft, параметры силуэта,
/// TINT/TagTint и тексты label()/sum().
/// </summary>
public static class BlockFactory
{
    private static readonly HashSet<string> ParamTags = new(StringComparer.Ordinal)
    {
        "scale", "position", "rotation", "color", "persist", "from", "to",
    };

    private static readonly HashSet<string> ParamInner = new(StringComparer.Ordinal)
    {
        "label", "image", "lerp", "from", "to", "fade",
    };

    /// <summary>Создаёт контрол блока или null, если тега нет в реестре (blkHTML → "").</summary>
    public static BlockBase? Create(
        QuestBlock block,
        Registry registry,
        Func<string, string>? npcRu = null,
        bool flatTop = false)
    {
        var tag = registry.Find(block.Tag);
        if (tag is null)
        {
            return null;
        }

        var kids = block.Children;
        var isStep = tag.IsStep;
        var soft = tag.HasText && kids.Count > 0;
        var isContainer = !soft && (tag.IsContainer || (kids.Count > 0 && tag.Allowed.Count > 0));
        var auto = block.Tag == "option" && block.Attrs.ContainsKey("auto");
        var famParam = ParamTags.Contains(block.Tag);
        var inParam = ParamInner.Contains(block.Tag);

        var options = new BlockGeometryOptions
        {
            FamParam = famParam,
            InParam = inParam,
            FlatTop = flatTop || isStep,
            FlatBottom = isStep,
            IsStep = isStep,
            ItemTopZero = isContainer && kids.Count == 0,
            ItemBottomZero = isContainer && kids.Count == 0,
        };

        BlockBase result;
        if (isContainer)
        {
            var container = new BlockContainer();
            for (var i = 0; i < kids.Count; i++)
            {
                var childControl = Create(kids[i], registry, npcRu, flatTop: i == 0);
                if (childControl is not null)
                {
                    container.Body.Children.Add(childControl);
                }
            }

            result = container;
        }
        else if (soft)
        {
            var softBlock = new BlockSoft();
            for (var i = 0; i < kids.Count; i++)
            {
                var childControl = Create(kids[i], registry, npcRu, flatTop: i == 0);
                if (childControl is not null)
                {
                    softBlock.Kids.Children.Add(childControl);
                }
            }

            result = softBlock;
        }
        else
        {
            result = new BlockSimple();
        }

        result.TagName = block.Tag;
        result.Category = tag.Category;
        result.Options = options;
        result.Tint = TintOf(tag);
        result.Ink = Themes.ParseColor(TagTint.InkFor(tag.Category));
        result.AutoOption = auto;
        result.IsSystem = isStep && QuestValidator.SystemSteps.Contains(Attr(block, "id"));

        string? icon = tag.IsCondition ? Icons.Glyph(Icons.Kind.Hexagon) : null;
        var title = tag.Ru;
        if (block.Tag == "option")
        {
            if (auto)
            {
                title = "Авто-опция";
                icon = Icons.Glyph(Icons.Kind.Bolt);
            }
            else
            {
                title = "Кнопка";
            }
        }

        result.Title = title;
        result.IconGlyph = icon;

        if (!tag.HasText)
        {
            result.Summary = BlockSummary.Sum(block, tag, npcRu);
        }

        if (tag.HasText)
        {
            result.BodyText = block.Text;
        }

        return result;
    }

    /// <summary>Цвет блока: TINT тега, иначе --c-* категории из темы.</summary>
    public static Avalonia.Media.Color TintOf(TagDefinition tag)
    {
        var hex = TagTint.HexFor(tag.Name);
        return hex is not null ? Themes.ParseColor(hex) : Themes.CategoryColor(tag.Category);
    }

    private static string Attr(QuestBlock block, string key) =>
        block.Attrs.TryGetValue(key, out var value) ? value : "";
}
