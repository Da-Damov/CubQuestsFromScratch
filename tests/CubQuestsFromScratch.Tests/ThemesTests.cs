using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Avalonia.Media;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class ThemesTests
{
    [Fact]
    public void DarkTokens_MatchRootCss()
    {
        var css = ExtractCssBlock(":root{");

        Assert.Equal(
            css.Keys.OrderBy(k => k, StringComparer.Ordinal),
            Themes.DarkTokens.Keys.OrderBy(k => k, StringComparer.Ordinal));

        foreach (var (name, value) in css)
        {
            Assert.Equal(Themes.ParseColor(value), Themes.ParseColor(Themes.DarkTokens[name]));
        }
    }

    [Fact]
    public void LightTokens_MatchLightCss()
    {
        var css = ExtractCssBlock("[data-theme=\"light\"]{");

        Assert.Equal(
            css.Keys.OrderBy(k => k, StringComparer.Ordinal),
            Themes.LightTokens.Keys.OrderBy(k => k, StringComparer.Ordinal));

        foreach (var (name, value) in css)
        {
            Assert.Equal(Themes.ParseColor(value), Themes.ParseColor(Themes.LightTokens[name]));
        }
    }

    [Fact]
    public void Light_IsDarkPlusOverrides()
    {
        var dict = Themes.Create();
        var dark = Assert.IsType<Avalonia.Controls.ResourceDictionary>(dict.ThemeDictionaries[Avalonia.Styling.ThemeVariant.Dark]);
        var light = Assert.IsType<Avalonia.Controls.ResourceDictionary>(dict.ThemeDictionaries[Avalonia.Styling.ThemeVariant.Light]);

        Assert.Equal(((SolidColorBrush)dark["Bg"]!).Color, Themes.ParseColor("#0E1116"));
        Assert.Equal(((SolidColorBrush)light["Bg"]!).Color, Themes.ParseColor("#EFECE4"));
        // цвет категории не переопределяется светлой темой
        Assert.Equal(((SolidColorBrush)dark["CStep"]!).Color, ((SolidColorBrush)light["CStep"]!).Color);
        // шрифтовые ресурсы общие
        Assert.IsType<FontFamily>(dict[Themes.BodyFontKey]);
        Assert.IsType<FontFamily>(dict[Themes.MonoFontKey]);
        Assert.IsType<FontFamily>(dict[Themes.IconFontKey]);
        Assert.Equal("Inter", ((FontFamily)dict[Themes.BodyFontKey]!).Name);
        Assert.Equal("JetBrains Mono", ((FontFamily)dict[Themes.MonoFontKey]!).Name);
        Assert.Equal("Symbols Nerd Font Mono", ((FontFamily)dict[Themes.IconFontKey]!).Name);
    }

    [Fact]
    public void CategoryColors_CoverHtmlCategories()
    {
        foreach (var (category, hex) in CategoryCss())
        {
            Assert.Equal(Themes.ParseColor(hex), Themes.CategoryColor(category));
        }
    }

    private static Dictionary<string, string> ExtractCssBlock(string anchor)
    {
        var html = File.ReadAllText(RepoPaths.DesktopHtml);
        var start = html.IndexOf(anchor, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Якорь {anchor} не найден");
        start += anchor.Length;
        var end = html.IndexOf('}', start);
        Assert.True(end > start);

        var body = html[start..end];
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(body, @"--([a-zA-Z0-9-]+)\s*:\s*([^;]+);"))
        {
            var value = m.Groups[2].Value.Trim();
            if (m.Groups[1].Value is "shadow" or "zoom")
            {
                continue;
            }

            result[m.Groups[1].Value] = value;
        }

        return result;
    }

    private static Dictionary<string, string> CategoryCss()
    {
        var html = File.ReadAllText(RepoPaths.DesktopHtml);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(html, @"--c-([a-z]+)\s*:\s*(#[0-9A-Fa-f]{6})"))
        {
            if (!result.ContainsKey(m.Groups[1].Value))
            {
                result[m.Groups[1].Value] = m.Groups[2].Value;
            }
        }

        return result;
    }
}
