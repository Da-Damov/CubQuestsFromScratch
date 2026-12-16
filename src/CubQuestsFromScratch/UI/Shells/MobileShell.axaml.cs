using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI.Controls;

namespace CubQuestsFromScratch.UI.Shells;

/// <summary>
/// Мобильная оболочка: главная (#home) ↔ редактор (#app), 5 вкладок (#mnav),
/// шторка свойств (#sheet), selbar и тосты. Тап по блоку только выделяет —
/// свойства открываются кнопкой «⚙ Свойства» или шапкой «Квест».
/// </summary>
public partial class MobileShell : UserControl
{
    private sealed record MoveBlockOption(string? ParentId, int? Index, string Label);

    private readonly EditorContext _context;
    private readonly HomeView _home;
    private readonly TreePanel _tree;
    private readonly CanvasView _canvas;
    private readonly PalettePanel _palette;
    private readonly InspectorPanel _inspector;
    private readonly XmlPanel _xml;
    private readonly ProblemsPanel _problems;
    private readonly ToastService? _toasts;
    private readonly ExportFlow _exportFlow;

    private bool _selectionSync;
    private TopLevel? _hookedTop;
    private DispatcherTimer? _saveTimer;

    public MobileShell() : this(new EditorContext())
    {
    }

    public MobileShell(EditorContext context)
    {
        _context = context;
        InitializeComponent();
        TopLevel.SetAutoSafeAreaPadding(this, true);

        _exportFlow = new ExportFlow(context, this);
        _home = new HomeView(context, mobile: true);
        homeHost.Content = _home;

        _tree = new TreePanel(context);
        treeHost.Content = _tree;
        _tree.QuestOpened += _ =>
        {
            _context.MobileTab = "canvas";
            _context.SheetOpen = false;
            _context.Store.RequestSave();
            _context.Refresh();
        };
        _tree.QuestCreated += _ =>
        {
            _context.MobileTab = "canvas";
            _context.SheetOpen = false;
            _context.Refresh();
        };

        _canvas = new CanvasView
        {
            Registry = context.Registry,
            NpcRu = NpcRu,
            Zoom = context.Zoom,
        };
        canvasHost.Content = _canvas;

        _palette = new PalettePanel(context);
        paletteHost.Content = _palette;
        _inspector = new InspectorPanel(context);
        sheetBody.Content = _inspector;
        _xml = new XmlPanel(context);
        xmlHost.Content = _xml;
        _problems = new ProblemsPanel(context);
        problemsHost.Content = _problems;

        WireEvents();

        _canvas.Selection.Changed += OnCanvasSelectionChanged;
        _context.Selection.Changed += OnContextSelectionChanged;
        _context.Changed += OnContextChanged;

        if (_context.Dialogs is DialogService dialogs)
        {
            dialogs.StateChanged += UpdateModal;
        }

        if (_context.Toasts is ToastService toasts)
        {
            _toasts = toasts;
            _toasts.Changed += UpdateToasts;
        }
        else
        {
            _context.ToastRequested += OnToastRequested;
        }

        RefreshUI();
    }

    public EditorContext Context => _context;

    public HomeView Home => _home;

    public TreePanel Tree => _tree;

    public CanvasView Canvas => _canvas;

    public PalettePanel Palette => _palette;

    public InspectorPanel Inspector => _inspector;

    public XmlPanel XmlPanel => _xml;

    public ProblemsPanel Problems => _problems;

    public bool SheetVisible => sheetRoot.IsVisible;

    public string SheetTitleText => sheetTitle.Text ?? "";

    public Panel SelectionBar => selbarPanel;

    private void WireEvents()
    {
        goHomeBtn.Click += (_, _) => GoHome();
        exportBtn.Click += (_, _) => _exportFlow.Show();
        themeBtn.Click += (_, _) => _context.ToggleTheme();

        tabTreeBtn.Click += (_, _) => GoTab("tree");
        tabCanvasBtn.Click += (_, _) => GoTab("canvas");
        tabBlocksBtn.Click += (_, _) => GoTab("blocks");
        tabXmlBtn.Click += (_, _) => GoTab("xml");
        tabCheckBtn.Click += (_, _) => GoTab("check");

        undoBtn.Click += (_, _) => _context.Undo();
        redoBtn.Click += (_, _) => _context.Redo();
        questPropsBtn.Click += (_, _) => OpenQuestProps();
        addStepBtn.Click += (_, _) => AddStep();
        zoomOutBtn.Click += (_, _) => _context.SpreadZoom(-1);
        zoomInBtn.Click += (_, _) => _context.SpreadZoom(1);
        emptyNewQuestBtn.Click += (_, _) => _tree.CreateQuest(null);

        sheetCloseBtn.Click += (_, _) => CloseSheet();
        sheetScrim.PointerPressed += (_, e) =>
        {
            CloseSheet();
            e.Handled = true;
        };

        modalScrim.PointerPressed += (_, e) =>
        {
            _context.Dialogs?.Close();
            e.Handled = true;
        };
    }

    public void GoHome()
    {
        _context.View = "home";
        _context.Selection.Clear();
        _context.SheetOpen = false;
        _context.Dialogs?.Close();
        _context.Store.RequestSave();
        _context.Refresh();
    }

    public void GoTab(string tab)
    {
        _context.MobileTab = tab;
        _context.SheetOpen = false;
        _context.Refresh();
    }

    public void OpenQuestProps()
    {
        _context.Selection.SelectQuest();
        _context.SheetOpen = true;
        _context.Refresh();
    }

    public bool OpenBlockProps()
    {
        if (_context.Selection.CurrentId is not { Length: > 0 } id)
        {
            return false;
        }

        var quest = _context.ActiveQuest;
        if (quest is null || QuestTree.Find(quest.Steps, id) is null)
        {
            return false;
        }

        _context.SheetOpen = true;
        _context.Refresh();
        return true;
    }

    public bool AddStep()
    {
        if (!_inspector.AddStep())
        {
            return false;
        }

        _context.MobileTab = "canvas";
        _context.SheetOpen = false;
        _context.Refresh();
        return true;
    }

    public void CloseSheet()
    {
        if (!_context.SheetOpen && !sheetRoot.IsVisible)
        {
            return;
        }

        _context.SheetOpen = false;
        _context.Refresh();
    }

    private string NpcRu(string id)
    {
        var npcs = _context.Dictionaries.Get("npcs");
        if (npcs is null)
        {
            return id;
        }

        var rows = npcs.RowsByName(id);
        return rows.Select(r => r.Ru).FirstOrDefault(ru => !string.IsNullOrEmpty(ru)) ?? id;
    }

    private void OnContextChanged()
    {
        MarkSaving();
        RefreshUI();
    }

    private void MarkSaving()
    {
        if (_context.View != "editor")
        {
            return;
        }

        saveInd.Text = "Сохранение…";
        if (_saveTimer is null)
        {
            _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _saveTimer.Tick += (_, _) =>
            {
                _saveTimer?.Stop();
                saveInd.Text = "Сохранено";
            };
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void RefreshUI()
    {
        var home = _context.View == "home";
        homeLayer.IsVisible = home;
        appLayer.IsVisible = !home;

        if (!home)
        {
            var project = _context.ActiveProject;
            projLabel.Text = project?.Name ?? "—";
            undoBtn.IsEnabled = _context.Store.CanUndo;
            redoBtn.IsEnabled = _context.Store.CanRedo;

            var issues = project is null
                ? Array.Empty<ValidationIssue>()
                : _context.Validator.Validate(project);
            probBadge.Text = issues.Count.ToString();

            var quest = _context.ActiveQuest;
            _canvas.Zoom = _context.Zoom;
            _canvas.SetQuest(quest);
            SyncSelection(_context.Selection, _canvas.Selection);

            crumb.Text = BuildCrumb(project, quest);
            emptyCanvas.IsVisible = quest is null;
            canvasHost.IsVisible = quest is not null;

            var tab = _context.MobileTab;
            treePane.IsVisible = tab == "tree";
            canvasPane.IsVisible = tab == "canvas";
            blocksPane.IsVisible = tab == "blocks";
            xmlPane.IsVisible = tab == "xml";
            checkPane.IsVisible = tab == "check";

            UpdateSelbar();
        }

        UpdateSheet();
        UpdateModal();
        UpdateToasts();
    }

    private static string BuildCrumb(Project? project, ProjectNode? quest)
    {
        if (project is null || quest is null)
        {
            return "";
        }

        var parts = new List<string> { project.Name };
        parts.AddRange(ProjectTree.QuestPath(project, quest.Id));
        parts.Add(quest.File);
        return string.Join(" ▸ ", parts);
    }

    private void OnContextSelectionChanged(object? sender, EventArgs e)
    {
        if (_selectionSync)
        {
            return;
        }

        SyncSelection(_context.Selection, _canvas.Selection);
        if (_context.View == "editor")
        {
            UpdateSelbar();
            UpdateSheetHeader();
        }
    }

    private void OnCanvasSelectionChanged(object? sender, EventArgs e)
    {
        if (_selectionSync || SameSelection(_canvas.Selection, _context.Selection))
        {
            return;
        }

        _selectionSync = true;
        try
        {
            ApplySelection(_canvas.Selection, _context.Selection);
        }
        finally
        {
            _selectionSync = false;
        }

        if (_context.View == "editor")
        {
            UpdateSelbar();
            UpdateSheetHeader();
        }
    }

    private void SyncSelection(Selection from, Selection to)
    {
        if (_selectionSync || SameSelection(from, to))
        {
            return;
        }

        _selectionSync = true;
        try
        {
            ApplySelection(from, to);
        }
        finally
        {
            _selectionSync = false;
        }
    }

    private static bool SameSelection(Selection a, Selection b)
    {
        if (a.IsQuestSelected != b.IsQuestSelected)
        {
            return false;
        }

        if (a.Ids.Count != b.Ids.Count)
        {
            return false;
        }

        for (var i = 0; i < a.Ids.Count; i++)
        {
            if (a.Ids[i] != b.Ids[i])
            {
                return false;
            }
        }

        return true;
    }

    private static void ApplySelection(Selection from, Selection to)
    {
        if (from.IsQuestSelected)
        {
            to.SelectQuest();
        }
        else if (from.Ids.Count == 0)
        {
            to.Clear();
        }
        else if (from.Ids.Count == 1)
        {
            to.Set(from.Ids[0]);
        }
        else
        {
            to.SetMany(from.Ids);
        }
    }

    private void UpdateSelbar()
    {
        selbarPanel.Children.Clear();
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            selbar.IsVisible = false;
            return;
        }

        if (_context.Selection.IsQuestSelected)
        {
            selbar.IsVisible = true;
            selbarPanel.Children.Add(new TextBlock
            {
                Text = "Квест",
                FontSize = 12,
                FontWeight = Avalonia.Media.FontWeight.Bold,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
            });
            var props = MakeSelButton("⚙ Свойства", false);
            props.Click += (_, _) => OpenQuestProps();
            selbarPanel.Children.Add(props);
            return;
        }

        var id = _context.Selection.CurrentId;
        if (id is null)
        {
            selbar.IsVisible = false;
            return;
        }

        var found = QuestTree.Find(quest.Steps, id);
        if (found is null)
        {
            selbar.IsVisible = false;
            return;
        }

        var node = found.Value.Node;
        var definition = _context.Registry.Find(node.Tag);
        var system = node.Tag == "step" &&
                     QuestValidator.SystemSteps.Contains(node.Attrs.GetValueOrDefault("id"), StringComparer.Ordinal);

        selbar.IsVisible = true;
        selbarPanel.Children.Add(new TextBlock
        {
            Text = definition?.Ru ?? node.Tag,
            FontSize = 12,
            FontWeight = Avalonia.Media.FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0),
        });

        var open = MakeSelButton("⚙ Свойства", false);
        open.Click += (_, _) => OpenBlockProps();
        selbarPanel.Children.Add(open);

        var up = MakeSelButton("↑", false);
        up.Click += (_, _) => _inspector.ShiftBlock(id, -1);
        selbarPanel.Children.Add(up);

        var down = MakeSelButton("↓", false);
        down.Click += (_, _) => _inspector.ShiftBlock(id, 1);
        selbarPanel.Children.Add(down);

        var move = MakeSelButton("⤴", false);
        move.Click += (_, _) => RequestMoveBlock(id);
        selbarPanel.Children.Add(move);

        var duplicate = MakeSelButton("⧉", system);
        duplicate.Click += (_, _) => _inspector.DuplicateBlock(id);
        selbarPanel.Children.Add(duplicate);

        var delete = MakeSelButton("✕", system);
        delete.Classes.Add("danger");
        delete.Click += (_, _) => _inspector.DeleteBlock(id);
        selbarPanel.Children.Add(delete);
    }

    private static Button MakeSelButton(string content, bool disabled) => new()
    {
        Content = content,
        FontSize = 12,
        Padding = new Thickness(8, 6),
        MinWidth = 44,
        MinHeight = 44,
        Margin = new Thickness(0, 0, 4, 0),
        IsEnabled = !disabled,
    };

    public void RequestMoveBlock(string id)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, id);
        if (quest is null || found is null || _context.Dialogs is null)
        {
            return;
        }

        var node = found.Value.Node;
        var definition = _context.Registry.Find(node.Tag);
        var options = new List<MoveBlockOption>();

        if (definition?.Family == "step")
        {
            for (var i = 0; i < quest.Steps.Count; i++)
            {
                var step = quest.Steps[i];
                if (step.Id == id)
                {
                    continue;
                }

                var stepId = step.Attrs.GetValueOrDefault("id") ?? "";
                options.Add(new MoveBlockOption(null, i, $"Между шагами: позиция {i + 1} ({stepId})"));
            }

            options.Add(new MoveBlockOption(null, quest.Steps.Count, "В самый конец квеста"));
        }

        WalkSkip(quest.Steps, id, current =>
        {
            var currentDef = _context.Registry.Find(current.Tag);
            if (currentDef is null || !currentDef.Allowed.Contains(node.Tag, StringComparer.Ordinal))
            {
                return;
            }

            var summary = BlockSummary.Sum(current, currentDef, NpcRu);
            if (summary.Length > 40)
            {
                summary = summary[..40];
            }

            options.Add(new MoveBlockOption(current.Id, null, $"{currentDef.Ru} · {summary}"));
        });

        if (options.Count == 0)
        {
            _context.Notify("Нет допустимых мест для этого блока");
            return;
        }

        var title = $"⤴ Переместить «{definition?.Ru ?? node.Tag}»";
        _context.Dialogs.ShowCustom(title, false, () =>
        {
            var list = new StackPanel { Spacing = 4 };
            foreach (var option in options)
            {
                var label = option.Label;
                var button = new Button
                {
                    Content = label,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    Padding = new Thickness(10, 8),
                    CornerRadius = new CornerRadius(7),
                    MinHeight = 44,
                };
                button.Click += (_, _) =>
                {
                    _context.Dialogs.Close();
                    MoveBlock(id, option);
                };
                list.Children.Add(button);
            }

            return new ScrollViewer { Content = list, MaxHeight = 340 };
        });
    }

    private void MoveBlock(string id, MoveBlockOption option)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, id);
        if (quest is null || found is null)
        {
            return;
        }

        var block = found.Value.Node;
        _context.Commit(() =>
        {
            found.Value.Arr.RemoveAt(found.Value.Idx);
            if (option.ParentId is null)
            {
                var index = option.Index ?? quest.Steps.Count;
                index = Math.Min(index, quest.Steps.Count);
                quest.Steps.Insert(index, block);
            }
            else
            {
                var parent = QuestTree.Find(quest.Steps, option.ParentId);
                if (parent is not null)
                {
                    parent.Value.Node.Children.Add(block);
                }
                else
                {
                    quest.Steps.Add(block);
                }
            }
        });

        _context.Selection.Set(block.Id);
        _context.MobileTab = "canvas";
        _context.SheetOpen = false;
        _context.Refresh();
        _context.Notify("Перемещено");
    }

    private static void WalkSkip(IEnumerable<QuestBlock> nodes, string skipId, Action<QuestBlock> visit)
    {
        foreach (var node in nodes)
        {
            if (node.Id == skipId)
            {
                continue;
            }

            visit(node);
            WalkSkip(node.Children, skipId, visit);
        }
    }

    private void UpdateSheet()
    {
        var visible = _context.View == "editor" && _context.SheetOpen;
        sheetRoot.IsVisible = visible;
        if (visible)
        {
            UpdateSheetHeader();
        }
    }

    private void UpdateSheetHeader()
    {
        var title = "Свойства";
        if (_context.Selection.IsQuestSelected)
        {
            title = "Квест";
        }
        else if (_context.Selection.CurrentId is { Length: > 0 } id)
        {
            var quest = _context.ActiveQuest;
            var found = quest is null ? null : QuestTree.Find(quest.Steps, id);
            if (found is not null)
            {
                title = _context.Registry.Find(found.Value.Node.Tag)?.Ru ?? "Свойства";
            }
        }

        sheetTitle.Text = title;
    }

    private void UpdateModal()
    {
        var dialog = (_context.Dialogs as DialogService)?.CurrentDialog;
        if (dialog is not null && _context.SheetOpen)
        {
            _context.SheetOpen = false;
            sheetRoot.IsVisible = false;
        }

        modalRoot.IsVisible = dialog is not null;
        if (!ReferenceEquals(modalHost.Content, dialog))
        {
            modalHost.Content = dialog;
        }
    }

    private void UpdateToasts()
    {
        toastStack.Children.Clear();
        if (_toasts is null)
        {
            return;
        }

        foreach (var visual in _toasts.Visuals)
        {
            toastStack.Children.Add(visual);
        }
    }

    private void OnToastRequested(ToastMessage message)
    {
        var border = new Border
        {
            Background = Themes.TokenBrush("sf3"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 14),
        };
        border.Child = new TextBlock
        {
            Text = message.Message,
            FontSize = 13,
            FontWeight = Avalonia.Media.FontWeight.Bold,
        };
        toastStack.Children.Add(border);
        while (toastStack.Children.Count > 3)
        {
            toastStack.Children.RemoveAt(0);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TopLevel.SetAutoSafeAreaPadding(this, true);
        _hookedTop = TopLevel.GetTopLevel(this);
        _hookedTop?.AddHandler(KeyDownEvent, OnKeyDownTunnel, RoutingStrategies.Tunnel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _hookedTop?.RemoveHandler(KeyDownEvent, OnKeyDownTunnel);
        _hookedTop = null;
        _saveTimer?.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnKeyDownTunnel(object? sender, KeyEventArgs e) => HandleKey(e);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        HandleKey(e);
        if (!e.Handled)
        {
            base.OnKeyDown(e);
        }
    }

    public bool HandleKey(KeyEventArgs e)
    {
        if (e.Handled)
        {
            return false;
        }

        if (e.Key == Key.Escape)
        {
            if ((_context.Dialogs as DialogService)?.CurrentDialog is not null)
            {
                _context.Dialogs.Close();
                e.Handled = true;
                return true;
            }

            if (_context.SheetOpen)
            {
                _context.SheetOpen = false;
                _context.Refresh();
                e.Handled = true;
                return true;
            }

            return false;
        }

        if (e.Key == Key.Enter && IsModalInputFocused())
        {
            var dialog = (_context.Dialogs as DialogService)?.CurrentDialog;
            var ok = dialog?.GetLogicalDescendants().OfType<Button>().LastOrDefault();
            if (ok is not null)
            {
                ok.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, ok));
                e.Handled = true;
                return true;
            }
        }

        return false;
    }

    private bool IsModalInputFocused()
    {
        var top = TopLevel.GetTopLevel(this) ?? VisualRoot as TopLevel;
        var focused = top?.FocusManager?.GetFocusedElement();
        return focused is TextBox { Name: "modalInput" };
    }
}
