using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Токены тем 1:1 из desktop-HTML: блок <c>:root{...}</c> (тёмная)
/// и <c>[data-theme="light"]{...}</c> (светлая). Значения — CSS-переменные.
/// Цвета категорий (<c>--c-*</c>) заданы только в :root и наследуются светлой темой.
/// </summary>
public static class Themes
{
    /// <summary>Переменные :root, за исключением --shadow/--zoom (см. <see cref="ShadowCss"/>).</summary>
    public static IReadOnlyDictionary<string, string> DarkTokens { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["bg"] = "#0E1116",
        ["sf"] = "#151A22",
        ["sf2"] = "#1C2230",
        ["sf3"] = "#242C3E",
        ["line"] = "#2E3850",
        ["tx"] = "#EAF0FA",
        ["dim"] = "#8E9AB4",
        ["canvas"] = "#10141B",
        ["dot"] = "#232C40",
        ["sel"] = "#FFFFFF",
        ["acc"] = "#FFAA00",
        ["accTx"] = "#1A1200",
        ["scrim"] = "rgba(4,6,10,.72)",
        ["ok"] = "#2FBF71",
        ["warn"] = "#FFAA00",
        ["err"] = "#FF4D6D",
        ["info"] = "#3D8BFF",
        ["c-step"] = "#FFAA00",
        ["c-tpl"] = "#FF7A1A",
        ["c-option"] = "#3D8BFF",
        ["c-auto"] = "#6E5BFF",
        ["c-cond"] = "#FF4D6D",
        ["c-act"] = "#2FBF71",
        ["c-text"] = "#00B8D4",
        ["c-journal"] = "#A855F7",
        ["c-reward"] = "#FFD500",
        ["c-fx"] = "#E452C8",
    };

    /// <summary>Переопределения светлой темы (остальные токены берутся из :root).</summary>
    public static IReadOnlyDictionary<string, string> LightTokens { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["bg"] = "#EFECE4",
        ["sf"] = "#FAF8F2",
        ["sf2"] = "#FFFFFF",
        ["sf3"] = "#ECE7DB",
        ["line"] = "#D6D0BF",
        ["tx"] = "#1B202B",
        ["dim"] = "#68718A",
        ["canvas"] = "#E9E5DA",
        ["dot"] = "#CFC8B4",
        ["sel"] = "#141821",
        ["acc"] = "#E89400",
        ["accTx"] = "#FFFFFF",
        ["scrim"] = "rgba(40,34,16,.35)",
    };

    /// <summary>--shadow из :root (строка CSS, для BoxShadows.Parse при необходимости).</summary>
    public const string ShadowCss = "0 16px 40px rgba(0,0,0,.55)";

    /// <summary>--shadow из светлой темы.</summary>
    public const string ShadowCssLight = "0 16px 34px rgba(80,64,24,.2)";

    public const string BodyFontKey = "BodyFont";
    public const string MonoFontKey = "MonoFont";
    public const string IconFontKey = "IconFont";

    public const string BodyFontUri = "avares://CubQuestsFromScratch/Assets/Fonts#Inter";
    public const string MonoFontUri = "avares://CubQuestsFromScratch/Assets/Fonts#JetBrains Mono";
    public const string IconFontUri = "avares://CubQuestsFromScratch/Assets/Fonts#Symbols Nerd Font Mono";

    /// <summary>Ключ ресурса для токена: bg → Bg, c-step → CStep.</summary>
    public static string KeyOf(string cssVar)
    {
        var parts = cssVar.Split('-', StringSplitOptions.RemoveEmptyEntries);
        var key = string.Empty;
        foreach (var part in parts)
        {
            key += char.ToUpperInvariant(part[0]) + part[1..];
        }

        return key;
    }

    /// <summary>Собирает ResourceDictionary с темами Dark/Light и общими шрифтовыми ресурсами.</summary>
    public static ResourceDictionary Create()
    {
        var root = new ResourceDictionary();

        root.ThemeDictionaries[ThemeVariant.Dark] = BuildTheme(DarkTokens, ShadowCss);
        root.ThemeDictionaries[ThemeVariant.Light] = BuildTheme(Merge(DarkTokens, LightTokens), ShadowCssLight);

        root[BodyFontKey] = new FontFamily(BodyFontUri);
        root[MonoFontKey] = new FontFamily(MonoFontUri);
        root[IconFontKey] = new FontFamily(IconFontUri);
        root["BaseFontSize"] = 14d;
        root["CanvasFontSize"] = 13d;

        return root;
    }

    /// <summary>Подключает темы к приложению; по умолчанию — тёмная (как в HTML).</summary>
    public static void Apply(Application app)
    {
        if (app.Resources is not { } resources)
        {
            throw new InvalidOperationException("Application.Resources не инициализирован");
        }

        resources.MergedDictionaries.Add(Create());
        app.RequestedThemeVariant = ThemeVariant.Dark;
    }

    /// <summary>Переключение темы (значение theme в app-data: dark/light).</summary>
    public static void SetTheme(Application app, string theme) =>
        app.RequestedThemeVariant = string.Equals(theme, "light", StringComparison.OrdinalIgnoreCase)
            ? ThemeVariant.Light
            : ThemeVariant.Dark;

    /// <summary>Цвет токена текущей темы без обращения к Application (для тестов и построения кистей).</summary>
    public static Color TokenColor(string cssVar, bool light = false)
    {
        var hex = DarkTokens.TryGetValue(cssVar, out var value) ? value : throw new KeyNotFoundException(cssVar);
        if (light && LightTokens.TryGetValue(cssVar, out var over))
        {
            hex = over;
        }

        return ParseColor(hex);
    }

    public static IBrush TokenBrush(string cssVar, bool light = false) => new SolidColorBrush(TokenColor(cssVar, light));

    /// <summary>Цвет категории палитры (c-step, c-tpl, ...) из :root.</summary>
    public static Color CategoryColor(string category) => TokenColor("c-" + category);

    public static IBrush CategoryBrush(string category) => new SolidColorBrush(CategoryColor(category));

    private static ResourceDictionary BuildTheme(IReadOnlyDictionary<string, string> tokens, string shadow)
    {
        var dict = new ResourceDictionary();
        foreach (var (name, value) in tokens)
        {
            dict[KeyOf(name)] = new SolidColorBrush(ParseColor(value));
        }

        dict["ShadowCss"] = shadow;
        return dict;
    }

    private static Dictionary<string, string> Merge(
        IReadOnlyDictionary<string, string> baseTokens,
        IReadOnlyDictionary<string, string> overrides)
    {
        var result = new Dictionary<string, string>(baseTokens, StringComparer.Ordinal);
        foreach (var (name, value) in overrides)
        {
            result[name] = value;
        }

        return result;
    }

    /// <summary>Разбор #RRGGBB и rgba(r,g,b,a) (значения формата CSS из HTML).</summary>
    public static Color ParseColor(string css)
    {
        css = css.Trim();
        if (css.StartsWith("rgba(", StringComparison.OrdinalIgnoreCase) ||
            css.StartsWith("rgb(", StringComparison.OrdinalIgnoreCase))
        {
            var inner = css[(css.IndexOf('(') + 1)..css.IndexOf(')')];
            var parts = inner.Split(',');
            var r = (byte)double.Parse(parts[0].Trim(), System.Globalization.CultureInfo.InvariantCulture);
            var g = (byte)double.Parse(parts[1].Trim(), System.Globalization.CultureInfo.InvariantCulture);
            var b = (byte)double.Parse(parts[2].Trim(), System.Globalization.CultureInfo.InvariantCulture);
            var a = parts.Length > 3
                ? (byte)Math.Round(double.Parse(parts[3].Trim(), System.Globalization.CultureInfo.InvariantCulture) * 255)
                : (byte)255;
            return Color.FromArgb(a, r, g, b);
        }

        return Color.Parse(css);
    }
}
