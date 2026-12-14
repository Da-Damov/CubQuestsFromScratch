using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class TagTintTests
{
    [Fact]
    public void Map_MatchesHtmlTint()
    {
        var html = File.ReadAllText(RepoPaths.DesktopHtml);
        var block = Regex.Match(html, @"const TINT=\{(?<body>[\s\S]*?)\n\};");
        Assert.True(block.Success, "const TINT= не найден");

        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(block.Groups["body"].Value, @"([a-z]+):""(#[0-9A-Fa-f]{6})"""))
        {
            map[m.Groups[1].Value] = m.Groups[2].Value.ToUpperInvariant();
        }

        Assert.Equal(map.Count, TagTint.Map.Count);
        foreach (var (tag, hex) in map)
        {
            Assert.True(TagTint.Map.TryGetValue(tag, out var actual), $"нет оттенка тега {tag}");
            Assert.Equal(hex, actual!.ToUpperInvariant());
        }
    }

    [Fact]
    public void EveryRegistryTag_HasTintOrCategory()
    {
        var registry = Registry.Load(RepoPaths.Registry);
        foreach (var tag in registry.Tags.Values)
        {
            var tint = TagTint.HexFor(tag.Name);
            if (tint is not null)
            {
                Assert.Matches("^#[0-9A-F]{6}$", tint);
            }
            else
            {
                // запасной цвет — цвет категории из :root
                Assert.NotNull(typeof(Themes).GetMethod(nameof(Themes.CategoryColor)));
                Themes.CategoryColor(tag.Category);
            }
        }
    }

    [Fact]
    public void Ink_CoversAllCategories()
    {
        var registry = Registry.Load(RepoPaths.Registry);
        var categories = registry.Tags.Values.Select(t => t.Category).Distinct().OrderBy(c => c);
        foreach (var category in categories)
        {
            Assert.True(TagTint.CategoryInk.ContainsKey(category), $"нет --ink категории {category}");
        }
    }
}
