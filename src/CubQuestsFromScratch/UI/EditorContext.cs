using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>Запрос тоста (HTML toast(msg, act, fn)).</summary>
public sealed record ToastMessage(string Message, string? ActionLabel = null, Action? Action = null);

/// <summary>Сервис модальных окон; реализуется в Dialogs.cs (шаг 6).</summary>
public interface IDialogService
{
    void ShowPrompt(string title, string value, string okLabel, Action<string> onOk);

    void ShowConfirm(string title, string text, string okLabel, Action onOk);

    void ShowCustom(string title, bool wide, Func<Control> build, Action? onClose = null);

    void Close();
}

/// <summary>Сервис тостов; реализуется в Toasts.cs (шаг 6).</summary>
public interface IToastService
{
    void ShowToast(ToastMessage message);
}

public sealed record ProjectNodeRef(ProjectNode Node, IList<ProjectNode> Arr, int Idx, ProjectNode? Parent);

public sealed record QuestPathEntry(ProjectNode Quest, IReadOnlyList<string> Path);

/// <summary>Поиск/обход дерева проекта (HTML findIn/allQuests/questPath/countFolders).</summary>
public static class ProjectTree
{
    public static ProjectNodeRef? Find(IList<ProjectNode> tree, string id)
    {
        for (var i = 0; i < tree.Count; i++)
        {
            var node = tree[i];
            if (node.Id == id)
            {
                return new ProjectNodeRef(node, tree, i, null);
            }

            if (node.IsFolder)
            {
                var inner = FindIn(node.Children, id, node);
                if (inner is not null)
                {
                    return inner;
                }
            }
        }

        return null;
    }

    public static ProjectNodeRef? Find(Project? project, string id) =>
        project is null ? null : Find(project.Tree, id);

    private static ProjectNodeRef? FindIn(IList<ProjectNode> arr, string id, ProjectNode parent)
    {
        for (var i = 0; i < arr.Count; i++)
        {
            var node = arr[i];
            if (node.Id == id)
            {
                return new ProjectNodeRef(node, arr, i, parent);
            }

            if (node.IsFolder)
            {
                var inner = FindIn(node.Children, id, node);
                if (inner is not null)
                {
                    return inner;
                }
            }
        }

        return null;
    }

    public static IReadOnlyList<QuestPathEntry> AllQuests(IEnumerable<ProjectNode> tree)
    {
        var result = new List<QuestPathEntry>();
        Walk(tree, Array.Empty<string>(), result);
        return result;
    }

    private static void Walk(IEnumerable<ProjectNode> nodes, IReadOnlyList<string> path, List<QuestPathEntry> result)
    {
        foreach (var node in nodes)
        {
            if (node.IsFolder)
            {
                var next = path.Append(node.Name).ToArray();
                Walk(node.Children, next, result);
            }
            else if (node.IsQuest)
            {
                result.Add(new QuestPathEntry(node, path));
            }
        }
    }

    public static IReadOnlyList<string> QuestPath(Project? project, string questId) =>
        project is null
            ? Array.Empty<string>()
            : AllQuests(project.Tree).FirstOrDefault(x => x.Quest.Id == questId)?.Path ?? Array.Empty<string>();

    public static int CountFolders(IEnumerable<ProjectNode> tree)
    {
        var count = 0;
        foreach (var node in tree)
        {
            if (node.IsFolder)
            {
                count++;
                count += CountFolders(node.Children);
            }
        }

        return count;
    }

    /// <summary>Строка «N квест/квеста/квестов» (HTML plural).</summary>
    public static string Plural(int n, string one, string few, string many)
    {
        var m = n % 100;
        if (m > 10 && m < 20)
        {
            return many;
        }

        var k = n % 10;
        if (k == 1)
        {
            return one;
        }

        return k > 1 && k < 5 ? few : many;
    }
}

/// <summary>
/// Состояние редактора: хранилище, реестр, словари, выделение, вкладки и UI-поля,
/// общие для панелей скилла 05.
/// </summary>
public sealed class EditorContext
{
    public EditorContext(
        ProjectStore? store = null,
        Registry? registry = null,
        DictionarySet? dictionaries = null)
    {
        Store = store ?? new ProjectStore();
        Registry = registry ?? Registry.Load(DataPaths.Registry);
        Dictionaries = dictionaries ?? LoadDictionaries();
        Validator = new QuestValidator(
            Registry,
            Dictionaries,
            File.Exists(DataPaths.Bosses) ? QuestValidator.LoadBossMobs(DataPaths.Bosses) : Array.Empty<string>());

        Dialogs = new DialogService();
        Toasts = new ToastService();

        Store.Changed += (_, _) => Changed?.Invoke();
    }

    public ProjectStore Store { get; }

    public Registry Registry { get; }

    public DictionarySet Dictionaries { get; }

    public QuestValidator Validator { get; }

    public Selection Selection { get; } = new();

    public IDialogService? Dialogs { get; set; }

    public IToastService? Toasts { get; set; }

    /// <summary>Последний запрошенный тост (для тестов и хоста без UI-тостов).</summary>
    public ToastMessage? LastToast { get; private set; }

    public event Action? Changed;

    public event Action<ToastMessage>? ToastRequested;

    public Workspace Data => Store.Data;

    public Project? ActiveProject => Store.Data.ActiveProject;

    public string Pid
    {
        get => Store.Data.Pid;
        set => Store.Data.Pid = value;
    }

    public string Qid
    {
        get => Store.Data.Qid;
        set => Store.Data.Qid = value;
    }

    public ProjectNode? ActiveQuest
    {
        get
        {
            var project = ActiveProject;
            if (project is null || string.IsNullOrEmpty(Qid))
            {
                return null;
            }

            var found = ProjectTree.Find(project.Tree, Qid);
            return found is not null && found.Node.IsQuest ? found.Node : null;
        }
    }

    // UI-состояние (ui/view из desktop/mobile-HTML).
    public string View { get; set; } = "home";

    public string MobileTab { get; set; } = "canvas";

    public bool SheetOpen { get; set; }

    public string RightTab { get; set; } = "pal";

    public double Zoom { get; set; } = 1;

    public string PaletteQuery { get; set; } = "";

    public string PaletteCategory { get; set; } = "all";

    public string TreeQuery { get; set; } = "";

    public string TreeSort { get; set; } = "manual";

    public readonly List<string> Folded = new();

    public string HomeQuery { get; set; } = "";

    public string HomeSort { get; set; } = "recent";

    public string RegistryTag { get; set; } = "kill";

    public string RegistryTab { get; set; } = "tags";

    public string PickHex { get; set; } = "#FFAA00";

    public HsvColor PickHsv { get; set; } = HsvColor.FromHex("#FFAA00");

    public bool ColorPickerOpen { get; set; }

    public Project? LastDeletedProject { get; set; }

    public int LastDeletedProjectIndex { get; set; }

    public void SetPick(string hex)
    {
        var next = HsvColor.FromHexPreserving(PickHsv, hex);
        PickHsv = next;
        PickHex = HsvColor.ToHex(next);
    }

    public void Commit(Action mutate) => Store.Commit(mutate);

    public bool Undo()
    {
        if (!Store.Undo())
        {
            return false;
        }

        Selection.Clear();
        Refresh();
        Notify("Отменено");
        return true;
    }

    public bool Redo()
    {
        if (!Store.Redo())
        {
            return false;
        }

        Selection.Clear();
        Refresh();
        Notify("Повторено");
        return true;
    }

    public void SaveNow()
    {
        try
        {
            Store.SaveNow();
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void ToggleTheme()
    {
        Data.Theme = string.Equals(Data.Theme, "light", StringComparison.OrdinalIgnoreCase) ? "dark" : "light";
        if (Avalonia.Application.Current is { } app)
        {
            Themes.SetTheme(app, Data.Theme);
        }

        Store.RequestSave();
        Refresh();
    }

    public void SpreadZoom(int direction)
    {
        var next = Math.Round(Zoom + (direction > 0 ? 0.1 : -0.1), 1);
        Zoom = Math.Clamp(next, 0.7, 1.4);
        Refresh();
    }

    public void Notify(string message, string? actionLabel = null, Action? action = null)
    {
        var toast = new ToastMessage(message, actionLabel, action);
        LastToast = toast;
        ToastRequested?.Invoke(toast);
        Toasts?.ShowToast(toast);
    }

    public void Refresh() => Changed?.Invoke();

    public static DictionarySet LoadDictionaries() =>
        Directory.Exists(DataPaths.Dictionaries)
            ? DictionarySet.LoadFromDirectory(DataPaths.Dictionaries)
            : DictionarySet.Empty;
}
