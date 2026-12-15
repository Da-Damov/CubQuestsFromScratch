using System.Collections.Generic;
using System.Linq;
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

public class CollapseTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static QuestBlock Step(string id, string blockId, params QuestBlock[] kids) => new()
    {
        Id = blockId,
        Tag = "step",
        Attrs = new Dictionary<string, string> { ["id"] = id },
        Children = kids.ToList(),
    };

    private static QuestBlock Block(string id, string tag, string text = "", params QuestBlock[] kids) => new()
    {
        Id = id,
        Tag = tag,
        Text = text,
        Children = kids.ToList(),
    };

    private static Point LocalToWindow(Control control, double x, double y, Visual window)
    {
        var point = control.TranslatePoint(new Point(x, y), window);
        Assert.NotNull(point);
        return point!.Value;
    }

    [AvaloniaFact]
    public void Chevron_Click_Collapses_And_Expands_Container()
    {
        var step = Step("#start", "b_s1", Block("d1", "desc", "Текст"), Block("o1", "option"));
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step });
        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var container = view.RootBlocks.OfType<BlockContainer>().Single();
        Assert.False(container.IsCollapsed);
        Assert.True(container.Body.IsEffectivelyVisible);

        // Шеврон — первая кнопка в шапке контейнера (18x18)
        var chevron = container.GetVisualDescendants().OfType<Button>().First(b => b.Width == 18 && b.Height == 18);
        var glyph = (TextBlock)chevron.Content!;
        var downGlyph = glyph.Text;
        var point = LocalToWindow(chevron, 9, 9, window);

        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.True(container.IsCollapsed);
        Assert.False(container.Body.IsEffectivelyVisible);
        Assert.NotEqual(downGlyph, glyph.Text);

        // Повторный клик разворачивает обратно
        point = LocalToWindow(chevron, 9, 9, window);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.False(container.IsCollapsed);
        Assert.True(container.Body.IsEffectivelyVisible);
        Assert.Equal(downGlyph, glyph.Text);
    }

    [AvaloniaFact]
    public void Pointer_Move_Out_Of_Container_Obeys_Allowed()
    {
        var reward = Block("rw", "reward");
        var rewards = Block("rws", "rewards", "", reward);
        var option = Block("op", "option");
        var row = Block("row", "row");
        var step = Step("#start", "b_s1", rewards, option, row);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step });

        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var stepControl = view.RootBlocks.OfType<BlockContainer>().Single();
        var rewardsControl = stepControl.Body.Children.OfType<BlockContainer>().Single(c => c.TagName == "rewards");
        var optionControl = stepControl.Body.Children.OfType<BlockContainer>().Single(c => c.TagName == "option");
        var rewardControl = rewardsControl.Body.Children.OfType<BlockBase>().Single();

        // reward разрешён внутри option (allowed реестра) — перенос наружу из rewards
        var start = LocalToWindow(rewardControl, 80, 12, window);
        var optionMouth = LocalToWindow(
            optionControl.Body,
            optionControl.Body.Bounds.Width / 2,
            optionControl.Body.Bounds.Height / 2,
            window);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 6, start.Y + 6));
        window.MouseMove(optionMouth);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.Drag.IsActive);
        Assert.Equal("op", view.Drag.DropInsideUid);
        Assert.True(optionControl.DropInside);

        window.MouseUp(optionMouth, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(new[] { "rw" }, option.Children.Select(c => c.Id));
        Assert.Empty(rewards.Children);
        Assert.Equal(new[] { "rw" }, view.Selection.Ids);

        // reward внутри row запрещён (row allow: item recipe label image)
        var optionAfter = stepControl.Body.Children.OfType<BlockContainer>().Single(c => c.TagName == "option");
        var rowAfter = stepControl.Body.Children.OfType<BlockContainer>().Single(c => c.TagName == "row");
        var rewardAfter = optionAfter.Body.Children.OfType<BlockBase>().Single();

        start = LocalToWindow(rewardAfter, 80, 12, window);
        var rowMouth = LocalToWindow(
            rowAfter.Body,
            rowAfter.Body.Bounds.Width / 2,
            rowAfter.Body.Bounds.Height / 2,
            window);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 6, start.Y + 6));
        window.MouseMove(rowMouth);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("row", view.Drag.DropInsideUid);
        window.MouseUp(rowMouth, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Нельзя вложить <reward> сюда", view.Drag.LastMessage);
        Assert.Equal(new[] { "rw" }, option.Children.Select(c => c.Id));
        Assert.Empty(row.Children);
    }

    [AvaloniaFact]
    public void Collapsed_Container_Does_Not_Accept_Inside_Drop()
    {
        var d1 = Block("d1", "desc", "Текст");
        var d2 = Block("d2", "desc", "Второй");
        var s1 = Step("#start", "b_s1", d1);
        var s2 = Step("#end", "b_s2", d2);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });

        var view = new CanvasView { Registry = Registry };
        view.SetQuest(quest);
        var window = new Window { Width = 900, Height = 900, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var steps = view.RootBlocks.OfType<BlockContainer>().ToList();
        var first = steps[0];
        var second = steps[1];

        // Сворачиваем второй шаг кликом по шеврону
        var chevron = second.GetVisualDescendants().OfType<Button>().First(b => b.Width == 18 && b.Height == 18);
        var chevPoint = LocalToWindow(chevron, 9, 9, window);
        window.MouseDown(chevPoint, MouseButton.Left);
        window.MouseUp(chevPoint, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(second.IsCollapsed);
        Assert.False(second.Body.IsEffectivelyVisible);

        // Тянем desc первого шага на свёрнутый второй: внутрь попасть нельзя
        var descControl = first.Body.Children.OfType<BlockBase>().Single();
        var start = LocalToWindow(descControl, 80, 12, window);
        var target = LocalToWindow(second, 200, 12, window);

        window.MouseDown(start, MouseButton.Left);
        window.MouseMove(new Point(start.X + 6, start.Y + 6));
        window.MouseMove(target);
        Dispatcher.UIThread.RunJobs();

        Assert.True(view.Drag.IsActive);
        Assert.Null(view.Drag.DropInsideUid);
        Assert.False(second.DropInside);

        window.MouseUp(target, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Нельзя вложить <desc> сюда", view.Drag.LastMessage);
        Assert.Equal(new[] { "d1" }, s1.Children.Select(c => c.Id));
        Assert.Equal(new[] { "d2" }, s2.Children.Select(c => c.Id));
    }
}
