using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class PalettePanelTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static EditorContext NewContext(out ProjectStore store)
    {
        store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-pal-" + Guid.NewGuid().ToString("n") + ".json"));
        var context = new EditorContext(store, Registry);
        return context;
    }

    [AvaloniaFact]
    public void Entries_Cover_Registry_With_Sys_And_Templates()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);
        var entries = panel.Entries;

        Assert.Equal("Свой шаг", entries[0].Ru);
        Assert.Equal("Шаг #end", entries[1].Ru);
        Assert.True(entries[1].IsSystem);
        Assert.Equal("#end", entries[1].SystemStepId);
        Assert.Equal("Шаг #end_dark_side", entries[2].Ru);
        Assert.Contains(entries, e => e.Ru == "Кнопка");
        Assert.Contains(entries, e => e.Ru == "Авто-опция");
        Assert.Contains(entries, e => e.PresetKind == PalettePresetKind.Template && e.Tag == "killstep");

        foreach (var tag in Registry.Tags.Keys)
        {
            Assert.Contains(entries, e => e.Tag == tag);
        }

        Assert.Equal(PalettePanel.Categories.Count + 1, panel.CategoryChips.Count);
    }

    [AvaloniaFact]
    public void Search_And_Category_Filter_Cards()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);

        panel.Query = "авто-опц";
        Assert.Single(panel.Cards);
        Assert.Contains(panel.Cards, b => ((PaletteEntry)b.Tag!).Ru == "Авто-опция");

        panel.Query = "";
        panel.Category = "cond";
        Assert.All(panel.Cards, b => Assert.Equal("cond", ((PaletteEntry)b.Tag!).Definition?.Category));
        Assert.NotEmpty(panel.Cards);

        panel.Query = "нет такого";
        Assert.Empty(panel.Cards);
        Assert.True(panel.Cards.Count == 0);
        Assert.Equal("Нет блоков по запросу", panel.Texts().Single(t => t == "Нет блоков по запросу"));
    }

    [AvaloniaFact]
    public void Context_Hints_Match_Html()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);
        var quest = context.ActiveQuest!;

        Assert.StartsWith("Выбери блок на холсте", panel.ContextHintText);

        context.Selection.SelectQuest();
        Assert.Equal("Контекст: квест — новые шаги встанут перед #end.", panel.ContextHintText);

        var block = quest.Steps[0].Children.First(c => c.Tag == "option");
        context.Selection.Set(block.Id);
        Assert.StartsWith("Контекст: Опция «", panel.ContextHintText);

        context.Selection.SetMany(quest.Steps.Take(2).Select(s => s.Id));
        Assert.Equal("Выбрано 2 блоков — перетащи любой из них, чтобы перенести все.", panel.ContextHintText);
    }

    [AvaloniaFact]
    public void ResolveTarget_Step_After_Selected_Step_And_Before_End()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);
        var quest = context.ActiveQuest!;

        var target = panel.ResolveTarget("step")!;
        Assert.Same(quest.Steps, target.Arr);
        Assert.Equal(quest.Steps.FindIndex(s => s.Attrs.GetValueOrDefault("id") == "#end"), target.Idx);
        Assert.Null(target.ParentUid);

        context.Selection.Set(quest.Steps[0].Id);
        target = panel.ResolveTarget("step")!;
        Assert.Equal(1, target.Idx);
    }

    [AvaloniaFact]
    public void ResolveTarget_Nested_And_Sibling()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);
        var quest = context.ActiveQuest!;
        var option = quest.Steps[0].Children.First(c => c.Tag == "option" && c.Children.Count > 0);

        context.Selection.Set(option.Id);
        var target = panel.ResolveTarget("journal")!;
        Assert.Same(option.Children, target.Arr);
        Assert.Equal(option.Children.Count, target.Idx);
        Assert.Equal(option.Id, target.ParentUid);

        var journal = option.Children[0];
        context.Selection.Set(journal.Id);
        target = panel.ResolveTarget("journal")!;
        Assert.Same(option.Children, target.Arr);
        Assert.Equal(1, target.Idx);
        Assert.Equal(option.Id, target.ParentUid);

        Assert.Null(panel.ResolveTarget("fade"));
    }

    [AvaloniaFact]
    public void System_Step_Click_Inserts_Into_Root_And_Rejects_Duplicate()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);
        var project = context.ActiveProject!;
        var fresh = ProjectNode.Quest("Fresh.xml", "Новый", "Wizard", new[]
        {
            new QuestBlock { Id = "s1", Tag = "step", Attrs = new Dictionary<string, string> { ["id"] = "#start" } },
        });
        project.Tree.Clear();
        project.Tree.Add(fresh);
        context.Qid = fresh.Id;
        context.Refresh();
        var quest = fresh;
        var before = quest.Steps.Count;

        var sysIndex = panel.Entries.ToList().FindIndex(e => e.SystemStepId == "#end_dark_side");
        Assert.True(panel.Insert(sysIndex));
        Assert.Equal(before + 1, quest.Steps.Count);
        Assert.Equal("#end_dark_side", quest.Steps[^1].Attrs["id"]);
        Assert.Equal("Добавлено: Шаг #end_dark_side", context.LastToast?.Message);
        Assert.Equal("ins", context.RightTab);

        Assert.False(panel.Insert(sysIndex));
        Assert.Equal("Шаг #end_dark_side уже есть в квесте", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void Template_Insert_Builds_Preset_And_Selects_Node()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);
        var quest = context.ActiveQuest!;
        context.Selection.Clear();

        var index = panel.Entries.ToList().FindIndex(e => e.Tag == "killstep");
        Assert.True(panel.Insert(index));

        var inserted = quest.Steps.Single(s => s.Attrs.GetValueOrDefault("id") == "new_killstep");
        Assert.Equal("step", inserted.Tag);
        Assert.Equal("new_killstep", inserted.Attrs["id"]);
        Assert.Equal(new[] { "intro", "desc", "finish", "kill", "rewards", "option" },
            inserted.Children.Select(c => c.Tag));
        Assert.Equal("Задание…", inserted.Children[0].Text);
        Assert.Equal("Spider", inserted.Children[3].Attrs["enemy"]);
        Assert.Equal("2", inserted.Children[3].Attrs["count"]);
        Assert.Equal("50", inserted.Children[4].Children[0].Attrs["exp"]);
        Assert.Equal("#end", inserted.Children[5].Attrs["to"]);
        Assert.Equal(inserted.Id, context.Selection.CurrentId);
        Assert.Equal("Добавлено: Шаблон: убийство", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void Insert_Without_Target_Shows_Html_Message()
    {
        var context = NewContext(out _);
        var panel = new PalettePanel(context);
        context.Selection.Clear();
        var index = panel.Entries.ToList().FindIndex(e => e.Tag == "desc");

        Assert.False(panel.Insert(index));
        Assert.Equal("Сначала выбери контейнер (шаг, опцию, info…) на холсте", context.LastToast?.Message);
    }

    private static string Attr(QuestBlock b, string key) => b.Attrs.GetValueOrDefault(key, "");
}

internal static class PaletteTestExtensions
{
    public static IEnumerable<string> Texts(this Control control) =>
        Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(control)
            .OfType<TextBlock>()
            .Select(t => t.Text ?? "");
}
