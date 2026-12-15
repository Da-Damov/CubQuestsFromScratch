using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using CubQuestsFromScratch.UI.Controls;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class CanvasViewTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static CanvasView CreateView(ProjectNode? quest, double zoom = 1)
    {
        var view = new CanvasView
        {
            Registry = Registry,
            NpcRu = id => id == "Wizard" ? "Волшебник" : id,
            Zoom = zoom,
        };
        view.SetQuest(quest);
        return view;
    }

    private static IEnumerable<TextBlock> Texts(CanvasView view) =>
        view.GetLogicalDescendants().OfType<TextBlock>();

    [AvaloniaFact]
    public void Hat_Chips_And_Tail_Match_Html()
    {
        var quest = ProjectNode.Quest(
            "MyQuest.xml",
            "Основной Квест",
            "Wizard",
            new List<QuestBlock>
            {
                Step("#start"),
                B("kill", A(("enemy", "Spider"), ("count", "2"))),
            },
            new QuestGate { Quest = "Основной Квест", Step = "go_to_warrior_step" },
            daily: true);

        var view = CreateView(quest);

        Assert.Equal("Основной Квест", view.HatTitle);
        Assert.Equal(new[] { "Волшебник", "MyQuest.xml", "2 шагов", "daily", "после «Основной Квест»" }, view.Chips);
        Assert.Equal(56, view.TailHeight);

        // два блока верхнего уровня: контейнер-шаг и простой kill
        var blocks = view.RootBlocks.OfType<BlockBase>().ToList();
        Assert.Contains(blocks, b => b is BlockContainer && b.Title == "Шаг");
        Assert.Contains(blocks, b => b is BlockSimple && b.Title == "Убить мобов");
    }

    [AvaloniaFact]
    public void NoQuest_Shows_Empty_Hat()
    {
        var view = CreateView(null);
        Assert.Empty(view.RootBlocks);
        Assert.Equal("", view.HatTitle);
        Assert.Empty(view.Chips);
    }

    [AvaloniaFact]
    public void Zoom_Changes_Only_FontSize()
    {
        var quest = ProjectNode.Quest(
            "MyQuest.xml",
            "Квест",
            "Wizard",
            new List<QuestBlock> { Step("#start") });

        var view = CreateView(quest);
        var block = view.RootBlocks.OfType<BlockBase>().Single();
        var optionsBefore = block.Options;

        view.Zoom = 1.2;

        Assert.Equal(13 * 1.2, block.BaseFontSize, 3);
        Assert.Equal(optionsBefore, block.Options);
    }

    [AvaloniaFact]
    public void Incremental_Render_Reuses_Unchanged_Blocks()
    {
        var first = Step("#start");
        var second = B("kill", A(("enemy", "Spider"), ("count", "2")));
        var quest = ProjectNode.Quest("MyQuest.xml", "Квест", "Wizard", new List<QuestBlock> { first, second });

        var view = CreateView(quest);
        var stepBefore = view.RootBlocks.OfType<BlockContainer>().Single();
        var killBefore = view.RootBlocks.OfType<BlockSimple>().Single();

        // Равные данные — контролы не пересоздаются
        view.SetQuest(quest);
        Assert.Same(stepBefore, view.RootBlocks.OfType<BlockContainer>().Single());
        Assert.Same(killBefore, view.RootBlocks.OfType<BlockSimple>().Single());

        // Изменён только kill: пересоздаётся его ветка, шаг переиспользуется
        second.Attrs["count"] = "3";
        view.SetQuest(quest);
        Assert.Same(stepBefore, view.RootBlocks.OfType<BlockContainer>().Single());
        var killAfter = view.RootBlocks.OfType<BlockSimple>().Single();
        Assert.NotSame(killBefore, killAfter);
        Assert.Equal("Spider ×3", killAfter.Summary);
    }

    [AvaloniaFact]
    public void Container_Children_Sync_Incrementally()
    {
        var step = Step("#start");
        var quest = ProjectNode.Quest("MyQuest.xml", "Квест", "Wizard", new List<QuestBlock> { step });
        var view = CreateView(quest);

        var container = view.RootBlocks.OfType<BlockContainer>().Single();
        Assert.Single(container.Body.Children);

        // В модель добавили ребёнка — он появляется в «рту» без пересоздания контейнера
        step.Children.Add(B("desc", text: "Новый текст"));
        view.SetQuest(quest);
        Assert.Same(container, view.RootBlocks.OfType<BlockContainer>().Single());
        Assert.Equal(2, container.Body.Children.Count);
    }

    private static QuestBlock Step(string id) => new()
    {
        Id = BlockId.New(),
        Tag = "step",
        Attrs = A(("id", id)),
        Children = new List<QuestBlock>
        {
            B("desc", text: "Текст шага"),
        },
    };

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
        var dict = new Dictionary<string, string>(System.StringComparer.Ordinal);
        foreach (var (key, value) in attrs)
        {
            dict[key] = value;
        }

        return dict;
    }
}
