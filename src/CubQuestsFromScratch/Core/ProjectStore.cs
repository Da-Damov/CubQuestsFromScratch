using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace CubQuestsFromScratch.Core;

/// <summary>
/// Хранилище проектов: JSON в app-data (SPEC §6), автосейв 250 мс,
/// undo/redo — снапшоты JSON, стек 60.
/// </summary>
public sealed class ProjectStore : IDisposable
{
    public const int AutosaveDelayMs = 250;
    public const int UndoLimit = 60;
    public const string FileName = "questforge_v5.json";

    private readonly object _gate = new();
    private readonly List<string> _undo = new();
    private readonly List<string> _redo = new();
    private Timer? _saveTimer;
    private bool _disposed;

    public ProjectStore(string? path = null)
    {
        FilePath = path ?? DefaultPath;
        Data = DemoProject.Create();
    }

    /// <summary>Путь к JSON в app-data: ApplicationData/QuestForge/questforge_v5.json.</summary>
    public static string DefaultPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuestForge",
            FileName);

    public string FilePath { get; }

    public Workspace Data { get; private set; }

    public event EventHandler? Changed;

    public event EventHandler? Saved;

    public bool CanUndo
    {
        get
        {
            lock (_gate)
            {
                return _undo.Count > 0;
            }
        }
    }

    public bool CanRedo
    {
        get
        {
            lock (_gate)
            {
                return _redo.Count > 0;
            }
        }
    }

    /// <summary>Читает сохранённый workspace; при отсутствии/порче — демо-проект.</summary>
    public void Load()
    {
        var json = ReadFile();
        var loaded = ProjectJson.Deserialize(json);
        Data = loaded is { Projects.Count: > 0 } ? loaded : DemoProject.Create();
        lock (_gate)
        {
            _undo.Clear();
            _redo.Clear();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Немедленная запись на диск.</summary>
    public void SaveNow()
    {
        lock (_gate)
        {
            _saveTimer?.Dispose();
            _saveTimer = null;
        }

        var json = ProjectJson.Serialize(Data);
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temp = FilePath + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, FilePath, overwrite: true);
        Saved?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Автосейв с debounce 250 мс (как save() в HTML).</summary>
    public void RequestSave()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _saveTimer?.Dispose();
            _saveTimer = new Timer(_ => SaveNow(), null, AutosaveDelayMs, Timeout.Infinite);
        }
    }

    /// <summary>Изменение проекта: снапшот в undo, redo очищается, автосейв.</summary>
    public void Commit(Action mutate)
    {
        var snapshot = ProjectJson.Serialize(Data);
        lock (_gate)
        {
            _undo.Add(snapshot);
            if (_undo.Count > UndoLimit)
            {
                _undo.RemoveAt(0);
            }

            _redo.Clear();
        }

        mutate();
        if (Data.ActiveProject is { } project)
        {
            project.Modified = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        RequestSave();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Сброс истории undo/redo (открытие/создание проекта).</summary>
    public void ResetHistory()
    {
        lock (_gate)
        {
            _undo.Clear();
            _redo.Clear();
        }
    }

    public bool Undo() => Shift(_undo, _redo);

    public bool Redo() => Shift(_redo, _undo);

    public string Snapshot() => ProjectJson.Serialize(Data);

    /// <summary>Восстановление снимка (undo/redo и сброс выделения делает UI).</summary>
    public void RestoreSnapshot(string json)
    {
        var workspace = ProjectJson.Deserialize(json);
        if (workspace is null)
        {
            return;
        }

        Data = workspace;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _saveTimer?.Dispose();
            _saveTimer = null;
        }
    }

    private bool Shift(List<string> from, List<string> to)
    {
        string snapshot;
        lock (_gate)
        {
            if (from.Count == 0)
            {
                return false;
            }

            snapshot = from[^1];
            from.RemoveAt(from.Count - 1);
            to.Add(ProjectJson.Serialize(Data));
            if (to.Count > UndoLimit)
            {
                to.RemoveAt(0);
            }
        }

        RestoreSnapshot(snapshot);
        RequestSave();
        return true;
    }

    private string? ReadFile()
    {
        try
        {
            return File.Exists(FilePath) ? File.ReadAllText(FilePath) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
