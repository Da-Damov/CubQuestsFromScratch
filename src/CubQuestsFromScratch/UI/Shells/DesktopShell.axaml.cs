using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Shells;

/// <summary>
/// Оболочка ПК: главная (#home) ↔ редактор (#app), топбар, три колонки
/// (дерево, холст, правая панель), модалки/тосты и хоткеи (Ctrl+Z/Y/S, Delete, Esc).
/// </summary>
public partial class DesktopShell : UserControl
{
    private sealed record TemplateOption(string Value, string Label)
    {
        public override string ToString() => Label;
    }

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

    public DesktopShell() : this(new EditorContext())
    {
    }

    public DesktopShell(EditorContext context)
    {
        _context = context;
        InitializeComponent();

        _exportFlow = new ExportFlow(context, this);
        _home = new HomeView(context);
        homeHost.Content = _home;

        _tree = new TreePanel(context);
        treeHost.Content = _tree;

        _canvas = new CanvasView
        {
            Registry = context.Registry,
            NpcRu = NpcRu,
            Zoom = context.Zoom,
        };
        canvasHost.Content = _canvas;

        _palette = new PalettePanel(context);
        _inspector = new InspectorPanel(context);
        _xml = new XmlPanel(context);
        _problems = new ProblemsPanel(context);
        rightBody.Children.Add(_palette);
        rightBody.Children.Add(_inspector);
        rightBody.Children.Add(_xml);
        rightBody.Children.Add(_problems);

        WireCommandBar();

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
        UpdateModal();
        UpdateToasts();
    }

    public EditorContext Context => _context;

    public HomeView Home => _home;

    public TreePanel Tree => _tree;

    public CanvasView Canvas => _canvas;

    public PalettePanel Palette => _palette;

    public InspectorPanel Inspector => _inspector;

    public XmlPanel XmlPanel => _xml;

    public ProblemsPanel Problems => _problems;

    private void WireCommandBar()
    {
        goHomeBtn.Click += (_, _) => GoHome();
        undoBtn.Click += (_, _) => _context.Undo();
        redoBtn.Click += (_, _) => _context.Redo();
        probBtn.Click += (_, _) => ShowRightTab("prob");
        rtabPal.Click += (_, _) => ShowRightTab("pal");
        rtabIns.Click += (_, _) => ShowRightTab("ins");
        rtabXml.Click += (_, _) => ShowRightTab("xml");
        rtabProb.Click += (_, _) => ShowRightTab("prob");
        registryBtn.Click += (_, _) => RegistryViewer.Show(_context);
        themeBtn.Click += (_, _) => _context.ToggleTheme();

        exportBtn.Click += (_, _) => _exportFlow.Show();

        questPropsBtn.Click += (_, _) => _inspector.ShowQuestProps();
        addStepBtn.Click += (_, _) => _inspector.AddStep();
        emptyNewQuestBtn.Click += (_, _) => _tree.CreateQuest(null);
        zoomOutBtn.Click += (_, _) => _context.SpreadZoom(-1);
        zoomInBtn.Click += (_, _) => _context.SpreadZoom(1);

        tplSelect.ItemsSource = new[]
        {
            new TemplateOption("", "Шаблон…"),
            new TemplateOption("killstep", "Убийство"),
            new TemplateOption("collectstep", "Сбор"),
            new TemplateOption("removestep", "Передача"),
            new TemplateOption("craftstep", "Крафт"),
            new TemplateOption("consumestep", "Поедание"),
        };
        tplSelect.SelectedIndex = 0;
        tplSelect.SelectionChanged += (_, _) =>
        {
            if (tplSelect.SelectedItem is not TemplateOption option)
            {
                return;
            }

            if (option.Value.Length == 0)
            {
                return;
            }

            var index = _palette.Entries
                .Select((entry, i) => (entry, i))
                .FirstOrDefault(x => x.entry.Tag == option.Value && !x.entry.IsSystem)
                .i;
            if (_palette.Entries.Count > index && _palette.Entries[index].Tag == option.Value)
            {
                _palette.Insert(index);
            }

            tplSelect.SelectedIndex = 0;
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
        _context.Store.RequestSave();
        _context.Refresh();
    }

    public void ShowRightTab(string tab)
    {
        _context.RightTab = tab;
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
            probBadge2.Text = issues.Count.ToString();
            zoomLbl.Text = (int)Math.Round(_context.Zoom * 100) + "%";
            _canvas.Zoom = _context.Zoom;

            var quest = _context.ActiveQuest;
            _canvas.SetQuest(quest);
            SyncSelection(_context.Selection, _canvas.Selection);

            if (quest is null || project is null)
            {
                crumb.Text = "";
            }
            else
            {
                var parts = new List<string> { project.Name };
                parts.AddRange(ProjectTree.QuestPath(project, quest.Id));
                parts.Add(quest.File);
                crumb.Text = string.Join(" ▸ ", parts);
            }

            emptyCanvas.IsVisible = quest is null;
            canvasHost.IsVisible = quest is not null;

            _palette.IsVisible = _context.RightTab == "pal";
            _inspector.IsVisible = _context.RightTab == "ins";
            _xml.IsVisible = _context.RightTab == "xml";
            _problems.IsVisible = _context.RightTab == "prob";
        }

        UpdateModal();
        UpdateToasts();
    }

    private void OnContextSelectionChanged(object? sender, EventArgs e)
    {
        SyncSelection(_context.Selection, _canvas.Selection);
    }

    private void OnCanvasSelectionChanged(object? sender, EventArgs e)
    {
        if (_selectionSync)
        {
            return;
        }

        if (SameSelection(_canvas.Selection, _context.Selection))
        {
            return;
        }

        var tabChanged = false;
        _selectionSync = true;
        try
        {
            ApplySelection(_canvas.Selection, _context.Selection);
            if (_context.View == "editor" &&
                (_canvas.Selection.IsQuestSelected || _canvas.Selection.CurrentId is { Length: > 0 }))
            {
                if (_context.RightTab != "ins")
                {
                    _context.RightTab = "ins";
                    tabChanged = true;
                }
            }
        }
        finally
        {
            _selectionSync = false;
        }

        if (tabChanged)
        {
            RefreshUI();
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

    private void UpdateModal()
    {
        var dialog = (_context.Dialogs as DialogService)?.CurrentDialog;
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
        border.Child = new TextBlock { Text = message.Message, FontSize = 13, FontWeight = Avalonia.Media.FontWeight.Bold };
        toastStack.Children.Add(border);
        while (toastStack.Children.Count > 3)
        {
            toastStack.Children.RemoveAt(0);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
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
            e.Handled = true;
            if ((_context.Dialogs as DialogService)?.CurrentDialog is not null)
            {
                _context.Dialogs?.Close();
            }
            else if (_context.SheetOpen)
            {
                _context.SheetOpen = false;
                _context.Refresh();
            }
            else
            {
                _context.Selection.Clear();
                _context.Refresh();
            }

            return true;
        }

        if (_context.View != "editor")
        {
            return false;
        }

        var modifiers = e.KeyModifiers;
        var ctrl = (modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        var shift = (modifiers & KeyModifiers.Shift) != 0;
        var inField = IsFieldFocused();

        if (ctrl && e.Key == Key.Z && !inField)
        {
            e.Handled = true;
            if (shift)
            {
                _context.Redo();
            }
            else
            {
                _context.Undo();
            }

            return true;
        }

        if (ctrl && e.Key == Key.Y && !inField)
        {
            e.Handled = true;
            _context.Redo();
            return true;
        }

        if (ctrl && e.Key == Key.S)
        {
            e.Handled = true;
            _context.SaveNow();
            _context.Notify("Сохранено локально");
            return true;
        }

        if (e.Key == Key.Delete && !inField)
        {
            e.Handled = true;
            if (_context.Selection.Ids.Count > 1)
            {
                _inspector.DeleteSelected();
            }
            else if (_context.Selection.CurrentId is { Length: > 0 } blockId)
            {
                _inspector.DeleteBlock(blockId);
            }

            return true;
        }

        return false;
    }

    private bool IsFieldFocused()
    {
        var top = TopLevel.GetTopLevel(this);
        var focused = top?.FocusManager?.GetFocusedElement()
            ?? (VisualRoot as TopLevel)?.FocusManager?.GetFocusedElement();
        return focused is TextBox or ComboBox or ToggleButton or NumericUpDown or AutoCompleteBox;
    }
}
