using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>Информация карточки проекта на главной (html renderHome).</summary>
public sealed record HomeCardInfo(
    string Name,
    IReadOnlyList<string> Preview,
    int QuestCount,
    int FolderCount,
    long? Modified);

/// <summary>Главная: карточки проектов, поиск/сортировки, «＋ Новый проект».</summary>
public sealed class HomeView : UserControl
{
    private readonly EditorContext _context;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _body;
    private readonly List<HomeCardInfo> _cards = new();
    private bool _syncing;
    private bool _mobile;

    public HomeView() : this(new EditorContext())
    {
    }

    public HomeView(EditorContext context) : this(context, false)
    {
    }

    public HomeView(EditorContext context, bool mobile)
    {
        _context = context;
        _mobile = mobile;

        _body = new StackPanel
        {
            Margin = new Thickness(10),
            Spacing = 10,
        };
        _scroll = new ScrollViewer { Content = _body };
        Content = _scroll;

        _context.Changed += OnContextChanged;

        Rebuild();
    }

    public bool MobileLayout
    {
        get => _mobile;
        set
        {
            if (_mobile != value)
            {
                _mobile = value;
                Rebuild();
            }
        }
    }

    public EditorContext Context => _context;

    public IReadOnlyList<HomeCardInfo> Cards => _cards;

    private void OnContextChanged() => Rebuild();

    private void Rebuild()
    {
        _cards.Clear();
        _body.Children.Clear();
        _syncing = true;
        try
        {
            BuildHeader();
            BuildTools();
            var projects = ListProjects();

            if (projects.Count == 0)
            {
                if (!string.IsNullOrWhiteSpace(_context.HomeQuery))
                {
                    _body.Children.Add(new TextBlock
                    {
                        Text = "Ничего не найдено по «" + _context.HomeQuery.Trim() + "»",
                        Margin = new Thickness(0, 12, 0, 6),
                    });
                }

                return;
            }

            var grid = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var project in projects)
            {
                var card = BuildCard(project);
                _cards.Add(card);
                var view = BuildCard(card);
                view.Margin = new Thickness(0, 0, 10, 10);
                grid.Children.Add(view);
            }

            _body.Children.Add(grid);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void BuildHeader()
    {
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 4, 0, 6),
        };
        header.Children.Add(new TextBlock
        {
            Text = "Проекты",
            FontSize = 22,
            FontWeight = FontWeight.Bold,
        });
        var count = _context.Data.Projects.Count;
        header.Children.Add(new TextBlock
        {
            Text = count + " " + ProjectTree.Plural(count, "проект", "проекта", "проектов"),
            FontSize = 12.5,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 3),
        });
        _body.Children.Add(header);
    }

    private void BuildTools()
    {
        var tools = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 0, 0, 8),
        };

        var search = new TextBox
        {
            Name = "homeQ",
            PlaceholderText = "Поиск проекта…",
            Text = _context.HomeQuery,
            Width = 240,
            Margin = new Thickness(0, 0, 8, 6),
        };
        search.TextChanged += (_, _) =>
        {
            if (_syncing)
            {
                return;
            }

            var next = search.Text ?? "";
            if (string.Equals(next, _context.HomeQuery, StringComparison.Ordinal))
            {
                return;
            }

            _context.HomeQuery = next;
            Rebuild();
        };

        var sort = new ComboBox
        {
            Name = "homeSort",
            ItemsSource = _mobile
                ? new[] { "Недавние", "Имя", "Квесты" }
                : new[] { "Сначала недавние", "По имени", "По числу квестов" },
            SelectedIndex = _context.HomeSort switch { "name" => 1, "quests" => 2, _ => 0 },
            MinWidth = 150,
            Margin = new Thickness(0, 0, 8, 6),
        };
        sort.SelectionChanged += (_, _) =>
        {
            if (_syncing)
            {
                return;
            }

            var next = sort.SelectedIndex switch { 1 => "name", 2 => "quests", _ => "recent" };
            if (string.Equals(next, _context.HomeSort, StringComparison.Ordinal))
            {
                return;
            }

            _context.HomeSort = next;
            Rebuild();
        };

        var registry = new Button
        {
            Content = _mobile ? "⚙" : "Реестр XML",
            Margin = new Thickness(0, 0, 6, 6),
            MinWidth = _mobile ? 44 : 0,
            MinHeight = _mobile ? 44 : 0,
        };
        if (_mobile)
        {
            ToolTip.SetTip(registry, "Реестр тегов");
        }
        registry.Click += (_, _) => RegistryViewer.Show(_context);

        var theme = new Button
        {
            Content = "◐",
            Margin = new Thickness(0, 0, 6, 6),
            MinWidth = _mobile ? 44 : 0,
            MinHeight = _mobile ? 44 : 0,
        };
        ToolTip.SetTip(theme, "Сменить тему");
        theme.Click += (_, _) => _context.ToggleTheme();

        tools.Children.Add(search);
        tools.Children.Add(sort);
        tools.Children.Add(registry);
        tools.Children.Add(theme);
        tools.Children.Add(MakeNewProjectButton());
        _body.Children.Add(tools);
    }

    private Button MakeNewProjectButton()
    {
        var button = new Button
        {
            Content = _mobile ? "＋ Новый" : "＋ Новый проект",
            Margin = new Thickness(0, 0, 0, 6),
            MinHeight = _mobile ? 44 : 0,
        };
        button.Classes.Add("primary");
        button.Click += (_, _) => RequestNewProject();
        return button;
    }

    public void RequestNewProject()
    {
        if (_context.Dialogs is null)
        {
            return;
        }

        _context.Dialogs.ShowPrompt("Название проекта", "Мой набор квестов", "Создать", v =>
        {
            var name = (v ?? "").Trim();
            if (name.Length == 0)
            {
                return;
            }

            CreateProject(name);
        });
    }

    public Project CreateProject(string name)
    {
        var project = new Project
        {
            Id = BlockId.New(),
            Name = name.Trim(),
            Modified = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Tree = new List<ProjectNode>(),
        };
        _context.Data.Projects.Add(project);
        _context.Pid = project.Id;
        _context.Qid = "";
        _context.Selection.Clear();
        _context.Store.ResetHistory();
        _context.View = "editor";
        _context.MobileTab = "tree";
        _context.SheetOpen = false;
        _context.Store.RequestSave();
        _context.Refresh();
        _context.Notify("Проект создан — добавь первый квест");
        return project;
    }

    private List<Project> ListProjects()
    {
        var list = _context.Data.Projects;
        var query = _context.HomeQuery.Trim().ToLowerInvariant();
        var result = list.Where(p => query.Length == 0 || p.Name.ToLowerInvariant().Contains(query)).ToList();
        if (_context.HomeSort == "name")
        {
            result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
        }
        else if (_context.HomeSort == "quests")
        {
            result.Sort((a, b) => QuestCount(b).CompareTo(QuestCount(a)));
        }
        else
        {
            result.Sort((a, b) => b.Modified.CompareTo(a.Modified));
        }

        return result;
    }

    private static int QuestCount(Project project) => ProjectTree.AllQuests(project.Tree).Count;

    private static int FolderCount(Project project) => ProjectTree.CountFolders(project.Tree);

    private HomeCardInfo BuildCard(Project project)
    {
        var lines = new List<string>();
        CollectPreview(project.Tree, 0, lines);
        if (lines.Count == 0)
        {
            lines.Add("Пустой проект");
        }
        else if (HasMore(project.Tree))
        {
            lines.Add("…");
        }

        return new HomeCardInfo(
            project.Name,
            lines,
            QuestCount(project),
            FolderCount(project),
            project.Modified > 0 ? project.Modified : null);
    }

    private static bool HasMore(IEnumerable<ProjectNode> tree)
    {
        var count = 0;
        foreach (var node in tree)
        {
            count++;
            if (node.Children.Count > 0)
            {
                count += HasMore(node.Children) ? 1 : 0;
            }
        }

        return count > 4;
    }

    private static void CollectPreview(IEnumerable<ProjectNode> nodes, int depth, List<string> lines)
    {
        if (depth > 4 || lines.Count >= 4)
        {
            return;
        }

        foreach (var node in nodes)
        {
            if (node.IsFolder)
            {
                lines.Add("▾ " + node.Name);
                CollectPreview(node.Children, depth + 1, lines);
            }
            else
            {
                lines.Add("· " + node.Title);
            }

            if (lines.Count >= 4)
            {
                return;
            }
        }
    }

    private Control BuildCard(HomeCardInfo card)
    {
        var box = new Border
        {
            Background = Themes.TokenBrush("sf2"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10),
        };
        var stack = new StackPanel { Spacing = 6 };
        foreach (var line in card.Preview)
        {
            stack.Children.Add(new TextBlock
            {
                Text = line,
                FontSize = 12,
            });
        }

        var name = new TextBlock
        {
            Text = card.Name,
            FontSize = 14,
            FontWeight = FontWeight.Bold,
        };
        var questLabel = card.QuestCount + " " + ProjectTree.Plural(card.QuestCount, "квест", "квеста", "квестов");
        var folderLabel = card.FolderCount + " " + ProjectTree.Plural(card.FolderCount, "папка", "папки", "папок");
        var modified = card.Modified is null ? "Изменён: —" : "Изменён: " + FormatDate(card.Modified.Value);
        var meta1 = new TextBlock { Text = $"{questLabel} · {folderLabel}" };
        var meta2 = new TextBlock { Text = modified };
        stack.Children.Add(name);
        stack.Children.Add(meta1);
        stack.Children.Add(meta2);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var openButton = new Button { Content = "Открыть", MinHeight = _mobile ? 44 : 0 };
        openButton.Click += (_, _) => OpenProject(card.Name);
        var renameButton = new Button { Content = "✎", MinWidth = _mobile ? 44 : 0, MinHeight = _mobile ? 44 : 0 };
        renameButton.Click += (_, _) => RenameProject(card.Name);
        var dupButton = new Button { Content = "⧉", MinWidth = _mobile ? 44 : 0, MinHeight = _mobile ? 44 : 0 };
        dupButton.Click += (_, _) => DuplicateProject(card.Name);
        var deleteButton = new Button { Content = "✕", MinWidth = _mobile ? 44 : 0, MinHeight = _mobile ? 44 : 0 };
        deleteButton.Click += (_, _) => DeleteProject(card.Name);
        actions.Children.Add(openButton);
        actions.Children.Add(renameButton);
        actions.Children.Add(dupButton);
        actions.Children.Add(deleteButton);
        stack.Children.Add(actions);

        box.Child = stack;
        return box;
    }

    public void OpenProject(string name)
    {
        var project = _context.Data.Projects.FirstOrDefault(p => p.Name == name);
        if (project is null)
        {
            return;
        }

        _context.Pid = project.Id;
        var quest = ProjectTree.AllQuests(project.Tree).FirstOrDefault()?.Quest;
        _context.Qid = quest?.Id ?? "";
        _context.Selection.Clear();
        _context.Store.ResetHistory();
        _context.View = "editor";
        _context.MobileTab = "canvas";
        _context.SheetOpen = false;
        _context.Store.RequestSave();
        _context.Refresh();
    }

    public void RenameProject(string name)
    {
        if (_context.Dialogs is null)
        {
            return;
        }

        var project = _context.Data.Projects.FirstOrDefault(p => p.Name == name);
        if (project is null)
        {
            return;
        }

        _context.Dialogs.ShowPrompt("Имя проекта", project.Name, "Сохранить", v =>
        {
            var trimmed = v?.Trim();
            if (!string.IsNullOrEmpty(trimmed) && trimmed != project.Name)
            {
                project.Name = trimmed;
                project.Modified = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                _context.Store.RequestSave();
                _context.Refresh();
            }
        });
    }

    public void DuplicateProject(string name)
    {
        var project = _context.Data.Projects.FirstOrDefault(p => p.Name == name);
        if (project is null)
        {
            return;
        }

        var copy = new Project
        {
            Id = BlockId.New(),
            Name = project.Name + " (копия)",
            Modified = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Tree = project.Tree.Select(CloneProjectNode).ToList(),
        };
        _context.Data.Projects.Add(copy);
        _context.Store.RequestSave();
        _context.Refresh();
        _context.Notify("Проект продублирован");
    }

    public void DeleteProject(string name)
    {
        if (_context.Dialogs is null)
        {
            return;
        }

        var project = _context.Data.Projects.FirstOrDefault(p => p.Name == name);
        if (project is null)
        {
            return;
        }

        _context.Dialogs.ShowConfirm("Удалить проект", $"«{project.Name}» и все его квесты будут удалены.", "Удалить", () => DeleteProjectCore(project));
    }

    private void DeleteProjectCore(Project project)
    {
        var list = _context.Data.Projects;
        var index = list.IndexOf(project);
        _context.LastDeletedProject = project;
        _context.LastDeletedProjectIndex = index;
        list.RemoveAt(index);
        if (list.Count == 0)
        {
            list.Add(new Project { Id = BlockId.New(), Name = "My project", Modified = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Tree = new List<ProjectNode>() });
        }

        if (_context.Pid == project.Id)
        {
            var first = list.FirstOrDefault();
            _context.Pid = first?.Id ?? "";
            var quest = first is null ? null : ProjectTree.AllQuests(first.Tree).FirstOrDefault()?.Quest;
            _context.Qid = quest?.Id ?? "";
        }

        _context.Store.RequestSave();
        _context.Refresh();
        _context.Notify("Проект удалён", "Отменить", UndoDeleteProject);
    }

    public void UndoDeleteProject()
    {
        if (_context.LastDeletedProject is not { } project)
        {
            return;
        }

        var list = _context.Data.Projects;
        list.Insert(Math.Min(_context.LastDeletedProjectIndex, list.Count), project);
        _context.LastDeletedProject = null;
        _context.Store.RequestSave();
        _context.Refresh();
    }

    private static ProjectNode CloneProjectNode(ProjectNode node)
    {
        if (node.IsFolder)
        {
            return new ProjectNode
            {
                Id = BlockId.New(),
                Type = ProjectNode.FolderType,
                Name = node.Name,
                Children = node.Children.Select(CloneProjectNode).ToList(),
            };
        }

        var gate = node.Gate is null
            ? null
            : new QuestGate { Quest = node.Gate.Quest, Step = node.Gate.Step };
        return ProjectNode.Quest(node.File, node.Title, node.Npc, node.Steps.Select(CloneBlock).ToList(), gate, node.Daily);
    }

    private static QuestBlock CloneBlock(QuestBlock block)
    {
        var copy = new QuestBlock
        {
            Id = BlockId.New(),
            Tag = block.Tag,
            Attrs = new Dictionary<string, string>(block.Attrs, StringComparer.Ordinal),
            Text = block.Text ?? "",
            Children = block.Children.Select(CloneBlock).ToList(),
        };
        return copy;
    }

    private static string FormatDate(long ts)
    {
        var dt = DateTimeOffset.FromUnixTimeMilliseconds(ts).UtcDateTime;
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        return dt.ToString("d", culture) + " · " + dt.ToString("HH:mm", culture);
    }
}
