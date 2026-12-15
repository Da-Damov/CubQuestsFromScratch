using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using CubQuestsFromScratch.UI.Controls;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class TouchDragTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static QuestBlock Step(string id, string blockId, params QuestBlock[] kids) => new()
    {
        Id = blockId,
        Tag = "step",
        Attrs = new Dictionary<string, string> { ["id"] = id },
        Children = kids.ToList(),
    };

    private static QuestBlock Block(string id, string tag, string text = "") => new()
    {
        Id = id,
        Tag = tag,
        Text = text,
    };

    private static Point LocalToWindow(Control control, double x, double y, Visual window)
    {
        var point = control.TranslatePoint(new Point(x, y), window);
        Assert.NotNull(point);
        return point!.Value;
    }

    private static BlockLayout L(
        string id,
        string? parent,
        string tag,
        double top,
        double height,
        bool container = false,
        Rect? body = null) =>
        new(id, parent, tag, container, new Rect(0, top, 740, height), body);

    [Fact]
    public void Touch_Constants_Match_Mobile_Html()
    {
        Assert.Equal(320, DragEngine.TouchLongPressMs);
        Assert.Equal(15, DragEngine.TouchVibroMs);
        Assert.Equal(10, DragEngine.TouchMoveCancel);
        Assert.Equal(350, DragEngine.TouchSuppressClickMs);
        Assert.Equal(-14, DragEngine.TouchScrollDelta(0, 0, 500), 6);
        Assert.Equal(14, DragEngine.TouchScrollDelta(600, 0, 500), 6);
    }

    [AvaloniaFact]
    public async Task LongPress_Activates_Vibro_Ghost_Then_Drops_With_Mobile_Rules()
    {
        var a = Block("a", "desc", "A");
        var b = Block("b", "desc", "B");
        var step = Step("#start", "b_s1", a, b);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step });
        var engine = new DragEngine(() => quest, Registry);
        var activated = 0;
        var vibro = 0;
        engine.TouchActivated += () => activated++;
        engine.Vibrate = ms => vibro = ms;

        // Карточка s1 с телом: a сверху, b ниже.
        var layout = new CanvasLayout
        {
            Blocks = new[]
            {
                L("b_s1", null, "step", 0, 200, container: true, body: new Rect(14, 36, 700, 150)),
                L("a", "b_s1", "desc", 50, 30),
                L("b", "b_s1", "desc", 90, 30),
            },
        };

        Assert.True(engine.BeginTouch("b", new Point(100, 100)));
        Assert.True(engine.IsTouchPending);
        Assert.False(engine.IsTouchActive);

        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();

        Assert.True(engine.IsTouchActive);
        Assert.Equal(1, activated);
        Assert.Equal(15, vibro);

        // План: бросить b выше a (граница a = 65; y=55 -> before)
        engine.Update(layout, 100, 55);
        Assert.Same(step.Children, engine.Plan!.Value.Arr);
        Assert.Equal(0, engine.Plan.Value.Idx);

        var outcome = engine.DropTouch();
        Assert.True(outcome.Moved);
        Assert.Equal(new[] { "b", "a" }, step.Children.Select(x => x.Id));
        Assert.Equal("Перемещено", outcome.Message);
        Assert.True(engine.SuppressClick);
        Assert.False(engine.IsTouchActive);
    }

    [AvaloniaFact]
    public async Task Touch_Move_Before_LongPress_Cancels_Pending()
    {
        var a = Block("a", "desc", "A");
        var step = Step("#start", "b_s1", a);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step });
        var engine = new DragEngine(() => quest, Registry);
        var activated = 0;
        engine.TouchActivated += () => activated++;

        Assert.True(engine.BeginTouch("b_s1", new Point(100, 100)));
        Assert.Equal(TouchMoveState.Cancelled, engine.MoveTouch(new Point(111, 100)));
        Assert.False(engine.IsTouchPending);

        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();

        Assert.False(engine.IsTouchActive);
        Assert.Equal(0, activated);
    }

    [AvaloniaFact]
    public async Task Touch_Drop_NonStep_TopLevel_Uses_Mobile_Message()
    {
        var desc = Block("d1", "desc", "Текст");
        var step = Step("#start", "b_s1", desc);
        var kill = Block("k1", "kill");
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step, kill });
        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            Blocks = new[]
            {
                L("b_s1", null, "step", 0, 120, container: true, body: new Rect(14, 36, 700, 60)),
                L("d1", "b_s1", "desc", 50, 30),
                L("k1", null, "kill", 140, 40),
            },
        };

        Assert.True(engine.BeginTouch("d1", new Point(100, 60)));
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();
        Assert.True(engine.IsTouchActive);

        // Бросаем desc на верхнеуровневый kill -> parentUid=null
        engine.Update(layout, 100, 160);
        Assert.Null(engine.Plan!.Value.ParentUid);
        var outcome = engine.DropTouch();
        Assert.False(outcome.Moved);
        Assert.Equal("Этот блок — только внутрь контейнера", engine.LastMessage);
        Assert.Equal(new[] { "d1" }, step.Children.Select(x => x.Id));
    }

    [AvaloniaFact]
    public async Task Canvas_Touch_LongPress_Drag_Shows_Ghost_And_Reorders_Steps()
    {
        var s1 = Step("#start", "b_s1", Block("d1", "desc", "Первый"));
        var s2 = Step("#end", "b_s2", Block("d2", "desc", "Второй"));
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });

        var view = new CanvasView { Registry = Registry };
        var vibro = 0;
        view.Drag.Vibrate = ms => vibro = ms;
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var steps = view.RootBlocks.OfType<BlockContainer>().ToList();
        var first = steps[0];
        var second = steps[1];

        var start = LocalToWindow(second, 200, 18, window);
        var target = LocalToWindow(first, 200, 8, window);

        var pointer = window.TouchBegin(start);
        await Task.Delay(400);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.Drag.IsTouchActive);
        Assert.Equal(15, vibro);
        Assert.NotNull(view.TouchGhost);
        Assert.Equal(0.35, second.Opacity, 3);
        var ghostStartTop = Canvas.GetTop(view.TouchGhost!);

        window.TouchMove(pointer, target);
        Dispatcher.UIThread.RunJobs();

        Assert.NotEqual(ghostStartTop, Canvas.GetTop(view.TouchGhost!));
        Assert.NotNull(view.Drag.Line);

        window.TouchEnd(pointer, target);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { "b_s2", "b_s1" }, quest.Steps.Select(s => s.Id));
        Assert.Null(view.TouchGhost);
        Assert.Equal(1, second.Opacity);
        Assert.Equal(new[] { "b_s2" }, view.Selection.Ids);
    }

    [AvaloniaFact]
    public void Canvas_Touch_Tap_Selects_Block_And_Empty_Clears()
    {
        var s1 = Step("#start", "b_s1", Block("d1", "desc", "Первый"));
        var s2 = Step("#end", "b_s2", Block("d2", "desc", "Второй"));
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });

        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var steps = view.RootBlocks.OfType<BlockContainer>().ToList();
        var point = LocalToWindow(steps[1], 200, 18, window);

        var pointer = window.TouchBegin(point);
        window.TouchEnd(pointer, point);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { "b_s2" }, view.Selection.Ids);

        // Тап по пустому месту (шапка) снимает выделение
        var scroll = view.GetVisualDescendants().OfType<ScrollViewer>().Single();
        var canvas = (Border)scroll.Content!;
        var empty = canvas.TranslatePoint(new Point(4, 4), window);
        Assert.NotNull(empty);
        var tap = window.TouchBegin(empty!.Value);
        window.TouchEnd(tap, empty.Value);
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(view.Selection.Ids);
    }
}
