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

public class XmlProblemsPanelTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static EditorContext NewContext(out ProjectStore store)
    {
        store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-xml-" + Guid.NewGuid().ToString("n") + ".json"));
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
    public void XmlPanel_EmptyState()
    {
        var context = NewContext(out _);
        context.Qid = "";
        var panel = new XmlPanel(context);

        var texts = AllTexts(panel);
        Assert.Contains("Открой квест — здесь появится его XML в реальном времени.", texts);
        Assert.Null(panel.XmlText);
    }

    [AvaloniaFact]
    public void XmlPanel_Shows_Quest_Xml_And_Actions()
    {
        var context = NewContext(out _);
        var panel = new XmlPanel(context);
        var quest = context.ActiveQuest!;

        Assert.NotNull(panel.XmlText);
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>", panel.XmlText);
        Assert.Contains("<quest ", panel.XmlText);

        var buttons = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panel)
            .OfType<Button>()
            .Select(b => b.Content?.ToString())
            .ToList();
        Assert.Contains("⧉ Копировать", buttons);
        Assert.Contains("⇩ Скачать .xml", buttons);

        panel.Copy();
        Assert.Equal("XML скопирован", context.LastToast?.Message);

        panel.Download();
        Assert.Equal(quest.File + " скачан", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void ProblemsPanel_Lists_Issues()
    {
        var context = NewContext(out _);
        var panel = new ProblemsPanel(context);
        var project = context.ActiveProject!;
        var issues = context.Validator.Validate(project);

        Assert.NotEmpty(issues);
        var texts = AllTexts(panel);
        foreach (var issue in issues)
        {
            Assert.Contains(issue.Message, texts);
            Assert.Contains(issue.File, texts);
        }
    }

    [AvaloniaFact]
    public void ProblemsPanel_GoToIssue_Sets_Quest_And_Selection()
    {
        var context = NewContext(out _);
        var panel = new ProblemsPanel(context);
        var project = context.ActiveProject!;
        var issues = context.Validator.Validate(project);
        var issue = issues[0];

        panel.GoToIssue(issue);

        Assert.Equal(issue.QuestId, context.Qid);
        if (issue.BlockId is { Length: > 0 } blockId)
        {
            Assert.Contains(blockId, context.Selection.Ids);
        }
        else
        {
            Assert.True(context.Selection.IsQuestSelected);
        }
    }
}
