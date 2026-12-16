using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class ExportFlowTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static (ExportFlow Flow, EditorContext Context) NewFlow()
    {
        var store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-ef-" + Guid.NewGuid().ToString("n") + ".json"));
        var context = new EditorContext(store, Registry);
        return (new ExportFlow(context), context);
    }

    private static List<TextBlock> TextBlocksOf(Visual v) =>
        v.GetLogicalDescendants().OfType<TextBlock>().ToList();

    private static List<Button> ButtonsOf(Visual v) =>
        v.GetLogicalDescendants().OfType<Button>().ToList();

    private static List<string> ButtonTexts(Visual v) =>
        ButtonsOf(v).Select(b => b.Content?.ToString() ?? "").ToList();

    [AvaloniaFact]
    public void Show_Opens_Export_Modal_With_Html_Strings()
    {
        var (flow, context) = NewFlow();
        context.Qid = "";
        flow.Show();

        var dialog = ((DialogService)context.Dialogs!).CurrentDialog;
        Assert.NotNull(dialog);

        var texts = TextBlocksOf(dialog).Select(t => t.Text ?? "").ToList();
        Assert.Contains("⇩ Экспорт проекта «Кампания Волшебника»", texts);
        var paragraph = texts.First(t => t.StartsWith("ZIP повторяет"));
        Assert.Contains("Документы/Cube Story/Quests", paragraph);
        Assert.Contains("Android/data/com.mindblocks.blocks/files/Quests", paragraph);
        Assert.Contains("ZIP повторяет дерево папок 1:1.", paragraph);

        // Предпросписок: имя проекта + «/», затем строки путей с отступом «  ».
        var preview = texts.First(t => t.StartsWith("Кампания Волшебника/"));
        var files = ZipExport.ProjectFiles(context.ActiveProject!, new QuestXmlWriter(Registry));
        Assert.Contains("  " + files[0].Path, preview);

        var summary = texts.First(t => t.EndsWith("папок"));
        var xmlCount = files.Count(f => !f.Path.EndsWith("/"));
        var folderCount = files.Count - xmlCount;
        Assert.Equal($"{xmlCount} XML · {folderCount} папок", summary);

        var buttons = ButtonTexts(dialog);
        Assert.Contains("⇩ XML текущего квеста", buttons);
        Assert.Contains("⇩ Скачать ZIP проекта", buttons);
        // Без выбранного квеста XML-кнопка отключена (desktop: data-act="export-xml" disabled).
        var xmlButton = ButtonsOf(dialog).First(b => b.Content?.ToString() == "⇩ XML текущего квеста");
        Assert.False(xmlButton.IsEnabled);
    }

    [AvaloniaFact]
    public async Task ExportZip_Saves_Zip_And_Toasts()
    {
        var (flow, context) = NewFlow();
        var captured = new List<(string Name, string Mime, byte[] Data)>();
        flow.SaveAsync = (name, mime, data) =>
        {
            captured.Add((name, mime, data));
            return Task.FromResult(true);
        };

        await flow.ExportZipAsync();

        Assert.Single(captured);
        Assert.Equal("Кампания Волшебника.zip", captured[0].Name);
        Assert.Equal("application/zip", captured[0].Mime);
        using var archive = new ZipArchive(new MemoryStream(captured[0].Data), ZipArchiveMode.Read);
        Assert.True(archive.Entries.Count > 0);
        Assert.Equal("ZIP скачан — распакуй в папку Quests", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public async Task ExportZip_EmptyProject_Toasts_Empty()
    {
        var store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-ef-empty-" + Guid.NewGuid().ToString("n") + ".json"));
        store.Data.Projects.Add(new Project { Id = "p-empty", Name = "Пуст", Tree = new List<ProjectNode>() });
        var context = new EditorContext(store, Registry);
        context.Pid = "p-empty";
        var flow = new ExportFlow(context);
        var called = false;
        flow.SaveAsync = (name, mime, data) => { called = true; return Task.FromResult(true); };

        await flow.ExportZipAsync();

        Assert.False(called);
        Assert.Equal("Проект пуст — нечего экспортировать", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public async Task ExportCurrentQuestXml_Saves_Quest_Xml_And_Toasts()
    {
        var (flow, context) = NewFlow();
        var quest = ProjectTree.AllQuests(context.ActiveProject!.Tree).First().Quest;
        context.Qid = quest.Id;
        var captured = new List<(string Name, string Mime, byte[] Data)>();
        flow.SaveAsync = (name, mime, data) =>
        {
            captured.Add((name, mime, data));
            return Task.FromResult(true);
        };

        await flow.ExportCurrentQuestXmlAsync();

        Assert.Single(captured);
        Assert.Equal(quest.File, captured[0].Name);
        Assert.Equal("application/xml", captured[0].Mime);
        using var reader = new StreamReader(new MemoryStream(captured[0].Data));
        var xml = reader.ReadToEnd();
        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>", xml);
        Assert.Contains(quest.Title, xml);
        Assert.Equal(quest.File + " скачан", context.LastToast?.Message);
    }
}
