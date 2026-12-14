using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using CubQuestsFromScratch.UI.Controls;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class BlockTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    [Fact]
    public void Summary_MatchesHtmlVectors()
    {
        Assert.Equal("Spider ×3", Sum("kill", A(("enemy", "Spider"), ("count", "3"))));
        Assert.Equal("→ #close · 0.5с", Sum("option", A(("auto", "#close"), ("check", "0.5"))));
        Assert.Equal("«Ок» → #end", Sum("option", A(("to", "#end"), ("text", "Ок"))));
        Assert.Equal("Spider · 5 бл.", Sum("spawn", A(("mob", "Spider"), ("distance", "5"))));
        Assert.Equal("100 exp", Sum("reward", A(("mode", "exp"), ("exp", "100"))));
        Assert.Equal("2.5с", Sum("delay", A(("sec", "2.5"))));

        var speak = B("speak", A(("npc", "Wizard")));
        Assert.Equal("Волшебник", BlockSummary.Sum(speak, Registry.Find("speak")!, npc => npc == "Wizard" ? "Волшебник" : npc));
    }

    [Fact]
    public void Factory_ChoosesShapeAndTint()
    {
        var simple = BlockFactory.Create(B("kill", A(("enemy", "Spider"), ("count", "3"))), Registry);
        Assert.IsType<BlockSimple>(simple);
        Assert.Equal(Color.Parse("#FF4D6D"), simple!.Tint);

        var container = BlockFactory.Create(
            B("step", A(("id", "new_step")), kids: new[]
            {
                B("desc", text: "Текст"),
                B("option", A(("to", "#close"), ("text", "Ок"))),
            }),
            Registry);
        Assert.IsType<BlockContainer>(container);
        Assert.Equal(Color.Parse("#FFAA00"), container!.Tint);
        Assert.Equal(2, ((BlockContainer)container).Body.Children.Count);

        var soft = BlockFactory.Create(
            B("intro", text: "Первый текст", kids: new[] { B("label", text: "Крупный") }),
            Registry);
        Assert.IsType<BlockSoft>(soft);

        var auto = BlockFactory.Create(B("option", A(("auto", ""), ("check", "0.5"))), Registry);
        Assert.True(auto!.AutoOption);
        Assert.Equal("Авто-опция", auto.Title);
        Assert.Equal(Icons.Glyph(Icons.Kind.Bolt), auto.IconGlyph);
    }

    [AvaloniaFact]
    public void AllCategories_Render()
    {
        var panel = new StackPanel();
        var categories = new HashSet<string>();

        void Add(QuestBlock block, bool selected = false)
        {
            var control = BlockFactory.Create(block, Registry);
            Assert.NotNull(control);
            categories.Add(control!.Category);
            control.Selected = selected;
            panel.Children.Add(control);
        }

        Add(B("step", A(("id", "new_step")), kids: new[]
        {
            B("desc", text: "Поговори с волшебником"),
            B("option", A(("to", "#close"), ("text", "Ок"))),
        }), selected: true);

        Add(B("killstep", A(("id", "kill_step")), kids: new[]
        {
            B("kill", A(("enemy", "Spider"), ("count", "3"))),
            B("option", A(("to", "#end"), ("text", "Ок"))),
        }));

        Add(B("option", A(("auto", ""), ("check", "0.5"))));
        Add(B("kill", A(("enemy", "Spider"), ("count", "3"))));
        Add(B("spawn", A(("mob", "Spider"), ("distance", "5"))));
        Add(B("intro", text: "Привет, [FF0000]герой[-]!"));
        Add(B("intro", text: "Текст с детьми", kids: new[] { B("label", text: "Крупный текст") }));
        Add(B("info", kids: new[] { B("desc", text: "Запись в журнал") }));
        Add(B("rewards", A(("type", "Display")), kids: new[] { B("reward", A(("mode", "exp"), ("exp", "100"))) }));
        Add(B("fade", A(("start", "3")), kids: new[]
        {
            B("scale", A(("x", "1.2"), ("y", "1.2"))),
            B("position", A(("x", "10"), ("y", "20"))),
        }));

        var host = new Border
        {
            Background = new SolidColorBrush(Themes.TokenColor("canvas")),
            Padding = new Thickness(18),
            Width = 620,
            Child = panel,
        };

        var frame = HeadlessRender.Capture(host, 620, 1250, "03-blocks");

        foreach (var category in new[] { "step", "tpl", "option", "cond", "act", "text", "journal", "reward", "fx" })
        {
            Assert.Contains(category, categories);
        }

        // плашка шага (TINT #FFAA00) видна на холсте
        var found = false;
        for (var y = 0; y < 300 && !found; y += 2)
        {
            for (var x = 0; x < 620; x += 2)
            {
                var c = HeadlessRender.PixelAt(frame, x, y);
                if (c.R > 240 && c.G > 150 && c.G < 190 && c.B < 20)
                {
                    found = true;
                    break;
                }
            }
        }

        Assert.True(found, "не найден цвет шага на отрендеренном холсте");
    }

    private static string Sum(string tag, Dictionary<string, string> attrs) =>
        BlockSummary.Sum(B(tag, attrs), Registry.Find(tag)!);

    private static QuestBlock B(
        string tag,
        Dictionary<string, string>? attrs = null,
        string text = "",
        QuestBlock[]? kids = null) => new()
    {
        Id = BlockId.New(),
        Tag = tag,
        Text = text,
        Attrs = attrs ?? new Dictionary<string, string>(),
        Children = kids is null ? new List<QuestBlock>() : new List<QuestBlock>(kids),
    };

    private static Dictionary<string, string> A(params (string Key, string Value)[] attrs)
    {
        var dict = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in attrs)
        {
            dict[key] = value;
        }

        return dict;
    }
}
