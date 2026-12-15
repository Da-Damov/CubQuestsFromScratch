using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using CubQuestsFromScratch.UI.Controls;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class CanvasDragTests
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

    [AvaloniaFact]
    public void Pointer_Drag_Reorders_Steps_And_Shows_DropLine()
    {
        var s1 = Step("#start", "b_s1", Block("d1", "desc", "Первый"));
        var s2 = Step("#end", "b_s2", Block("d2", "desc", "Второй"));
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });

        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var root = view.RootBlocks.OfType<BlockContainer>().ToList();
        var first = root[0];
        var second = root[1];

        // Захват шага s2 за шапку (вне кнопки-стрелки)
        var start = LocalToWindow(second, 200, 18, window);
        var target = LocalToWindow(first, 200, 8, window);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X, start.Y - 6));
        window.MouseMove(target);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.Drag.IsActive);
        Assert.NotNull(view.Drag.Line);
        Assert.Equal(740, view.Drag.Line!.Value.Width, 3);
        Assert.Equal(0, view.Drag.Line.Value.Left, 3);

        window.MouseUp(target, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { "b_s2", "b_s1" }, quest.Steps.Select(s => s.Id));
        Assert.Equal(new[] { "b_s2" }, view.Selection.Ids);
        Assert.False(view.Drag.IsActive);
        Assert.Null(view.Drag.Line);

        // Инкрементальный рендер сохранил порядок контролов после перестановки.
        var after = view.RootBlocks.OfType<BlockBase>().ToList();
        Assert.Same(second, after[0]);
        Assert.Same(first, after[1]);
    }

    [AvaloniaFact]
    public void Pointer_Drag_Into_Mouth_Highlights_And_Moves_Child()
    {
        var d1 = Block("d1", "desc", "Текст");
        var s1 = Step("#start", "b_s1", d1);
        var s2 = Step("#end", "b_s2");
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });

        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var steps = view.RootBlocks.OfType<BlockContainer>().ToList();
        var second = steps[1];
        var descControl = steps[0].Body.Children.OfType<BlockBase>().Single();

        var start = LocalToWindow(descControl, 150, 15, window);
        var mouth = LocalToWindow(second.Body, second.Body.Bounds.Width / 2, second.Body.Bounds.Height / 2, window);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 6, start.Y + 6));
        window.MouseMove(mouth);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.Drag.IsActive);
        Assert.Equal("b_s2", view.Drag.DropInsideUid);
        Assert.Null(view.Drag.Line);
        Assert.True(second.DropInside);

        window.MouseUp(mouth, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { "d1" }, s2.Children.Select(c => c.Id));
        Assert.Empty(s1.Children);
        Assert.False(second.DropInside);
        Assert.Equal(new[] { "d1" }, view.Selection.Ids);
    }

    [AvaloniaFact]
    public void Pointer_Multi_Drag_Moves_Selected_Blocks()
    {
        var a = Block("a", "desc", "A");
        var b = Block("b", "desc", "B");
        var s1 = Step("#start", "b_s1", a, b);
        var s2 = Step("#end", "b_s2");
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });

        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var steps = view.RootBlocks.OfType<BlockContainer>().ToList();
        var body1 = steps[0].Body;
        var children = body1.Children.OfType<BlockBase>().ToList();
        var ctrlA = children[0];
        var ctrlB = children[1];

        // Выделяем оба блока (клик + ctrl+клик)
        var pA = LocalToWindow(ctrlA, 100, 12, window);
        var pB = LocalToWindow(ctrlB, 100, 12, window);
        window.MouseDown(pA, MouseButton.Left);
        window.MouseUp(pA, MouseButton.Left);
        window.MouseDown(pB, MouseButton.Left, RawInputModifiers.Control);
        window.MouseUp(pB, MouseButton.Left, RawInputModifiers.Control);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { "a", "b" }, view.Selection.Ids);

        var second = steps[1];
        var mouth = LocalToWindow(second.Body, second.Body.Bounds.Width / 2, second.Body.Bounds.Height / 2, window);
        var start = LocalToWindow(ctrlB, 100, 12, window);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 8, start.Y + 8));
        window.MouseMove(mouth);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.Drag.IsActive);
        Assert.Equal(DragSourceKind.Multi, view.Drag.Context!.Kind);
        Assert.Equal(0.35, ctrlA.Opacity, 3);
        Assert.Equal(0.35, ctrlB.Opacity, 3);

        window.MouseUp(mouth, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { "a", "b" }, s2.Children.Select(c => c.Id));
        Assert.Empty(s1.Children);
        Assert.Equal(new[] { "a", "b" }, view.Selection.Ids);
        Assert.Equal(1, ctrlA.Opacity);
    }
}
