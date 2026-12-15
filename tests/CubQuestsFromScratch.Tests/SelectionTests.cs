using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using CubQuestsFromScratch.UI.Controls;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class SelectionTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    [Fact]
    public void Click_Selects_Single_Block()
    {
        var selection = new Selection();
        selection.Click("a", additive: false);
        Assert.Equal("a", selection.CurrentId);
        Assert.True(selection.Contains("a"));

        selection.Click("b", additive: false);
        Assert.Equal(new[] { "b" }, selection.Ids);
        Assert.Equal("b", selection.CurrentId);
    }

    [Fact]
    public void CtrlClick_Toggles_And_Keeps_Last()
    {
        var selection = new Selection();
        selection.Click("a", additive: false);
        selection.Click("b", additive: true);
        selection.Click("c", additive: true);
        Assert.Equal(new[] { "a", "b", "c" }, selection.Ids);
        Assert.Equal("c", selection.CurrentId);

        // снятие последнего: sel = последний оставшийся
        selection.Click("c", additive: true);
        Assert.Equal(new[] { "a", "b" }, selection.Ids);
        Assert.Equal("b", selection.CurrentId);

        selection.Click("a", additive: true);
        selection.Click("b", additive: true);
        Assert.Empty(selection.Ids);
        Assert.Null(selection.CurrentId);
    }

    [Fact]
    public void TopSelected_Excludes_Selected_Children()
    {
        var selection = new Selection();
        var step = B("step", new[] { B("desc"), B("option", new[] { B("journal") }) });
        var kill = B("kill");

        selection.SetMany(new[] { step.Id, step.Children[0].Id, kill.Id });
        var top = selection.TopSelected(new[] { step, kill });

        Assert.Equal(new[] { step.Id, kill.Id }, top);
    }

    [Fact]
    public void Marquee_Threshold_And_Additive()
    {
        var selection = new Selection();
        selection.Set("old");

        selection.BeginMarquee(new Point(10, 10), additive: true);
        Assert.False(selection.UpdateMarquee(new Point(12, 12))); // < 5px
        Assert.False(selection.MarqueeMoved);

        Assert.True(selection.UpdateMarquee(new Point(30, 30)));
        Assert.True(selection.MarqueeMoved);
        Assert.Equal(new Rect(10, 10, 20, 20), selection.MarqueeRect);

        var blocks = new (string Id, Rect Bounds)[]
        {
            ("old", new Rect(0, 0, 5, 5)),
            ("hit", new Rect(20, 20, 25, 25)),
            ("miss", new Rect(100, 100, 10, 10)),
        };
        selection.UpdateHits(blocks);

        // additive: старый выбор сохраняется вместе с попаданием
        Assert.Equal(new[] { "old", "hit" }, selection.VisibleIds);

        Assert.True(selection.EndMarquee());
        Assert.Equal(new[] { "old", "hit" }, selection.Ids);
        Assert.Equal("hit", selection.CurrentId);
        Assert.False(selection.MarqueeActive);
    }

    [Fact]
    public void Marquee_Without_Ctrl_Replaces_Selection()
    {
        var selection = new Selection();
        selection.Set("old");
        selection.BeginMarquee(new Point(0, 0), additive: false);
        selection.UpdateMarquee(new Point(50, 50));
        selection.UpdateHits(new[] { ("old", new Rect(100, 100, 10, 10)), ("hit", new Rect(10, 10, 10, 10)) });
        selection.EndMarquee();

        Assert.Equal(new[] { "hit" }, selection.Ids);
    }

    [Fact]
    public void Empty_Click_Clears_Selection_Unless_Additive()
    {
        var selection = new Selection();
        selection.Set("a");
        selection.BeginMarquee(new Point(0, 0), additive: true);
        Assert.False(selection.EndMarquee());
        Assert.Equal(new[] { "a" }, selection.Ids);

        selection.BeginMarquee(new Point(0, 0), additive: false);
        Assert.False(selection.EndMarquee());
        Assert.Empty(selection.Ids);
        Assert.Null(selection.CurrentId);
    }

    [Fact]
    public void Intersects_Uses_Strict_Overlap()
    {
        Assert.True(Selection.Intersects(new Rect(0, 0, 10, 10), new Rect(5, 5, 10, 10)));
        Assert.False(Selection.Intersects(new Rect(0, 0, 10, 10), new Rect(10, 10, 10, 10)));
    }

    [AvaloniaFact]
    public void Canvas_Click_CtrlClick_And_Marquee_Work_By_Pointer()
    {
        var step = Step("#start", "s1");
        var kill = new QuestBlock
        {
            Id = "k1",
            Tag = "kill",
            Attrs = new Dictionary<string, string> { ["enemy"] = "Spider", ["count"] = "2" },
        };
        var quest = ProjectNode.Quest("MyQuest.xml", "Квест", "Wizard", new List<QuestBlock> { step, kill });

        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);

        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var blocks = view.RootBlocks.OfType<BlockBase>().ToList();
        var stepControl = blocks[0];
        var killControl = blocks[1];
        var stepPoint = CenterOf(stepControl, window);
        var killPoint = CenterOf(killControl, window);

        // клик по шагу
        window.MouseDown(stepPoint, MouseButton.Left);
        window.MouseUp(stepPoint, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { "s1" }, view.Selection.Ids);
        Assert.True(stepControl.Selected);
        Assert.False(killControl.Selected);

        // ctrl+клик по kill: additive
        window.MouseDown(killPoint, MouseButton.Left, RawInputModifiers.Control);
        window.MouseUp(killPoint, MouseButton.Left, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { "s1", "k1" }, view.Selection.Ids);
        Assert.True(stepControl.Selected);
        Assert.True(killControl.Selected);

        // ctrl+клик по kill повторно: снятие
        window.MouseDown(killPoint, MouseButton.Left, RawInputModifiers.Control);
        window.MouseUp(killPoint, MouseButton.Left, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { "s1" }, view.Selection.Ids);
        Assert.False(killControl.Selected);

        // клик по пустому месту (шапка): снятие выделения
        var emptyPoint = EmptyPointInCanvas(view, window);
        window.MouseDown(emptyPoint, MouseButton.Left);
        window.MouseUp(emptyPoint, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(view.Selection.Ids);
        Assert.False(stepControl.Selected);

        // рамка от пустого места (шапка) до низа блоков: выделяет пересечённые блоки
        var start = emptyPoint;
        var end = new Point(killPoint.X + 200, killPoint.Y + 20);
        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 20, start.Y + 20));
        Dispatcher.UIThread.RunJobs();
        window.MouseMove(end);
        Dispatcher.UIThread.RunJobs();
        window.MouseUp(end, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("s1", view.Selection.Ids);
        Assert.Contains("k1", view.Selection.Ids);
        Assert.True(stepControl.Selected);
        Assert.True(killControl.Selected);
    }

    private static Point CenterOf(Control control, Visual window)
    {
        var p = control.TranslatePoint(new Point(control.Bounds.Width / 2, 10), window);
        Assert.NotNull(p);
        return p!.Value;
    }

    private static Point EmptyPointInCanvas(CanvasView view, Visual window)
    {
        // Пустое место над блоками: внутри шапки квеста (hat), но не на блоке.
        var scroll = view.GetLogicalChildren().OfType<ScrollViewer>().Single();
        var canvas = (Border)scroll.Content!;
        var origin = canvas.TranslatePoint(new Point(4, 4), window);
        Assert.NotNull(origin);
        return origin!.Value;
    }

    private static QuestBlock Step(string id, string blockId) => new()
    {
        Id = blockId,
        Tag = "step",
        Attrs = new Dictionary<string, string> { ["id"] = id },
        Children = new List<QuestBlock>
        {
            new() { Id = blockId + "_desc", Tag = "desc", Text = "Текст шага" },
        },
    };

    private static QuestBlock B(string tag, QuestBlock[]? kids = null) => new()
    {
        Id = BlockId.New(),
        Tag = tag,
        Children = kids is null ? new List<QuestBlock>() : new List<QuestBlock>(kids),
    };
}
