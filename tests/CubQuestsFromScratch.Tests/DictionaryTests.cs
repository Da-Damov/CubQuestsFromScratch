using System;
using System.IO;
using System.Linq;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class DictionaryTests
{
    private static DictionarySet Repo() => DictionarySet.LoadFromDirectory(RepoPaths.Dictionaries);

    [Fact]
    public void RepoItems_ParseWithTrim()
    {
        var items = Repo().Get("items");

        Assert.NotNull(items);
        Assert.Equal("Предметы", items!.Title);
        Assert.Equal(new[] { "ru", "name" }, items.Columns);
        Assert.Equal(3, items.Rows.Count);
        Assert.Contains("potion_strength", items.Names);
        Assert.StartsWith("Зелье", items.Rows[0].Ru);

        Assert.All(items.Rows, row =>
        {
            Assert.Equal(row.Ru.Trim(), row.Ru);
            Assert.Equal(row.Name.Trim(), row.Name);
        });
    }

    [Fact]
    public void RepoMobs_IdIsInt()
    {
        var mobs = Repo().Get("mobs");

        Assert.NotNull(mobs);
        Assert.Equal(new[] { "id", "ru", "name" }, mobs!.Columns);
        Assert.Equal(1, mobs.Rows[0].Id);
        Assert.Equal("Pig", mobs.Rows[0].Name);
        Assert.Equal("Свинья", mobs.Rows[0].Ru);
    }

    [Fact]
    public void RepoNpcs_ColumnSynonyms()
    {
        var npcs = Repo().Get("npcs");

        Assert.NotNull(npcs);
        Assert.Contains("Wizard", npcs!.Names);
        Assert.Contains("Warrior", npcs.Names);
        Assert.Contains("Viking", npcs.Names);
        var wizard = npcs.RowsByName("Wizard").Single();
        Assert.Equal("Волшебник", wizard.Ru);
        Assert.Single(npcs.Notes);
        Assert.Equal("info", npcs.Notes[0].Level);
    }

    [Fact]
    public void RepoColorsText_HasUnverifiedBanner()
    {
        var colors = Repo().Get("colors_text");

        Assert.NotNull(colors);
        Assert.Equal("warning", colors!.Notes.Single().Level);
        Assert.True(colors.ContainsName("white"));
    }

    [Fact]
    public void RepoSprites_RequiresNameAndAtlas()
    {
        var sprites = Repo().Get("sprites");

        Assert.NotNull(sprites);
        Assert.Equal(5, sprites!.Rows.Count);
        Assert.Contains("Hand", sprites.Names);
        Assert.Contains("Pro", sprites.Names);
    }

    [Fact]
    public void RepoSpawnerColors_Has64Rows_WithValidHex()
    {
        var colors = Repo().Get("spawner_colors");

        Assert.NotNull(colors);
        Assert.Equal(64, colors!.Rows.Count);
        Assert.Equal(System.Linq.Enumerable.Range(0, 64), colors.Rows.Select(r => r.Id!.Value));
        Assert.All(colors.Rows, r =>
        {
            var hex = r.Values["hex"];
            Assert.Equal(7, hex.Length);
            Assert.Equal('#', hex[0]);
            Assert.True(hex.Substring(1).All(Uri.IsHexDigit));
        });
    }

    [Fact]
    public void Parse_SkipsGarbageRows()
    {
        const string json = """
        {
          "title": "Заголовок",
          "notes": [{ "placement": "top", "level": "warning", "text": "Заметка" }],
          "columns": ["  Русский перевод  ", "Системное имя "],
          "rows": [
            { "  Русский перевод  ": " Имя ", "Системное имя ": " Keep " },
            { "Русский перевод": "", "Системное имя": "" },
            { "Русский перевод": "Заголовок", "Системное имя": "Заголовок" },
            { "Русский перевод": "Мусор", "Системное имя": "one --- two" },
            { "Русский перевод": "Дубль", "Системное имя": "Заметка" },
            { "Русский перевод": "???", "Системное имя": "Question" },
            { "Русский перевод": "Дубль1", "Системное имя": "Same" },
            { "Русский перевод": "Дубль2", "Системное имя": "Same" },
            { "Русский перевод": "Дубль1", "Системное имя": "Same" }
          ]
        }
        """;

        var dict = DictionarySet.Parse(json, "items");

        Assert.Equal(new[] { "Русский перевод", "Системное имя" }, dict.Columns);
        Assert.Equal(new[] { "Keep", "Same" }, dict.Names);
        Assert.Equal(3, dict.Rows.Count);
        Assert.Equal("Имя", dict.Rows[0].Ru);
        Assert.Equal("Keep", dict.Rows[0].Name);
        Assert.Equal(2, dict.RowsByName("Same").Count);
    }

    [Fact]
    public void Parse_TrimsColumnsAndKeysCaseInsensitive()
    {
        const string json = """
        {"title":"Т","columns":[" RU ","Name"],"rows":[{"RU":" А ","Name":" B "}]}
        """;

        var dict = DictionarySet.Parse(json, "items");

        Assert.Equal(new[] { "RU", "Name" }, dict.Columns);
        Assert.Equal("А", dict.Rows.Single().Ru);
        Assert.Equal("B", dict.Rows.Single().Name);
    }

    [Fact]
    public void Parse_IdFromColumnSynonyms()
    {
        const string json = """
        {"title":"Т","columns":["номер","ru","name"],"rows":[{"номер":" 42 ","ru":"Р","name":"N"}]}
        """;

        var row = DictionarySet.Parse(json, "mobs").Rows.Single();
        Assert.Equal(42, row.Id);
    }

    [Fact]
    public void Parse_WithoutSpec_Throws()
    {
        Assert.Throws<InvalidDataException>(() => DictionarySet.Parse("{\"title\":\"Т\"}"));
    }

    [Fact]
    public void Parse_InvalidJsonThrows()
    {
        var ex = Assert.Throws<InvalidDataException>(() => DictionarySet.Parse("{", "bad"));
        Assert.Contains("bad", ex.Message);
    }

    [Fact]
    public void Parse_SpawnerColors_SkipsInvalidRows()
    {
        const string json = """
        {
          "title": "Цветы data",
          "notes": [],
          "columns": ["data", "hex"],
          "rows": [
            { "data": 0, "hex": "#FFFFFF" },
            { "data": 64, "hex": "#FFFFFF" },
            { "data": 1, "hex": "FF0000" },
            { "data": 1, "hex": "#FF0000" }
          ]
        }
        """;

        var dict = DictionarySet.Parse(json, "spawner_colors");

        Assert.Equal(2, dict.Rows.Count);
        Assert.Equal(new[] { 0, 1 }, dict.Rows.Select(r => r.Id!.Value));
    }
}
