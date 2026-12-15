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

/// <summary>Тип таблицы: named (ключ name) или indexed (ключ data).</summary>
public enum TableKind
{
    Named,
    Indexed,
}

/// <summary>Спека таблицы (SPEC §4): явные для каждого файла, автоопределение запрещено.</summary>
public sealed class TableSpec
{
    public TableKind Kind { get; init; }
    /// <summary>Колонка ключа дедупа: name (named) или data (indexed).</summary>
    public string Key { get; init; } = "";
    public IReadOnlyList<string> Required { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Numeric { get; init; } = Array.Empty<string>();
}

/// <summary>Спецификации таблиц по ключу (имя файла без .json).</summary>
public static class TableSpecs
{
    public static readonly Dictionary<string, TableSpec> All = new(StringComparer.Ordinal)
    {
        ["items"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name" } },
        ["npcs"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name" } },
        ["pets"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name" } },
        ["colors_text"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name" } },
        ["ui_ids"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name" } },
        ["mobs"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name", "id" }, Numeric = new[] { "id" } },
        ["recipes"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name", "table" } },
        ["sprites"] = new TableSpec { Kind = TableKind.Named, Key = "name", Required = new[] { "name", "atlas" } },
        ["spawner_colors"] = new TableSpec { Kind = TableKind.Indexed, Key = "data", Required = new[] { "data", "hex" }, Numeric = new[] { "data", "r", "y", "b" } },
    };

    public static TableSpec? Get(string key) => All.TryGetValue(key, out var spec) ? spec : null;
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
        ["атлас"] = "atlas",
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

            var spec = TableSpecs.Get(key);
            if (spec is null)
            {
                throw new InvalidDataException($"Нет спеки для словаря «{key}»");
            }

            var title = Str(root, "title");
            var notes = ReadNotes(root);
            var columns = ReadColumns(root);
            var map = BuildColumnMap(columns);
            var rows = ReadRows(root, title, notes, map, spec);

            return new TableDictionary
            {
                Key = key.Trim(),
                Title = title,
                Notes = notes,
                Columns = columns,
                Rows = rows,
                Names = rows
                    .Select(r => r.Id is int id ? id.ToString(CultureInfo.InvariantCulture) : r.Name)
                    .Where(n => n.Length > 0)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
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
        Dictionary<string, string> map,
        TableSpec spec)
    {
        var rows = new List<DictionaryRow>();
        var seenData = new HashSet<int>();
        var seenNamed = new HashSet<(string Name, string Ru)>();

        foreach (var item in Array(root, "rows"))
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            int? id = null;
            int? data = null;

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

                if (canonical == "data")
                {
                    data = ParseId(value);
                    continue;
                }

                values[canonical] = value;
            }

            var requiredOk = true;
            foreach (var col in spec.Required)
            {
                if (col == "id")
                {
                    if (id is null)
                    {
                        requiredOk = false;
                        break;
                    }
                }
                else if (col == "data")
                {
                    if (data is null)
                    {
                        requiredOk = false;
                        break;
                    }
                }
                else if (values.GetValueOrDefault(col, "").Length == 0)
                {
                    requiredOk = false;
                    break;
                }
            }

            if (!requiredOk)
            {
                continue;
            }

            if (spec.Kind == TableKind.Indexed)
            {
                if (data is null || data < 0 || data > 63)
                {
                    continue;
                }

                var hex = values.GetValueOrDefault("hex", "");
                if (!IsHex6(hex))
                {
                    continue;
                }

                if (!seenData.Add(data.Value))
                {
                    continue;
                }

                NormalizeNumeric(values, spec.Numeric.Where(n => n != "data"));
                rows.Add(new DictionaryRow
                {
                    Id = data,
                    Name = "",
                    Ru = "",
                    Values = values,
                });
                continue;
            }

            // named
            var name = values.GetValueOrDefault("name", "").Trim();
            var ru = values.TryGetValue("ru", out var ruValue) ? ruValue : name;
            values["name"] = name;
            values["ru"] = ru;
            if (IsGarbage(name, ru, title, notes))
            {
                continue;
            }

            if (!seenNamed.Add((name, ru)))
            {
                continue;
            }

            NormalizeNumeric(values, spec.Numeric);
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

    private static bool IsHex6(string hex)
    {
        if (hex.Length != 7 || hex[0] != '#')
        {
            return false;
        }

        for (var i = 1; i < hex.Length; i++)
        {
            if (!Uri.IsHexDigit(hex[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static void NormalizeNumeric(Dictionary<string, string> values, IEnumerable<string> columns)
    {
        foreach (var column in columns)
        {
            if (values.TryGetValue(column, out var value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            {
                values[column] = number.ToString(CultureInfo.InvariantCulture);
            }
        }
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
