using System;
using System.Collections.Generic;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>
/// Глифы Nerd Fonts (Symbols Only) вместо emoji/символов HTML (SPEC §1.1).
/// Таблица соответствия: HTML-символ → codepoint Font Awesome в Symbols Nerd Font.
/// ⚡ U+F0E7 bolt · ▾ U+F0D7 caret-down · ▸ U+F0DA caret-right · ◂ U+F0D9 caret-left
/// ↑ U+F062 arrow-up · ↓ U+F063 arrow-down · ⧉ U+F24D clone · ✕ U+F00D times
/// ✎ U+F040 pencil · ⤴ U+F047 arrows · ＋ U+F067 plus · ⇩ U+F019 download
/// ↵ U+F149 level-down · ✓ U+F00C check · 📁 U+F07B folder · ⚠ U+F071 warning
/// (svg file/hex в HTML) U+F15B file · U+F0B1 hexagon · U+F1B2 cube.
/// </summary>
public static class Icons
{
    public enum Kind
    {
        Bolt,
        ChevronDown,
        ChevronRight,
        ChevronLeft,
        Up,
        Down,
        Duplicate,
        Delete,
        Rename,
        Move,
        Plus,
        Download,
        Enter,
        Check,
        Folder,
        FolderOpen,
        File,
        Warning,
        Hexagon,
        Copy,
        Exchange,
        Search,
        Settings,
        Refresh,
        Save,
        Code,
        Undo,
        List,
        Question,
    }

    private static readonly Dictionary<Kind, string> GlyphMap = new()
    {
        [Kind.Bolt] = "\uF0E7",
        [Kind.ChevronDown] = "\uF0D7",
        [Kind.ChevronRight] = "\uF0DA",
        [Kind.ChevronLeft] = "\uF0D9",
        [Kind.Up] = "\uF062",
        [Kind.Down] = "\uF063",
        [Kind.Duplicate] = "\uF24D",
        [Kind.Delete] = "\uF00D",
        [Kind.Rename] = "\uF040",
        [Kind.Move] = "\uF047",
        [Kind.Plus] = "\uF067",
        [Kind.Download] = "\uF019",
        [Kind.Enter] = "\uF149",
        [Kind.Check] = "\uF00C",
        [Kind.Folder] = "\uF07B",
        [Kind.FolderOpen] = "\uF07C",
        [Kind.File] = "\uF15B",
        [Kind.Warning] = "\uF071",
        [Kind.Hexagon] = "\uF0B1",
        [Kind.Copy] = "\uF0C5",
        [Kind.Exchange] = "\uF0EC",
        [Kind.Search] = "\uF002",
        [Kind.Settings] = "\uF013",
        [Kind.Refresh] = "\uF021",
        [Kind.Save] = "\uF0C7",
        [Kind.Code] = "\uF121",
        [Kind.Undo] = "\uF0E2",
        [Kind.List] = "\uF00B",
        [Kind.Question] = "\uF128",
    };

    public static IReadOnlyDictionary<Kind, string> All => GlyphMap;

    public static string Glyph(Kind kind) =>
        GlyphMap.TryGetValue(kind, out var glyph) ? glyph : throw new ArgumentOutOfRangeException(nameof(kind));
}
