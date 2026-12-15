using System.Collections.Generic;
using System.Linq;
using Avalonia;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class DragEngineTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static QuestBlock Block(string id, string tag, params QuestBlock[] kids) => new()
    {
        Id = id,
        Tag = tag,
        Children = kids.ToList(),
    };

    private static QuestBlock Step(string id, params QuestBlock[] kids) => Block(id, "step", kids);

    private static BlockLayout L(
        string id,
        string? parent,
        string tag,
        double top,
        double height,
        double left = 0,
        double width = 740,
        bool container = false,
        Rect? body = null) =>
        new(id, parent, tag, container, new Rect(left, top, width, height), body);

    [Fact]
    public void Step_Drop_Between_Steps_Uses_Full_Canvas_Line()
    {
        var s1 = Step("s1");
        var s2 = Step("s2");
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });
        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            CanvasHeight = 600,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 100, container: true),
                L("s2", null, "step", 110, 100, container: true),
            },
        };

        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "s2" });
        engine.Update(layout, 100, 49);

        Assert.NotNull(engine.Plan);
        Assert.Null(engine.Plan!.Value.ParentUid);
        Assert.Equal(0, engine.Plan.Value.Idx);
        Assert.Same(quest.Steps, engine.Plan.Value.Arr);
        Assert.NotNull(engine.Line);
        Assert.Equal(0, engine.Line!.Value.Left);
        Assert.Equal(740, engine.Line.Value.Width);
        Assert.Equal(-4, engine.Line.Value.Y);

        var outcome = engine.Drop();
        Assert.True(outcome.Moved);
        Assert.Equal(new[] { "s2", "s1" }, quest.Steps.Select(s => s.Id));
        Assert.Equal(new[] { "s2" }, outcome.SelectedIds);
    }

    [Fact]
    public void Step_Drop_On_Same_Position_Is_NoOp()
    {
        var s1 = Step("s1");
        var s2 = Step("s2");
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { s1, s2 });
        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 100, container: true),
                L("s2", null, "step", 110, 100, container: true),
            },
        };

        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "s1" });
        engine.Update(layout, 100, 60); // после s1 (idx = 1 == idx+1)
        Assert.Equal(1, engine.Plan!.Value.Idx);

        var outcome = engine.Drop();
        Assert.False(outcome.Moved);
        Assert.Equal(new[] { "s1", "s2" }, quest.Steps.Select(s => s.Id));
    }

    [Fact]
    public void Hysteresis_Keeps_Side_Within_5px_Of_Boundary()
    {
        var a = Block("a", "desc");
        var b = Block("b", "desc");
        var c = Block("c", "desc");
        var step = Step("s1", a, b, c);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step });
        var engine = new DragEngine(() => quest, Registry);
        // граница a = 100 + 40/2 = 120
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 300, container: true, body: new Rect(14, 36, 700, 250)),
                L("a", "s1", "desc", 100, 40, 14, 700),
                L("b", "s1", "desc", 150, 40, 14, 700),
                L("c", "s1", "desc", 200, 40, 14, 700),
            },
        };

        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "c" });

        engine.Update(layout, 100, 121);
        Assert.True(engine.Plan!.Value.Idx == 1);
        Assert.Equal(147, engine.Line!.Value.Y);

        // 119 в пределах 5px от границы 120 -> держим after=true (idx=1)
        engine.Update(layout, 100, 119);
        Assert.Equal(1, engine.Plan!.Value.Idx);

        // 114 — уже дальше 5px -> after=false (idx=0)
        engine.Update(layout, 100, 114);
        Assert.Equal(0, engine.Plan!.Value.Idx);
    }

    [Fact]
    public void Body_Zone_Appends_Into_Container_And_Checks_Allowed()
    {
        var inside = Block("inside", "desc");
        var movedDesc = Block("moved", "desc");
        var step1 = Step("s1", inside, movedDesc);
        var step2 = Step("s2");
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step1, step2 });
        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 100, container: true, body: new Rect(14, 36, 700, 40)),
                L("inside", "s1", "desc", 40, 30, 14, 700),
                L("moved", "s1", "desc", 70, 30, 14, 700),
                L("s2", null, "step", 110, 100, container: true, body: new Rect(14, 146, 700, 40)),
            },
        };

        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "moved" });
        engine.Update(layout, 100, 160);

        Assert.Equal("s2", engine.Plan!.Value.ParentUid);
        Assert.Equal(0, engine.Plan.Value.Idx);
        Assert.Null(engine.Line);
        Assert.Equal("s2", engine.DropInsideUid);

        var outcome = engine.Drop();
        Assert.True(outcome.Moved);
        Assert.Equal(new[] { "moved" }, step2.Children.Select(x => x.Id));
        Assert.Equal(new[] { "inside" }, step1.Children.Select(x => x.Id));
    }

    [Fact]
    public void Drop_Rejects_Disallowed_Tag_And_TopLevel_NonStep()
    {
        var child = Block("child", "desc");
        var step = Step("s1", child);
        var kill = Block("kill", "kill");
        var desc = Block("desc", "desc");
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step, kill, desc });
        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 100, container: true, body: new Rect(14, 36, 700, 40)),
                L("kill", null, "kill", 110, 40),
                L("desc", null, "desc", 160, 40),
            },
        };

        // kill внутрь step запрещён (нет в allowed шага)
        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "kill" });
        engine.Update(layout, 100, 50);
        Assert.Equal("s1", engine.Plan!.Value.ParentUid);
        var rejected = engine.Drop();
        Assert.False(rejected.Moved);
        Assert.Equal("Нельзя вложить <kill> сюда", engine.LastMessage);
        Assert.Contains(kill, quest.Steps);

        // desc на верхний уровень квеста нельзя (не шаг)
        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "desc" });
        engine.Update(layout, 100, 20);
        Assert.Null(engine.Plan!.Value.ParentUid);
        var rejectedTop = engine.Drop();
        Assert.False(rejectedTop.Moved);
        Assert.Equal("Нельзя вложить <desc> сюда", engine.LastMessage);
        Assert.Contains(desc, quest.Steps);
    }

    [Fact]
    public void Drop_Rejects_Container_Into_Itself()
    {
        var kill = Block("k1", "kill");
        var option = Block("o1", "option", kill);
        var step = Step("s1", option);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step });
        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 200, container: true, body: new Rect(14, 36, 700, 140)),
                L("o1", "s1", "option", 40, 120, 14, 700, container: true, body: new Rect(28, 76, 680, 60)),
                L("k1", "o1", "kill", 80, 30, 28, 680),
            },
        };

        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "o1" });
        engine.Update(layout, 500, 110);
        Assert.Equal("o1", engine.Plan!.Value.ParentUid);
        var outcome = engine.Drop();
        Assert.False(outcome.Moved);
        Assert.Equal("Нельзя вложить блок в самого себя", engine.LastMessage);
        Assert.Contains(option, step.Children);
    }

    [Fact]
    public void Multi_Drag_Moves_TopSelected_Blocks_In_Order()
    {
        var a = Block("a", "desc");
        var b = Block("b", "desc");
        var target = Block("c", "desc");
        var step1 = Step("s1", a, b);
        var step2 = Step("s2", target);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step1, step2 });
        var selection = new Selection();
        selection.SetMany(new[] { "a", "b" });
        var top = selection.TopSelected(quest.Steps);
        Assert.Equal(new[] { "a", "b" }, top);

        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 100, container: true, body: new Rect(14, 36, 700, 40)),
                L("s2", null, "step", 110, 100, container: true, body: new Rect(14, 146, 700, 40)),
                L("c", "s2", "desc", 150, 30, 14, 700),
            },
        };

        engine.Start(new DragContext { Kind = DragSourceKind.Multi, Uids = top });
        engine.Update(layout, 100, 180);

        Assert.Equal("s2", engine.Plan!.Value.ParentUid);
        Assert.Equal(1, engine.Plan.Value.Idx);
        var outcome = engine.Drop();
        Assert.True(outcome.Moved);
        Assert.Equal(new[] { "c", "a", "b" }, step2.Children.Select(x => x.Id));
        Assert.Empty(step1.Children);
        Assert.Equal(new[] { "a", "b" }, outcome.SelectedIds);
        Assert.Equal("Перемещено блоков: 2", outcome.Message);
    }

    [Fact]
    public void Soft_Block_Kids_Is_Body_Zone()
    {
        var r1 = Block("r1", "replace");
        var text = Block("t1", "desc", r1);
        var r2 = Block("r2", "replace");
        var step = Step("s1", text, r2);
        var quest = ProjectNode.Quest("Q.xml", "Квест", "Wizard", new[] { step });
        var engine = new DragEngine(() => quest, Registry);
        var layout = new CanvasLayout
        {
            CanvasWidth = 740,
            Blocks = new[]
            {
                L("s1", null, "step", 0, 220, container: true, body: new Rect(14, 36, 700, 170)),
                L("t1", "s1", "desc", 40, 120, 14, 700, container: false, body: new Rect(28, 90, 680, 60)),
                L("r1", "t1", "replace", 92, 24, 28, 680),
                L("r2", "s1", "replace", 180, 30, 14, 700),
            },
        };

        engine.Start(new DragContext { Kind = DragSourceKind.Block, Uid = "r2" });
        engine.Update(layout, 500, 130);
        Assert.Equal("t1", engine.Plan!.Value.ParentUid);
        Assert.Equal(1, engine.Plan.Value.Idx);
        Assert.Equal("t1", engine.DropInsideUid);

        var outcome = engine.Drop();
        Assert.True(outcome.Moved);
        Assert.Equal(new[] { "r1", "r2" }, text.Children.Select(x => x.Id));
    }

    [Fact]
    public void AutoScroll_Respects_Margins_And_Caps()
    {
        Assert.Equal(0, DragEngine.ScrollDelta(250, 0, 500));
        Assert.Equal(-(56 - 50) * 0.3, DragEngine.ScrollDelta(50, 0, 500), 6);
        Assert.Equal(-16, DragEngine.ScrollDelta(0, 0, 500), 6);
        Assert.Equal((470 - (500 - 56)) * 0.3, DragEngine.ScrollDelta(470, 0, 500), 6);
        Assert.Equal(16, DragEngine.ScrollDelta(600, 0, 500), 6);
    }
}
