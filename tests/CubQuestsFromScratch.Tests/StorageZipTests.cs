using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class ProjectStoreTests : IDisposable
{
    private readonly string _dir;
    private readonly string _path;

    public ProjectStoreTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "questforge-tests", Guid.NewGuid().ToString("n"));
        _path = Path.Combine(_dir, "projects.json");
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_dir))
            {
                Directory.Delete(_dir, recursive: true);
            }
        }
        catch (IOException)
        {
        }
    }

    private ProjectStore NewStore() => new(_path);

    [Fact]
    public void Load_WithoutFile_SeedsDemoProject()
    {
        var store = NewStore();
        store.Load();

        Assert.NotEmpty(store.Data.Projects);
        Assert.Equal("Кампания Волшебника", store.Data.Projects[0].Name);
        Assert.Equal("dark", store.Data.Theme);
        Assert.False(store.CanUndo);
        Assert.False(store.CanRedo);
    }

    [Fact]
    public void Load_CorruptFileFallsBackToDemo()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(_path, "{ это не json");

        var store = NewStore();
        store.Load();

        Assert.Equal("Кампания Волшебника", store.Data.Projects[0].Name);
    }

    [Fact]
    public void SaveAndLoad_Roundtrip()
    {
        var store = NewStore();
        store.Load();
        store.Commit(() => store.Data.ActiveProject!.Name = "Новое имя");
        store.SaveNow();

        var second = NewStore();
        second.Load();

        Assert.Equal("Новое имя", second.Data.ActiveProject!.Name);
        Assert.Equal(store.Data.Pid, second.Data.Pid);
        Assert.Equal(store.Data.Qid, second.Data.Qid);
    }

    [Fact]
    public void Commit_UndoRedo()
    {
        var store = NewStore();
        store.Load();
        var original = store.Data.ActiveProject!.Name;

        store.Commit(() => store.Data.ActiveProject!.Name = "Шаг 1");
        Assert.True(store.CanUndo);
        Assert.False(store.CanRedo);

        Assert.True(store.Undo());
        Assert.Equal(original, store.Data.ActiveProject!.Name);
        Assert.True(store.CanRedo);

        Assert.True(store.Redo());
        Assert.Equal("Шаг 1", store.Data.ActiveProject!.Name);
    }

    [Fact]
    public void Undo_StackKeepsSixtySnapshots()
    {
        var store = NewStore();
        store.Load();

        for (var i = 0; i < 65; i++)
        {
            var value = "П" + i;
            store.Commit(() => store.Data.ActiveProject!.Name = value);
        }

        var undone = 0;
        while (store.Undo())
        {
            undone++;
        }

        Assert.Equal(ProjectStore.UndoLimit, undone);

        var redone = 0;
        while (store.Redo())
        {
            redone++;
        }

        Assert.Equal(ProjectStore.UndoLimit, redone);
    }

    [Fact]
    public void Commit_UpdatesActiveProjectModified()
    {
        var store = NewStore();
        store.Load();
        var project = store.Data.ActiveProject!;
        var before = project.Modified;
        Thread.Sleep(2);

        store.Commit(() => project.Name = "Позже");

        Assert.True(project.Modified > before);
    }

    [Fact]
    public void RequestSave_WritesAfterDebounce()
    {
        var store = NewStore();
        store.Load();
        store.Commit(() => store.Data.ActiveProject!.Name = "Дебаунс");

        Assert.True(WaitFor(() => File.Exists(_path), 3000));
        Assert.Contains("Дебаунс", File.ReadAllText(_path), StringComparison.Ordinal);
    }

    [Fact]
    public void Snapshot_RestoresWorkspace()
    {
        var store = NewStore();
        store.Load();
        var snapshot = store.Snapshot();

        store.Commit(() => store.Data.ActiveProject!.Name = "Другое");
        store.RestoreSnapshot(snapshot);

        Assert.Equal("Кампания Волшебника", store.Data.ActiveProject!.Name);
    }

    [Fact]
    public void Dispose_StopsPendingAutosave()
    {
        var store = NewStore();
        store.Load();
        store.RequestSave();
        store.Dispose();

        Thread.Sleep(ProjectStore.AutosaveDelayMs + 150);

        Assert.False(File.Exists(_path));
    }

    private static bool WaitFor(Func<bool> condition, int timeoutMs)
    {
        var started = Environment.TickCount64;
        while (Environment.TickCount64 - started < timeoutMs)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(20);
        }

        return condition();
    }
}

public class ZipExportTests
{
    private static Registry Registry => Registry.Load(RepoPaths.Registry);

    private static List<ZipFileEntry> DemoFiles()
    {
        var workspace = DemoProject.Create();
        return ZipExport.ProjectFiles(workspace.Projects[0], new QuestXmlWriter(Registry));
    }

    [Fact]
    public void ProjectFiles_RepeatFolderTree()
    {
        var files = DemoFiles();
        var paths = files.Select(f => f.Path).ToList();

        Assert.Equal("Акт 1 — Знакомство/", paths[0]);
        Assert.Equal("Акт 1 — Знакомство/Волшебник/", paths[1]);
        Assert.Equal("Акт 1 — Знакомство/Волшебник/MyQuest.xml", paths[2]);
        Assert.Equal("Акт 1 — Знакомство/Аарон/", paths[3]);
        Assert.Equal("Акт 1 — Знакомство/Аарон/WarriorFirstQuest.xml", paths[4]);
        Assert.Equal("Акт 2 — Испытания/", paths[5]);
        Assert.Equal(6, paths.Count);

        var writer = new QuestXmlWriter(Registry);
        var quest = paths[2];
        Assert.Equal(writer.QuestXml(QuestByFile("MyQuest.xml")), files[2].Data);
    }

    [Fact]
    public void Build_StoredUtf8Zip()
    {
        var bytes = ZipExport.Build(DemoFiles(), new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.Equal(6, archive.Entries.Count);
        Assert.All(archive.Entries, e => Assert.Equal(e.Length, e.CompressedLength));
        Assert.Contains(archive.Entries, e => e.FullName == "Акт 1 — Знакомство/Волшебник/MyQuest.xml");
        Assert.Contains("<quest npc=\"Wizard\"", ReadEntry(archive, "Акт 1 — Знакомство/Волшебник/MyQuest.xml"));
        Assert.Equal("", ReadEntry(archive, "Акт 2 — Испытания/"));

        // general purpose flag первой записи: bit 11 (UTF-8)
        var flags = BitConverter.ToUInt16(bytes, 6);
        Assert.True((flags & 0x0800) != 0, "ожидался UTF-8 flag (0x0800)");
    }

    [Fact]
    public void Build_EmptyList_IsValidZip()
    {
        var bytes = ZipExport.Build(Array.Empty<ZipFileEntry>());

        using var archive = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.Empty(archive.Entries);
    }

    private static string ReadEntry(ZipArchive archive, string name)
    {
        var entry = archive.GetEntry(name);
        Assert.NotNull(entry);
        using var reader = new StreamReader(entry!.Open());
        return reader.ReadToEnd();
    }

    private static ProjectNode QuestByFile(string file) =>
        DemoProject.Create().Projects
            .SelectMany(p => p.Tree)
            .SelectMany(Flatten)
            .Single(n => n.IsQuest && n.File == file);

    private static IEnumerable<ProjectNode> Flatten(ProjectNode node)
    {
        yield return node;
        foreach (var child in node.Children.SelectMany(Flatten))
        {
            yield return child;
        }
    }
}
