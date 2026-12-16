using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI.Controls;

namespace CubQuestsFromScratch.UI;

public sealed record MoveOption(string TargetId, string Label, int Depth);

/// <summary>Строка дерева проекта (папка или квест).</summary>
public sealed class TreeRow : Border
{
    public ProjectNode Node { get; init; } = null!;

    public bool IsFolder => Node?.IsFolder == true;

    public bool IsActive { get; init; }

    public bool IsFolded { get; init; }

    public string DisplayName { get; init; } = "";

    public string SubText { get; init; } = "";

    public int Depth { get; init; }

    public IReadOnlyList<Button> ActionButtons => _buttons;

    private readonly List<Button> _buttons = new();

    internal void AddActionButton(Button button) => _buttons.Add(button);
}

/// <summary>
/// Дерево проекта: fold, поиск/сортировка, создание папок/квестов,
/// модалки rename/move/delete, DnD папок и квестов (HTML renderTree).
/// </summary>
public sealed class TreePanel : UserControl
{
    private const double DragThreshold = 5;

    private readonly EditorContext _context;
    private readonly TextBlock _countText;
    private readonly TextBox _search;
    private readonly ComboBox _sort;
    private readonly StackPanel _rowsStack;
    private readonly Border _rootDrop;
    private readonly TextBlock _rootDropText;
    private readonly ScrollViewer _scroll;
    private readonly List<TreeRow> _rows = new();
    private readonly List<Button> _footerButtons = new();
    private bool _syncing;

    private TreeRow? _pressedRow;
    private Point _dragStart;
    private bool _dragActive;
    private string? _dropTargetId;
    private TreeRow? _hintRow;

    public TreePanel() : this(new EditorContext())
    {
    }

    public TreePanel(EditorContext context)
    {
        _context = context;

        _countText = new TextBlock
        {
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var title = new TextBlock
        {
            Text = "Проект",
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var titleRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        titleRow.Children.Add(title);
        Grid.SetColumn(title, 0);
        titleRow.Children.Add(_countText);
        Grid.SetColumn(_countText, 2);

        _search = new TextBox
        {
            PlaceholderText = "Поиск квестов…",
            Text = context.TreeQuery,
            FontSize = 12,
        };
        _search.TextChanged += (_, _) =>
        {
            if (_syncing)
            {
                return;
            }

            _context.TreeQuery = _search.Text ?? "";
            RebuildRows();
        };

        _sort = new ComboBox
        {
            FontSize = 12,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = new[]
            {
                new SortItem("manual", "Порядок: как в дереве"),
                new SortItem("name", "Порядок: по имени"),
            },
            SelectedIndex = context.TreeSort == "name" ? 1 : 0,
        };
        _sort.SelectionChanged += (_, _) =>
        {
            if (_syncing || _sort.SelectedItem is not SortItem item)
            {
                return;
            }

            _context.TreeSort = item.Key;
            RebuildRows();
        };

        var tools = new StackPanel { Spacing = 6 };
        tools.Children.Add(_search);
        tools.Children.Add(_sort);

        _rowsStack = new StackPanel { Spacing = 2 };
        _rootDropText = new TextBlock
        {
            Text = "Перетащи сюда, чтобы вынести в корень",
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
            TextWrapping = TextWrapping.Wrap,
        };
        var rootDropContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        rootDropContent.Children.Add(new TextBlock
        {
            Text = Icons.Glyph(Icons.Kind.Download),
            FontFamily = new FontFamily(Themes.IconFontUri),
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        rootDropContent.Children.Add(_rootDropText);
        _rootDrop = new Border
        {
            Child = rootDropContent,
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 10),
            Margin = new Thickness(0, 8, 0, 0),
        };

        var body = new StackPanel();
        body.Children.Add(_rowsStack);
        body.Children.Add(_rootDrop);
        _scroll = new ScrollViewer { Content = body };

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 7 };
        var folderButton = MakeFooterButton("Папка", () => RequestNewFolder(null));
        var questButton = MakeFooterButton("Квест", () => CreateQuest(null));
        Grid.SetColumn(folderButton, 0);
        Grid.SetColumn(questButton, 1);
        footer.Children.Add(folderButton);
        footer.Children.Add(questButton);

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"),
            RowSpacing = 8,
            Margin = new Thickness(10),
        };
        root.Children.Add(titleRow);
        Grid.SetRow(titleRow, 0);
        root.Children.Add(tools);
        Grid.SetRow(tools, 1);
        root.Children.Add(_scroll);
        Grid.SetRow(_scroll, 2);
        root.Children.Add(footer);
        Grid.SetRow(footer, 3);
        Content = root;

        context.Changed += OnContextChanged;
        context.Selection.Changed += (_, _) => RebuildRows();

        PointerMoved += OnTreePointerMoved;
        PointerReleased += OnTreePointerReleased;

        RebuildRows();
    }

    public EditorContext Context => _context;

    public event Action<string>? QuestOpened;

    public event Action<string>? QuestCreated;

    public IReadOnlyList<TreeRow> Rows => _rows;

    public IReadOnlyList<Button> FooterButtons => _footerButtons;

    public TextBox SearchBox => _search;

    public TextBlock CountLabel => _countText;

    public ComboBox SortBox => _sort;

    public string CountText
    {
        get => _countText.Text ?? "";
        set => _countText.Text = value;
    }

    public string RootDropText => _rootDropText.Text ?? "";

    public string Query
    {
        get => _context.TreeQuery;
        set
        {
            _context.TreeQuery = value;
            _syncing = true;
            _search.Text = value;
            _syncing = false;
            RebuildRows();
        }
    }

    public string Sort
    {
        get => _context.TreeSort;
        set
        {
            _context.TreeSort = value;
            _syncing = true;
            _sort.SelectedIndex = value == "name" ? 1 : 0;
            _syncing = false;
            RebuildRows();
        }
    }

    public bool IsFolded(string id) => _context.Folded.Contains(id);

    public void ToggleFold(string id)
    {
        if (!_context.Folded.Remove(id))
        {
            _context.Folded.Add(id);
        }

        RebuildRows();
    }

    public void OpenQuest(string id)
    {
        var project = _context.ActiveProject;
        if (project is null)
        {
            return;
        }

        var found = ProjectTree.Find(project, id);
        if (found is null || !found.Node.IsQuest)
        {
            return;
        }

        _context.Qid = id;
        _context.Selection.Clear();
        _context.Refresh();
        QuestOpened?.Invoke(id);
    }

    public bool RenameFolder(string id, string name)
    {
        var project = _context.ActiveProject;
        var found = project is null ? null : ProjectTree.Find(project, id);
        if (found is null || !found.Node.IsFolder || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var trimmed = name.Trim();
        _context.Commit(() => found.Node.Name = trimmed);
        _context.Notify("Переименовано");
        return true;
    }

    /// <summary>Валидация и сохранение полей квеста (qrename-ok).</summary>
    public bool RenameQuest(string id, string title, string file)
    {
        var project = _context.ActiveProject;
        var found = project is null ? null : ProjectTree.Find(project, id);
        if (found is null || !found.Node.IsQuest)
        {
            return false;
        }

        var node = found.Node;
        var t = title.Trim();
        var f = file.Trim();
        if (t.Length == 0)
        {
            _context.Notify("Название не может быть пустым");
            return false;
        }

        if (f.Length > 0 && !f.EndsWith(".xml", StringComparison.Ordinal))
        {
            f += ".xml";
        }

        if (f.Length == 0)
        {
            _context.Notify("Имя файла не может быть пустым");
            return false;
        }

        if (f.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
        {
            _context.Notify("Недопустимые символы в имени файла");
            return false;
        }

        if (ProjectTree.AllQuests(project!.Tree).Any(x => !ReferenceEquals(x.Quest, node) && x.Quest.File == f))
        {
            _context.Notify("Файл с таким именем уже есть в проекте");
            return false;
        }

        _context.Commit(() =>
        {
            node.Title = t;
            node.File = f;
        });
        _context.Notify("Квест переименован");
        return true;
    }

    public bool Rename(string id, string value)
    {
        var found = _context.ActiveProject is { } project ? ProjectTree.Find(project, id) : null;
        if (found is null)
        {
            return false;
        }

        if (found.Node.IsQuest)
        {
            return RenameQuest(id, value, found.Node.File);
        }

        return RenameFolder(id, value);
    }

    public bool CreateFolder(string name, string? parentFolderId = null)
    {
        var project = _context.ActiveProject;
        if (project is null || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var parent = parentFolderId is null ? null : ProjectTree.Find(project, parentFolderId);
        var folder = ProjectNode.Folder(name.Trim());
        _context.Commit(() =>
        {
            if (parent is not null && parent.Node.IsFolder)
            {
                parent.Node.Children.Add(folder);
            }
            else
            {
                project.Tree.Add(folder);
            }
        });
        _context.Notify("Папка создана");
        return true;
    }

    public ProjectNode? CreateQuest(string? folderId = null)
    {
        var project = _context.ActiveProject;
        if (project is null)
        {
            return null;
        }

        var used = new HashSet<string>(ProjectTree.AllQuests(project.Tree).Select(x => x.Quest.File), StringComparer.Ordinal);
        var i = 1;
        var file = "NewQuest.xml";
        while (used.Contains(file))
        {
            file = "NewQuest" + (++i) + ".xml";
        }

        var start = new QuestBlock
        {
            Id = BlockId.New(),
            Tag = "step",
            Attrs = new Dictionary<string, string>(StringComparer.Ordinal) { ["id"] = "#start" },
            Children =
            {
                new QuestBlock { Id = BlockId.New(), Tag = "desc", Text = "Привет, Наездник Дракона!" },
                new QuestBlock
                {
                    Id = BlockId.New(),
                    Tag = "option",
                    Attrs = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["to"] = "#close",
                        ["text"] = "Ок",
                    },
                },
            },
        };
        var end = new QuestBlock
        {
            Id = BlockId.New(),
            Tag = "step",
            Attrs = new Dictionary<string, string>(StringComparer.Ordinal) { ["id"] = "#end" },
        };
        var quest = ProjectNode.Quest(file, "Новый квест", "Wizard", new[] { start, end });

        var destination = folderId is null ? null : ProjectTree.Find(project, folderId);
        _context.Commit(() =>
        {
            if (destination is not null && destination.Node.IsFolder)
            {
                destination.Node.Children.Add(quest);
            }
            else
            {
                project.Tree.Add(quest);
            }

            _context.Qid = quest.Id;
        });
        _context.Selection.SelectQuest();
        _context.RightTab = "ins";
        _context.Refresh();
        _context.Notify("Квест создан: " + file);
        QuestCreated?.Invoke(quest.Id);
        return quest;
    }

    public IReadOnlyList<MoveOption> MoveOptions(string id)
    {
        var result = new List<MoveOption>();
        var project = _context.ActiveProject;
        if (project is null)
        {
            return result;
        }

        var found = ProjectTree.Find(project, id);
        if (found is null)
        {
            return result;
        }

        var moving = found.Node;
        result.Add(new MoveOption("root", "Корень проекта", 0));
        WalkFolders(project.Tree, 1);
        return result;

        void WalkFolders(IEnumerable<ProjectNode> nodes, int depth)
        {
            foreach (var node in nodes)
            {
                if (!node.IsFolder)
                {
                    continue;
                }

                var isSelfOrInside = node.Id == moving.Id ||
                                     (moving.IsFolder && ProjectTree.Find(new[] { moving }, node.Id) is not null);
                if (!isSelfOrInside)
                {
                    result.Add(new MoveOption(node.Id, node.Name, depth));
                }

                WalkFolders(node.Children, depth + 1);
            }
        }
    }

    public bool DropNode(string sourceId, string targetId)
    {
        var project = _context.ActiveProject;
        if (project is null)
        {
            return false;
        }

        var found = ProjectTree.Find(project, sourceId);
        if (found is null)
        {
            return false;
        }

        var moving = found.Node;
        if (targetId == "root")
        {
            _context.Commit(() =>
            {
                found.Arr.RemoveAt(found.Idx);
                project.Tree.Add(moving);
            });
            _context.Notify("Перемещено в корень");
            return true;
        }

        if (targetId == sourceId)
        {
            return false;
        }

        var target = ProjectTree.Find(project, targetId);
        if (target is null)
        {
            return false;
        }

        if (target.Node.IsQuest)
        {
            _context.Notify("Квест нельзя вложить в квест");
            return false;
        }

        if (moving.IsFolder && movementContains(moving, target.Node.Id))
        {
            _context.Notify("Нельзя вложить папку в саму себя");
            return false;
        }

        _context.Commit(() =>
        {
            found.Arr.RemoveAt(found.Idx);
            target.Node.Children.Add(moving);
        });
        _context.Notify("Перемещено в «" + target.Node.Name + "»");
        return true;

        static bool movementContains(ProjectNode folder, string candidateId) =>
            ProjectTree.Find(new[] { folder }, candidateId) is not null;
    }

    public bool MoveNode(string id, string targetId) => DropNode(id, targetId);

    public bool DeleteNode(string id)
    {
        var project = _context.ActiveProject;
        if (project is null)
        {
            return false;
        }

        var found = ProjectTree.Find(project, id);
        if (found is null)
        {
            return false;
        }

        _context.Commit(() =>
        {
            found.Arr.RemoveAt(found.Idx);
            if (!string.IsNullOrEmpty(_context.Qid) && ProjectTree.Find(project, _context.Qid) is null)
            {
                var quests = ProjectTree.AllQuests(project.Tree);
                _context.Qid = quests.FirstOrDefault()?.Quest.Id ?? "";
            }
        });
        _context.Selection.Clear();
        _context.Refresh();
        _context.Notify("Удалено", "Отменить", () =>
        {
            if (_context.Store.Undo())
            {
                _context.Selection.Clear();
                _context.Refresh();
            }
        });
        return true;
    }

    // ── Модальные запросы (HTML openPrompt/openQuestRename/openConfirm/openMoveTree) ──

    public void RequestNewFolder(string? parentId)
    {
        _context.Dialogs?.ShowPrompt("Новая папка", "Новая папка", "Создать", value =>
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                CreateFolder(value, parentId);
            }
        });
    }

    public void RequestRename(string id)
    {
        var project = _context.ActiveProject;
        var found = project is null ? null : ProjectTree.Find(project, id);
        if (found is null)
        {
            return;
        }

        if (found.Node.IsQuest)
        {
            RequestQuestRename(found.Node);
            return;
        }

        _context.Dialogs?.ShowPrompt("Имя папки", found.Node.Name, "Сохранить", value =>
        {
            RenameFolder(id, value);
        });
    }

    public void RequestQuestRename(ProjectNode quest)
    {
        if (_context.Dialogs is null)
        {
            return;
        }

        _context.Dialogs.ShowCustom("✎ Переименовать квест", false, () =>
        {
            var titleBox = new TextBox
            {
                Text = quest.Title,
                Name = "ri-title",
            };
            var fileBox = new TextBox
            {
                Text = quest.File,
                Name = "ri-file",
                FontFamily = new FontFamily(Themes.MonoFontUri),
            };
            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(FieldLabel("Название (title) *", required: true));
            panel.Children.Add(titleBox);
            panel.Children.Add(FieldLabel("Имя файла"));
            panel.Children.Add(fileBox);
            panel.Children.Add(new TextBlock
            {
                Text = "Латиница, без пробелов, обязательно .xml",
                FontSize = 10.5,
                Foreground = Themes.TokenBrush("dim"),
            });
            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Spacing = 8,
                Margin = new Thickness(0, 8, 0, 0),
            };
            var cancel = new Button { Content = "Отмена", Padding = new Thickness(12, 6) };
            cancel.Click += (_, _) => _context.Dialogs?.Close();
            var ok = new Button { Content = "Сохранить", Padding = new Thickness(12, 6) };
            ok.Click += (_, _) =>
            {
                if (RenameQuest(quest.Id, titleBox.Text ?? "", fileBox.Text ?? ""))
                {
                    _context.Dialogs?.Close();
                }
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(ok);
            panel.Children.Add(buttons);
            return panel;
        });
    }

    public void RequestMove(string id)
    {
        var project = _context.ActiveProject;
        var found = project is null ? null : ProjectTree.Find(project, id);
        if (found is null || _context.Dialogs is null)
        {
            return;
        }

        var node = found.Node;
        var displayName = string.IsNullOrEmpty(node.Name) ? node.Title : node.Name;
        _context.Dialogs.ShowCustom($"⤴ Переместить «{displayName}»", false, () =>
        {
            var options = MoveOptions(id);
            var list = new StackPanel { Spacing = 3 };
            foreach (var option in options)
            {
                var content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Margin = new Thickness(option.Depth * 16, 0, 0, 0),
                };
                content.Children.Add(new TextBlock
                {
                    Text = Icons.Glyph(Icons.Kind.Folder),
                    FontFamily = new FontFamily(Themes.IconFontUri),
                    FontSize = 12,
                    Foreground = Themes.TokenBrush("dim"),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                content.Children.Add(new TextBlock
                {
                    Text = option.Label,
                    FontSize = 13,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                var button = new Button
                {
                    Content = content,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(11, 8),
                    CornerRadius = new CornerRadius(7),
                    Tag = option,
                };
                button.Click += (_, _) =>
                {
                    DropNode(id, option.TargetId);
                    _context.Dialogs?.Close();
                };
                list.Children.Add(button);
            }

            return new ScrollViewer { Content = list, MaxHeight = 320 };
        });
    }

    public void RequestDelete(string id)
    {
        var project = _context.ActiveProject;
        var found = project is null ? null : ProjectTree.Find(project, id);
        if (found is null)
        {
            return;
        }

        var node = found.Node;
        var count = node.IsFolder ? ProjectTree.AllQuests(new[] { node }).Count : 1;
        var name = string.IsNullOrEmpty(node.Name) ? node.Title : node.Name;
        var text = $"«{name}»{(count > 0 ? $" и вложенные квесты ({count})" : "")} будут удалены. Действие можно отменить (Ctrl+Z).";
        _context.Dialogs?.ShowConfirm("Удалить " + (node.IsFolder ? "папку" : "квест"), text, "Удалить",
            () => DeleteNode(id));
    }

    public void RequestNewQuest(string? folderId) => CreateQuest(folderId);

    // ── Построение дерева ──

    private void OnContextChanged()
    {
        _syncing = true;
        _search.Text = _context.TreeQuery;
        _sort.SelectedIndex = _context.TreeSort == "name" ? 1 : 0;
        _syncing = false;
        RebuildRows();
    }

    private void RebuildRows()
    {
        _rows.Clear();
        _rowsStack.Children.Clear();

        var project = _context.ActiveProject;
        var quests = project is null ? Array.Empty<QuestPathEntry>() : ProjectTree.AllQuests(project.Tree);
        _countText.Text = $"{quests.Count} {ProjectTree.Plural(quests.Count, "квест", "квеста", "квестов")}";

        if (project is null)
        {
            return;
        }

        var query = _context.TreeQuery.Trim().ToLowerInvariant();
        if (query.Length > 0)
        {
            var hits = quests.Where(x =>
                (x.Quest.Title + " " + x.Quest.File).ToLowerInvariant().Contains(query, StringComparison.Ordinal));
            foreach (var hit in hits)
            {
                AddRow(MakeQuestRow(hit.Quest, string.Join(" / ", hit.Path), 0));
            }

            if (_rows.Count == 0)
            {
                _rowsStack.Children.Add(new Border
                {
                    Child = new TextBlock
                    {
                        Text = $"Ничего не найдено по «{_context.TreeQuery}»",
                        Foreground = Themes.TokenBrush("dim"),
                        FontSize = 12,
                        TextWrapping = TextWrapping.Wrap,
                    },
                    Padding = new Thickness(8, 12),
                });
            }

            return;
        }

        if (project.Tree.Count == 0)
        {
            var empty = new StackPanel { Spacing = 4, Margin = new Thickness(8, 24) };
            empty.Children.Add(new TextBlock
            {
                Text = "Пустой проект",
                FontSize = 14,
                FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            empty.Children.Add(new TextBlock
            {
                Text = "Создай папку и первый квест — структура попадёт в экспорт как есть.",
                FontSize = 12,
                Foreground = Themes.TokenBrush("dim"),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
            });
            _rowsStack.Children.Add(empty);
            return;
        }

        RenderNodes(project.Tree, 0, _rowsStack);
    }

    private void RenderNodes(IEnumerable<ProjectNode> source, int depth, Panel host)
    {
        var nodes = source.ToList();
        if (_context.TreeSort == "name")
        {
            var ru = CultureInfo.GetCultureInfo("ru-RU");
            nodes.Sort((a, b) => string.Compare(
                a.IsFolder ? a.Name : a.Title,
                b.IsFolder ? b.Name : b.Title,
                true,
                ru));
        }

        foreach (var node in nodes)
        {
            if (node.IsFolder)
            {
                var folded = IsFolded(node.Id);
                AddRow(MakeFolderRow(node, folded, depth), host);
                if (!folded)
                {
                    var kids = new StackPanel { Spacing = 2, Margin = new Thickness(14, 0, 0, 0) };
                    var childHost = new Border
                    {
                        Child = kids,
                        BorderBrush = Themes.TokenBrush("line"),
                        BorderThickness = new Thickness(1, 0, 0, 0),
                        Padding = new Thickness(5, 0, 0, 0),
                    };
                    host.Children.Add(childHost);
                    RenderNodes(node.Children, depth + 1, kids);
                }
            }
            else if (node.IsQuest)
            {
                AddRow(MakeQuestRow(node, "", depth), host);
            }
        }
    }

    private void AddRow(TreeRow row, Panel? host = null)
    {
        _rows.Add(row);
        (host ?? _rowsStack).Children.Add(row);
        row.PointerPressed += OnRowPointerPressed;
    }

    private TreeRow MakeFolderRow(ProjectNode folder, bool folded, int depth)
    {
        var caret = new TextBlock
        {
            Text = folded ? Icons.Glyph(Icons.Kind.ChevronRight) : Icons.Glyph(Icons.Kind.ChevronDown),
            FontFamily = new FontFamily(Themes.IconFontUri),
            FontSize = 10,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
            Width = 15,
            TextAlignment = TextAlignment.Center,
        };
        var icon = new TextBlock
        {
            Text = Icons.Glyph(folded ? Icons.Kind.Folder : Icons.Kind.FolderOpen),
            FontFamily = new FontFamily(Themes.IconFontUri),
            FontSize = 12,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        var name = new TextBlock
        {
            Text = folder.Name,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Themes.TokenBrush("tx"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        var count = new TextBlock
        {
            Text = ProjectTree.AllQuests(new[] { folder }).Count.ToString(),
            FontSize = 9.5,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 4, 0),
        };
        var main = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center,
        };
        main.Children.Add(caret);
        main.Children.Add(icon);
        main.Children.Add(name);
        main.Children.Add(count);

        var row = new TreeRow
        {
            Node = folder,
            IsFolded = folded,
            DisplayName = folder.Name,
            Depth = depth,
        };
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AddAction(actions, row, Icons.Kind.Rename, "Переименовать", () => RequestRename(folder.Id));
        AddAction(actions, row, Icons.Kind.Plus, "Квест сюда", () => CreateQuest(folder.Id));
        AddAction(actions, row, Icons.Kind.Move, "Переместить", () => RequestMove(folder.Id));
        AddAction(actions, row, Icons.Kind.Delete, "Удалить", () => RequestDelete(folder.Id));

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(main);
        Grid.SetColumn(main, 0);
        grid.Children.Add(actions);
        Grid.SetColumn(actions, 1);
        row.Child = grid;
        row.Padding = new Thickness(8, 6, 6, 6);
        row.CornerRadius = new CornerRadius(8);
        row.Background = Brushes.Transparent;
        row.BorderBrush = Brushes.Transparent;
        row.BorderThickness = new Thickness(1);
        return row;
    }

    private TreeRow MakeQuestRow(ProjectNode quest, string path, int depth)
    {
        var active = quest.Id == _context.Qid;
        var icon = new TextBlock
        {
            Text = Icons.Glyph(Icons.Kind.File),
            FontFamily = new FontFamily(Themes.IconFontUri),
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
            Width = 15,
            TextAlignment = TextAlignment.Center,
        };
        var subText = (path.Length > 0 ? path + " · " : "") + quest.File;
        var nameStack = new StackPanel { Spacing = 1 };
        nameStack.Children.Add(new TextBlock
        {
            Text = quest.Title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            Foreground = Themes.TokenBrush("tx"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        nameStack.Children.Add(new TextBlock
        {
            Text = subText,
            FontSize = 10.5,
            Foreground = Themes.TokenBrush("dim"),
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var main = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        main.Children.Add(icon);
        Grid.SetColumn(icon, 0);
        main.Children.Add(nameStack);
        Grid.SetColumn(nameStack, 1);
        nameStack.Margin = new Thickness(7, 0, 0, 0);

        var row = new TreeRow
        {
            Node = quest,
            IsActive = active,
            DisplayName = quest.Title,
            SubText = subText,
            Depth = depth,
        };
        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AddAction(actions, row, Icons.Kind.Rename, "Переименовать", () => RequestRename(quest.Id));
        AddAction(actions, row, Icons.Kind.Move, "Переместить", () => RequestMove(quest.Id));
        AddAction(actions, row, Icons.Kind.Delete, "Удалить", () => RequestDelete(quest.Id));

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(main);
        Grid.SetColumn(main, 0);
        grid.Children.Add(actions);
        Grid.SetColumn(actions, 1);
        row.Child = grid;
        row.Padding = new Thickness(8, 6, 6, 6);
        row.CornerRadius = new CornerRadius(8);
        row.Background = active ? Themes.TokenBrush("sf3") : Brushes.Transparent;
        row.BorderBrush = active ? Themes.TokenBrush("acc") : Brushes.Transparent;
        row.BorderThickness = new Thickness(active ? 2 : 1, 0, 0, 0);
        return row;
    }

    private static void AddAction(StackPanel panel, TreeRow row, Icons.Kind kind, string title, Action onClick)
    {
        var button = new Button
        {
            Content = new TextBlock
            {
                Text = Icons.Glyph(kind),
                FontFamily = new FontFamily(Themes.IconFontUri),
                FontSize = 11,
                Foreground = Themes.TokenBrush("dim"),
            },
            Width = 23,
            Height = 23,
            Padding = default,
            CornerRadius = new CornerRadius(6),
            Background = Themes.TokenBrush("sf2"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
        };
        ToolTip.SetTip(button, title);
        button.Click += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
        row.AddActionButton(button);
        panel.Children.Add(button);
    }

    private Button MakeFooterButton(string label, Action onClick)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        content.Children.Add(new TextBlock
        {
            Text = Icons.Glyph(Icons.Kind.Plus),
            FontFamily = new FontFamily(Themes.IconFontUri),
            FontSize = 11,
            Foreground = Themes.TokenBrush("tx"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        content.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = Themes.TokenBrush("tx"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var button = new Button
        {
            Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            Padding = new Thickness(7, 7),
            Background = Themes.TokenBrush("sf2"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
        };
        button.Click += (_, _) => onClick();
        _footerButtons.Add(button);
        return button;
    }

    private static Control FieldLabel(string text, bool required = false)
    {
        var label = new TextBlock { FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Themes.TokenBrush("dim") };
        var inlines = new InlineCollection();
        inlines.Add(new Run(text));
        if (required)
        {
            inlines.Add(new Run(" *") { Foreground = Themes.TokenBrush("err") });
        }

        label.Inlines = inlines;
        return label;
    }

    // ── DnD узлов дерева (единый pointer-движок, SPEC §1.7) ──

    private void OnRowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not TreeRow row || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (IsInsideButton(e.Source))
        {
            return;
        }

        _pressedRow = row;
        _dragStart = e.GetPosition(this);
        _dragActive = false;
        _dropTargetId = null;
        e.Pointer.Capture(this);
    }

    private void OnTreePointerMoved(object? sender, PointerEventArgs e)
    {
        if (_pressedRow is null)
        {
            return;
        }

        var pos = e.GetPosition(this);
        if (!_dragActive && Math.Sqrt(Math.Pow(pos.X - _dragStart.X, 2) + Math.Pow(pos.Y - _dragStart.Y, 2)) >= DragThreshold)
        {
            _dragActive = true;
        }

        if (!_dragActive)
        {
            return;
        }

        var target = RowAt(pos);
        _dropTargetId = target?.Node.Id ?? "root";
        SetDropHint(target);
    }

    private void OnTreePointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var row = _pressedRow;
        var dragActive = _dragActive;
        var sourceId = row?.Node.Id;
        var targetId = _dropTargetId;
        _pressedRow = null;
        _dragActive = false;
        _dropTargetId = null;
        SetDropHint(null);
        e.Pointer.Capture(null);

        if (row is null || sourceId is null)
        {
            return;
        }

        if (dragActive)
        {
            DropNode(sourceId, targetId ?? "root");
            return;
        }

        if (row.IsFolder)
        {
            ToggleFold(row.Node.Id);
        }
        else
        {
            OpenQuest(row.Node.Id);
        }
    }

    private TreeRow? RowAt(Point point)
    {
        foreach (var row in _rows)
        {
            var origin = row.TranslatePoint(new Point(0, 0), this);
            if (origin is null)
            {
                continue;
            }

            var bounds = new Rect(origin.Value, row.Bounds.Size);
            if (bounds.Contains(point))
            {
                return row;
            }
        }

        return null;
    }

    private void SetDropHint(TreeRow? row)
    {
        if (_hintRow is not null && !ReferenceEquals(_hintRow, row))
        {
            _hintRow.BorderBrush = _hintRow.IsActive ? Themes.TokenBrush("acc") : Brushes.Transparent;
        }

        _hintRow = row;
        if (row is not null)
        {
            row.BorderBrush = Themes.TokenBrush("acc");
            row.BorderThickness = new Thickness(1.5);
        }
    }

    private static bool IsInsideButton(object? source)
    {
        if (source is Button)
        {
            return true;
        }

        if (source is Visual visual)
        {
            foreach (var ancestor in visual.GetVisualAncestors())
            {
                if (ancestor is Button)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private sealed record SortItem(string Key, string Label)
    {
        public override string ToString() => Label;
    }
}
