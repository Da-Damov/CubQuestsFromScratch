using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CubQuestsFromScratch.Core;

/// <summary>Баннер словаря (notes): placement/level/text.</summary>
public sealed class DictionaryNote
{
    public string Placement { get; init; } = "top";
    public string Level { get; init; } = "info";
    public string Text { get; init; } = "";
}

/// <summary>Строка табличного словаря. id — int, остальные значения — string.</summary>
public sealed class DictionaryRow
{
    public int? Id { get; init; }
    public string Name { get; init; } = "";
    public string Ru { get; init; } = "";
    public IReadOnlyDictionary<string, string> Values { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);
}

/// <summary>Табличный словарь (SPEC §4): {title, notes, columns, rows}.</summary>
public sealed class TableDictionary
{
    public string Key { get; init; } = "";
    public string Title { get; init; } = "";
    public IReadOnlyList<DictionaryNote> Notes { get; init; } = Array.Empty<DictionaryNote>();
    public IReadOnlyList<string> Columns { get; init; } = Array.Empty<string>();
    public IReadOnlyList<DictionaryRow> Rows { get; init; } = Array.Empty<DictionaryRow>();

    /// <summary>Все системные имена (name) словаря.</summary>
    public IReadOnlyCollection<string> Names { get; init; } = Array.Empty<string>();

    /// <summary>Строки с данным системным именем (дубли показывают оба ru).</summary>
    public IReadOnlyList<DictionaryRow> RowsByName(string name) =>
        Rows.Where(r => string.Equals(r.Name, name, StringComparison.Ordinal)).ToArray();

    public bool ContainsName(string name) =>
        name.Length > 0 && Names.Contains(name, StringComparer.Ordinal);
}

/// <summary>Набор словарей из data/dictionaries (ключ — имя файла без .json).</summary>
public sealed class DictionarySet
{
    public static readonly DictionarySet Empty = new(new Dictionary<string, TableDictionary>(StringComparer.Ordinal));

    private static readonly Dictionary<string, string> ColumnSynonyms = new(StringComparer.Ordinal)
    {
        ["русский перевод"] = "ru",
        ["русское название"] = "ru",
        ["системное имя"] = "name",
        ["номер"] = "id",
        ["внутренний номер"] = "id",
    };

    private readonly Dictionary<string, TableDictionary> _byKey;

    private DictionarySet(Dictionary<string, TableDictionary> byKey) => _byKey = byKey;

    public IReadOnlyDictionary<string, TableDictionary> All => _byKey;

    public TableDictionary? Get(string key) => _byKey.GetValueOrDefault(key);

    public bool ContainsKey(string key) => _byKey.ContainsKey(key);

    public static DictionarySet LoadFromDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"Нет каталога словарей: {directory}");
        }

        var byKey = new Dictionary<string, TableDictionary>(StringComparer.Ordinal);
        foreach (var path in Directory.EnumerateFiles(directory, "*.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            var key = Path.GetFileNameWithoutExtension(path);
            byKey[key] = Parse(File.ReadAllText(path), key);
        }

        return new DictionarySet(byKey);
    }

    public static TableDictionary Parse(string json, string key = "")
    {
        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Словарь «{key}»: некорректный JSON", ex);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidDataException($"Словарь «{key}»: корень должен быть объектом");
            }

            var title = Str(root, "title");
            var notes = ReadNotes(root);
            var columns = ReadColumns(root);
            var map = BuildColumnMap(columns);
            var rows = ReadRows(root, title, notes, map);

            return new TableDictionary
            {
                Key = key.Trim(),
                Title = title,
                Notes = notes,
                Columns = columns,
                Rows = rows,
                Names = rows.Select(r => r.Name).Where(n => n.Length > 0).Distinct(StringComparer.Ordinal).ToArray(),
            };
        }
    }

    private static List<DictionaryNote> ReadNotes(JsonElement root)
    {
        var notes = new List<DictionaryNote>();
        foreach (var item in Array(root, "notes"))
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var text = Str(item, "text");
            if (text.Length == 0)
            {
                continue;
            }

            var placement = Str(item, "placement");
            var level = Str(item, "level");
            notes.Add(new DictionaryNote
            {
                Placement = placement.Length > 0 ? placement : "top",
                Level = level.Length > 0 ? level : "info",
                Text = text,
            });
        }

        return notes;
    }

    private static List<string> ReadColumns(JsonElement root)
    {
        var columns = new List<string>();
        foreach (var item in Array(root, "columns"))
        {
            var column = item.ValueKind == JsonValueKind.String ? item.GetString() ?? "" : "";
            column = column.Trim();
            if (column.Length > 0)
            {
                columns.Add(column);
            }
        }

        return columns;
    }

    /// <summary>Исходное имя колонки → каноническое (trim, регистр не важен, синонимы).</summary>
    private static Dictionary<string, string> BuildColumnMap(IEnumerable<string> columns)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var column in columns)
        {
            var lowered = column.ToLowerInvariant();
            var canonical = ColumnSynonyms.TryGetValue(lowered, out var synonym) ? synonym : lowered;
            map[column] = canonical;
        }

        return map;
    }

    private static List<DictionaryRow> ReadRows(
        JsonElement root,
        string title,
        IReadOnlyList<DictionaryNote> notes,
        Dictionary<string, string> map)
    {
        var rows = new List<DictionaryRow>();
        var seen = new HashSet<(string, string)>();

        foreach (var item in Array(root, "rows"))
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            int? id = null;

            foreach (var prop in item.EnumerateObject())
            {
                var column = prop.Name.Trim();
                if (!map.TryGetValue(column, out var canonical))
                {
                    // Колонки вне columns не теряем: они могут понадобиться UI.
                    canonical = column.ToLowerInvariant();
                    map.TryAdd(column, canonical);
                }

                var value = Scalar(prop.Value);
                if (canonical == "id")
                {
                    id = ParseId(value);
                    continue;
                }

                values[canonical] = value;
            }

            var name = values.GetValueOrDefault("name", "").Trim();
            var ru = values.GetValueOrDefault("ru", "").Trim();
            values["name"] = name;
            values["ru"] = ru;

            if (IsGarbage(name, ru, title, notes))
            {
                continue;
            }

            if (!seen.Add((name, ru)))
            {
                continue;
            }

            rows.Add(new DictionaryRow
            {
                Id = id,
                Name = name,
                Ru = ru,
                Values = values,
            });
        }

        return rows;
    }

    private static bool IsGarbage(string name, string ru, string title, IReadOnlyList<DictionaryNote> notes)
    {
        if (name.Length == 0)
        {
            return true;
        }

        if (name.Contains("---", StringComparison.Ordinal))
        {
            return true;
        }

        if (string.Equals(name, title.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (notes.Any(n => string.Equals(n.Text, name, StringComparison.Ordinal)))
        {
            return true;
        }

        return ru == "???";
    }

    private static int? ParseId(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : null;

    private static string Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) ? Scalar(value).Trim() : "";

    private static IEnumerable<JsonElement> Array(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var item in value.EnumerateArray())
        {
            yield return item;
        }
    }

    private static string Scalar(JsonElement value) => (value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "",
        _ => value.GetRawText(),
    }).Trim();
}
