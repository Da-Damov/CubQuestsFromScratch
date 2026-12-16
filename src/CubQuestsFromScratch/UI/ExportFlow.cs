using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Экспорт проекта: модалка (тексты 1:1 из HTML openExport) и сохранение
/// ZIP (проект) / XML (текущий квест). ПК — диалог сохранения через
/// TopLevel.StorageProvider (SaveFilePicker); на Android тот же API,
/// где система предлагает SAF create document.
/// </summary>
public sealed class ExportFlow
{
    private readonly EditorContext _context;
    private readonly Visual? _owner;
    private Func<string, string, byte[], Task<bool>>? _saveAsync;

    public ExportFlow(EditorContext context, Visual? owner = null)
    {
        _context = context;
        _owner = owner;
    }

    /// <summary>Тестовый/инъекционный путь сохранения: (имя, mime, данные) → успех.</summary>
    public Func<string, string, byte[], Task<bool>>? SaveAsync
    {
        get => _saveAsync;
        set => _saveAsync = value;
    }

    /// <summary>Открывает модалку экспорта (якорь openExport).</summary>
    public void Show()
    {
        var project = _context.ActiveProject;
        if (project is null)
        {
            return;
        }

        var isAndroid = OperatingSystem.IsAndroid();
        var title = isAndroid ? $"⇩ Экспорт «{project.Name}»" : $"⇩ Экспорт проекта «{project.Name}»";
        _context.Dialogs?.ShowCustom(title, true, () => BuildModal(project, isAndroid));
    }

    /// <summary>⇩ Скачать ZIP проекта: ZIP из дерева папок, 1:1.</summary>
    public async Task ExportZipAsync()
    {
        var project = _context.ActiveProject;
        if (project is null)
        {
            return;
        }

        var files = ComputeFiles(project);
        if (files.Count == 0)
        {
            _context.Notify("Проект пуст — нечего экспортировать");
            return;
        }

        var name = SafeFileName(project.Name) + ".zip";
        var data = ZipExport.Build(files);
        if (!await SaveFileAsync(name, "application/zip", data))
        {
            return;
        }

        _context.Notify("ZIP скачан — распакуй в папку Quests");
    }

    /// <summary>⇩ XML текущего квеста: XML квеста как файл.</summary>
    public async Task ExportCurrentQuestXmlAsync()
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            return;
        }

        var xml = new QuestXmlWriter(_context.Registry).QuestXml(quest);
        if (!await SaveFileAsync(quest.File, "application/xml", Encoding.UTF8.GetBytes(xml)))
        {
            return;
        }

        _context.Notify(quest.File + " скачан");
    }

    private Control BuildModal(Project project, bool isAndroid)
    {
        var files = ComputeFiles(project);
        var xmlCount = files.Count(f => !f.Path.EndsWith("/"));
        var folderCount = files.Count - xmlCount;
        var preview = project.Name + "/\n" + string.Join("\n", files.Select(f => "  " + f.Path));
        var paragraph = isAndroid
            ? "ZIP повторяет дерево папок 1:1. Распакуй в Android/data/com.mindblocks.blocks/files/Quests (Android) или Документы/Cube Story/Quests (ПК) и перезайди в мир."
            : "ZIP повторяет дерево папок 1:1. Распакуй содержимое в Документы/Cube Story/Quests (ПК) или Android/data/com.mindblocks.blocks/files/Quests и перезайди в мир.";

        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock { Text = paragraph });
        panel.Children.Add(new TextBlock { Text = preview });
        panel.Children.Add(new TextBlock { Text = $"{xmlCount} XML · {folderCount} папок" });

        var foot = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
        };
        var xmlButton = new Button { Content = isAndroid ? "⇩ XML квеста" : "⇩ XML текущего квеста" };
        xmlButton.IsEnabled = _context.ActiveQuest is not null;
        xmlButton.Click += async (_, _) => await ExportCurrentQuestXmlAsync();
        var zipButton = new Button { Content = isAndroid ? "⇩ ZIP проекта" : "⇩ Скачать ZIP проекта" };
        zipButton.Click += async (_, _) => await ExportZipAsync();
        foot.Children.Add(xmlButton);
        foot.Children.Add(zipButton);
        panel.Children.Add(foot);
        return panel;
    }

    private List<ZipFileEntry> ComputeFiles(Project project)
    {
        return ZipExport.ProjectFiles(project, new QuestXmlWriter(_context.Registry));
    }

    private async Task<bool> SaveFileAsync(string fileName, string mimeType, byte[] data)
    {
        if (_saveAsync is not null)
        {
            return await _saveAsync(fileName, mimeType, data);
        }

        if (_owner is null)
        {
            return false;
        }

        var top = TopLevel.GetTopLevel(_owner);
        if (top is null)
        {
            return false;
        }

        var storage = top.StorageProvider;
        if (storage is null || !storage.CanSave)
        {
            return false;
        }

        var options = new FilePickerSaveOptions
        {
            Title = fileName,
            SuggestedFileName = fileName,
        };
        var file = await storage.SaveFilePickerAsync(options);
        if (file is null)
        {
            return false;
        }

        using var stream = await file.OpenWriteAsync();
        await using var input = new MemoryStream(data);
        await input.CopyToAsync(stream);
        return true;
    }

    private static string SafeFileName(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name)
        {
            if ("\\/:*?\"<>|".Contains(c))
            {
                sb.Append('_');
            }
            else
            {
                sb.Append(c);
            }
        }

        var s = sb.ToString().Trim();
        return s.Length == 0 ? "project" : s;
    }
}
