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

public class HomeViewTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static EditorContext NewContext(out ProjectStore store)
    {
        store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-home-" + Guid.NewGuid().ToString("n") + ".json"));
        return new EditorContext(store, Registry);
    }

    private static List<string> AllTexts(Control control)
    {
        return Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(control)
            .OfType<TextBlock>()
            .Select(t => t.Text ?? "")
            .ToList();
    }

    [AvaloniaFact]
    public void Cards_Contain_Projects_With_Preview_And_Meta()
    {
        var context = NewContext(out _);
        var panel = new HomeView(context);

        Assert.Equal(2, panel.Cards.Count);
        var first = panel.Cards[0];
        Assert.Equal("Кампания Волшебника", first.Name);
        Assert.Contains("▾ Акт 1 — Знакомство", first.Preview);
        Assert.Contains("· Основной Квест", first.Preview);
        Assert.Equal(2, first.QuestCount);
        Assert.Equal(4, first.FolderCount);
        var second = panel.Cards[1];
        Assert.Equal("Ежедневки Теда", second.Name);
        Assert.Contains("▾ Ежедневные", second.Preview);
        Assert.Contains("· Ежедневный квест: Тренировка", second.Preview);
        Assert.Equal(1, second.QuestCount);
        Assert.Equal(1, second.FolderCount);

        var texts = AllTexts(panel);
        Assert.Contains("2 проекта", texts);
        var buttons = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panel)
            .OfType<Button>()
            .Select(b => b.Content?.ToString())
            .ToList();
        Assert.Contains("＋ Новый проект", buttons);
    }

    [AvaloniaFact]
    public void Query_NoResults_Shows_NothingFound()
    {
        var context = NewContext(out _);
        context.HomeQuery = "нет";
        var panel = new HomeView(context);

        Assert.Empty(panel.Cards);
        var texts = AllTexts(panel);
        Assert.Contains("Ничего не найдено по «нет»", texts);
        var buttons = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panel)
            .OfType<Button>()
            .Select(b => b.Content?.ToString())
            .ToList();
        Assert.Contains("＋ Новый проект", buttons);
    }

    [AvaloniaFact]
    public void DuplicateProject_Creates_Copied_Card()
    {
        var context = NewContext(out _);
        var panel = new HomeView(context);

        panel.DuplicateProject("Ежедневки Теда");

        Assert.Equal(3, context.Data.Projects.Count);
        Assert.Contains(panel.Cards, c => c.Name == "Ежедневки Теда (копия)");
        Assert.Equal("Проект продублирован", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void OpenProject_Sets_Pid_And_Qid()
    {
        var context = NewContext(out _);
        var panel = new HomeView(context);
        var project = context.Data.Projects[0];

        panel.OpenProject(project.Name);

        Assert.Equal(project.Id, context.Pid);
        Assert.Equal(ProjectTree.AllQuests(project.Tree).First().Quest.Id, context.Qid);
    }
}
