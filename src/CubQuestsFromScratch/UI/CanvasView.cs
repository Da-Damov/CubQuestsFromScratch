using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI.Controls;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Холст квеста: шапка (hat) с чипами, список блоков, canvas-tail.
/// Рендер инкрементальный (SPEC §1.9): управляемые блоки переиспользуются,
/// пересобираются только затронутые ветки блоков.
/// Разметка соответствует renderCanvas() + hat/chips из desktop-HTML.
/// </summary>
public class CanvasView : Panel
{
    private const double CanvasWidth = 740;
    private const double CanvasFontSize = 13;

    private readonly ScrollViewer _scroll;
    private readonly Border _canvasBorder;
    private readonly Border _hat;
    private readonly StackPanel _blockList;
    private readonly Border _tail;
    private readonly Canvas _overlay;
    private readonly Border _marqueeBorder;
    private readonly Border _dropLine;
    private readonly Canvas _touchLayer;

    private readonly Dictionary<string, Control> _controlsById = new();
    private readonly Dictionary<Control, string> _idByControl = new();
    private readonly Dictionary<string, QuestBlock> _snapshots = new();

    private readonly TextBlock _hatTitle;
    private readonly StackPanel _chips;

    private Registry? _registry;
    private double _zoom = 1;

    private ProjectNode? _quest;
    private DragEngine? _drag;

    private string? _pressedBlockId;
    private Point _pressStart;
    private bool _pressedAdditive;
    private BlockBase? _hovered;

    private bool _dragActive;
    private Point _lastDragCanvas;
    private Point _lastDragViewport;
    private DispatcherTimer? _autoScrollTimer;
    private readonly List<BlockBase> _draggingControls = new();

    private Control? _touchGhost;
    private BlockBase? _touchSource;
    private IPointer? _touchPointer;
    private Point _touchStartViewport;
    private Point _touchLastCanvas;
    private Point _touchLastViewport;
    private Point _touchGhostOffset;
    private bool _touchDown;
    private string? _touchBlockId;

    public CanvasView()
    {
        _scroll = new ScrollViewer();
        _canvasBorder = new Border { Width = CanvasWidth, Background = Themes.TokenBrush("canvas") };

        _hat = new Border
        {
            Background = Themes.TokenBrush("sf"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(12, 15),
        };

        _hatTitle = new TextBlock { FontSize = 16, FontWeight = FontWeight.Bold };
        _chips = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        var hatChild = new StackPanel();
        hatChild.Children.Add(_hatTitle);
        hatChild.Children.Add(_chips);
        _hat.Child = hatChild;

        _blockList = new StackPanel();
        _tail = new Border { Height = 56 };

        var column = new StackPanel();
        column.Children.Add(_hat);
        column.Children.Add(_blockList);
        column.Children.Add(_tail);

        _marqueeBorder = new Border
        {
            BorderBrush = Themes.TokenBrush("acc"),
            BorderThickness = new Thickness(1.5),
            Background = WithAlpha(Themes.TokenColor("acc"), 0.12),
            CornerRadius = new CornerRadius(4),
            IsHitTestVisible = false,
            IsVisible = false,
        };
        _dropLine = new Border
        {
            Height = 3,
            Background = Themes.TokenBrush("acc"),
            CornerRadius = new CornerRadius(2),
            IsHitTestVisible = false,
            IsVisible = false,
        };
        _overlay = new Canvas { IsHitTestVisible = false };
        _overlay.Children.Add(_dropLine);
        _overlay.Children.Add(_marqueeBorder);

        var grid = new Grid();
        grid.Children.Add(column);
        grid.Children.Add(_overlay);
        _canvasBorder.Child = grid;
        _scroll.Content = _canvasBorder;
        _touchLayer = new Canvas { IsHitTestVisible = false };

        Children.Add(_scroll);
        Children.Add(_touchLayer);

        Selection.Changed += (_, _) => ApplySelectionVisuals();
        _canvasBorder.PointerPressed += OnCanvasPointerPressed;
        _canvasBorder.PointerMoved += OnCanvasPointerMoved;
        _canvasBorder.PointerReleased += OnCanvasPointerReleased;
    }

    /// <summary>Выделение блоков холста.</summary>
    public Selection Selection { get; } = new();

    /// <summary>Движок DnD (единый pointer-движок, SPEC §1.7).</summary>
    public DragEngine Drag
    {
        get
        {
            if (_drag is null)
            {
                _drag = new DragEngine(() => _quest, Registry);
                _drag.TouchActivated += OnTouchActivated;
            }

            return _drag;
        }
    }

    /// <summary>Ghost-клон тач-перетаскивания (для проверки в тестах).</summary>
    public Control? TouchGhost => _touchGhost;

    /// <summary>Реестр тегов (data/registry.xml).</summary>
    public Registry Registry
    {
        get => _registry ??= Registry.Load(DataPaths.Registry);
        set => _registry = value;
    }

    /// <summary>Решатель русского имени NPC (словарь npcs).</summary>
    public Func<string, string>? NpcRu { get; set; }

    /// <summary>Блоки верхнего уровня (для хоста и тестов).</summary>
    public IReadOnlyList<Control> RootBlocks => _blockList.Children.ToList();

    /// <summary>Заголовок шапки квеста.</summary>
    public string HatTitle => _hatTitle.Text ?? "";

    /// <summary>Тексты чипов шапки.</summary>
    public IReadOnlyList<string> Chips =>
        _chips.Children.OfType<Border>().Select(b => (b.Child as TextBlock)?.Text ?? "").ToList();

    /// <summary>Высота canvas-tail (56px).</summary>
    public double TailHeight => _tail.Height;

    /// <summary>Zoom: font-size блоков = 13 * zoom (геометрия не меняется).</summary>
    public double Zoom
    {
        get => _zoom;
        set
        {
            _zoom = value;
            var size = CanvasFontSize * value;
            foreach (var control in _controlsById.Values.OfType<BlockBase>())
            {
                control.BaseFontSize = size;
            }
        }
    }

    /// <summary>Устанавливает квест; перерисовывает hat и список блоков.</summary>
    public void SetQuest(ProjectNode? quest)
    {
        _quest = quest;
        RebuildHat(quest);
        SyncBlocks(quest is null ? Enumerable.Empty<QuestBlock>() : quest.Steps, _blockList);
        ApplySelectionVisuals();
    }

    private void RebuildHat(ProjectNode? quest)
    {
        _hatTitle.Text = quest?.Title ?? "";
        _chips.Children.Clear();
        if (quest is null)
        {
            return;
        }

        AddChip((NpcRu ?? (static s => s))(quest.Npc));
        AddChip(quest.File);
        AddChip($"{quest.Steps.Count} шагов");
        if (quest.Daily)
        {
            AddChip("daily");
        }

        if (quest.Gate?.Quest is string gateQuest && gateQuest.Length > 0)
        {
            AddChip("после «" + gateQuest + "»");
        }
    }

    private void AddChip(string text)
    {
        _chips.Children.Add(new Border
        {
            Background = Themes.TokenBrush("sf2"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(8, 2, 8, 2),
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11,
                Foreground = Themes.TokenBrush("dim"),
            },
        });
    }

    /// <summary>
    /// Синхронизация списка блоков: управляемые блоки переиспользуются,
    /// новые/изменённые создаются, удалённые убираются из хоста.
    /// </summary>
    private void SyncBlocks(IEnumerable<QuestBlock> source, Panel host)
    {
        var list = source as IList<QuestBlock> ?? source.ToList();
        var current = new HashSet<string>();
        foreach (var block in list)
        {
            current.Add(block.Id);
        }

        for (var i = host.Children.Count - 1; i >= 0; i--)
        {
            var child = host.Children[i];
            var keep = _idByControl.TryGetValue(child, out var id)
                && current.Contains(id)
                && _snapshots.TryGetValue(id, out var snapshot)
                && list.First(b => b.Id == id) is { } fresh
                && Equal(snapshot, fresh);
            if (keep)
            {
                continue;
            }

            host.Children.RemoveAt(i);
            UnregisterTree(child);
        }

        foreach (var block in list)
        {
            if (_snapshots.TryGetValue(block.Id, out var snapshot)
                && Equal(snapshot, block)
                && _controlsById.TryGetValue(block.Id, out var existing)
                && host.Children.Contains(existing))
            {
                continue;
            }

            if (CreateBlockControl(block) is { } control)
            {
                host.Children.Add(control);
                RegisterCreated(block, control);
            }
        }

        // Порядок контролов должен совпадать с порядком модели (для DnD/переноса).
        var ordered = new List<Control>();
        foreach (var block in list)
        {
            if (_controlsById.TryGetValue(block.Id, out var control))
            {
                ordered.Add(control);
            }
        }

        for (var i = 0; i < ordered.Count; i++)
        {
            var child = ordered[i];
            var index = -1;
            for (var j = 0; j < host.Children.Count; j++)
            {
                if (ReferenceEquals(host.Children[j], child))
                {
                    index = j;
                    break;
                }
            }

            if (index < 0)
            {
                host.Children.Insert(i, child);
            }
            else if (index != i)
            {
                host.Children.RemoveAt(index);
                host.Children.Insert(i, child);
            }
        }

        // Дети контейнеров и мягких блоков синхронизируются в их зонах.
        foreach (var block in list)
        {
            if (!_controlsById.TryGetValue(block.Id, out var control))
            {
                continue;
            }

            switch (control)
            {
                case BlockContainer container:
                    SyncBlocks(block.Children, container.Body);
                    break;
                case BlockSoft soft:
                    SyncBlocks(block.Children, soft.Kids);
                    break;
            }
        }
    }

    private void UnregisterTree(Control control)
    {
        if (_idByControl.Remove(control, out var id)
            && _controlsById.TryGetValue(id, out var mapped)
            && ReferenceEquals(mapped, control))
        {
            _controlsById.Remove(id);
            _snapshots.Remove(id);
        }

        var host = control switch
        {
            BlockContainer container => (Panel)container.Body,
            BlockSoft soft => soft.Kids,
            _ => null,
        };
        if (host is null)
        {
            return;
        }

        foreach (var child in host.Children.ToList())
        {
            UnregisterTree(child);
        }
    }

    private void OnCanvasPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch)
        {
            OnTouchPressed(e);
            return;
        }

        if (!e.GetCurrentPoint(_canvasBorder).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.Source is not Visual source)
        {
            return;
        }

        if (FindAncestor<Button>(source) is not null)
        {
            return;
        }

        var additive = (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;
        var position = e.GetPosition(_canvasBorder);
        var block = FindAncestor<BlockBase>(source);
        if (block is not null && _idByControl.TryGetValue(block, out var id))
        {
            _pressedBlockId = id;
            _pressStart = position;
            _pressedAdditive = additive;
            e.Pointer.Capture(_canvasBorder);
            e.Handled = true;
            return;
        }

        Selection.BeginMarquee(position, additive);
        e.Pointer.Capture(_canvasBorder);
        e.Handled = true;
    }

    private void OnCanvasPointerMoved(object? sender, PointerEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch)
        {
            OnTouchMoved(e);
            return;
        }

        var position = e.GetPosition(_canvasBorder);
        if (Selection.MarqueeActive)
        {
            if (Selection.UpdateMarquee(position))
            {
                UpdateMarqueeVisual();
                Selection.UpdateHits(BlockRects());
            }

            e.Handled = true;
            return;
        }

        if (_dragActive)
        {
            _lastDragCanvas = position;
            _lastDragViewport = e.GetPosition(_scroll);
            UpdateDrag(position);
            e.Handled = true;
            return;
        }

        if (_pressedBlockId is not null && Distance(position, _pressStart) > 5)
        {
            StartDrag(_pressedBlockId);
            if (_dragActive)
            {
                _lastDragCanvas = position;
                _lastDragViewport = e.GetPosition(_scroll);
                UpdateDrag(position);
            }

            e.Handled = true;
            return;
        }

        UpdateHover(e.Source as Visual);
    }

    private void OnCanvasPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.Pointer.Type == PointerType.Touch || _touchDown)
        {
            OnTouchReleased(e);
            return;
        }

        if (Selection.MarqueeActive)
        {
            Selection.EndMarquee();
            UpdateMarqueeVisual();
            e.Pointer.Capture(null);
            e.Handled = true;
            return;
        }

        if (_dragActive)
        {
            var outcome = Drag.Drop();
            EndDrag();
            e.Pointer.Capture(null);
            e.Handled = true;
            ApplyDropOutcome(outcome);
            return;
        }

        if (_pressedBlockId is not null)
        {
            var id = _pressedBlockId;
            var additive = _pressedAdditive;
            _pressedBlockId = null;
            e.Pointer.Capture(null);
            var position = e.GetPosition(_canvasBorder);
            if (Distance(position, _pressStart) <= 5)
            {
                Selection.Click(id, additive);
            }

            e.Handled = true;
        }
    }

    private void OnTouchPressed(PointerPressedEventArgs e)
    {
        if (e.Source is not Visual source || FindAncestor<Button>(source) is not null)
        {
            return;
        }

        _touchPointer = e.Pointer;
        _touchStartViewport = e.GetPosition(this);
        _touchLastViewport = _touchStartViewport;
        _touchLastCanvas = e.GetPosition(_canvasBorder);
        _touchBlockId = null;
        _touchSource = null;

        var block = FindAncestor<BlockBase>(source);
        if (block is not null && _idByControl.TryGetValue(block, out var id))
        {
            if (!Drag.BeginTouch(id, _touchLastCanvas))
            {
                return;
            }

            _touchDown = true;
            _touchBlockId = id;
            _touchSource = block;
            return;
        }

        if (block is null)
        {
            _touchDown = true;
        }
    }

    private void OnTouchMoved(PointerEventArgs e)
    {
        if (!_touchDown && !Drag.IsTouchActive)
        {
            return;
        }

        _touchPointer = e.Pointer;
        _touchLastViewport = e.GetPosition(this);
        _touchLastCanvas = e.GetPosition(_canvasBorder);

        if (Drag.IsTouchPending)
        {
            if (Drag.MoveTouch(_touchLastCanvas) == TouchMoveState.Cancelled)
            {
                _touchDown = false;
                _touchBlockId = null;
                _touchSource = null;
            }

            return;
        }

        if (Drag.IsTouchActive)
        {
            e.Handled = true;
            MoveTouchGhost(_touchLastViewport);
            Drag.Update(BuildLayout(), _touchLastCanvas.X, _touchLastCanvas.Y);
            ApplyDropVisuals();
        }
    }

    private void OnTouchReleased(PointerReleasedEventArgs e)
    {
        if (!_touchDown)
        {
            return;
        }

        var blockId = _touchBlockId;
        var wasActive = Drag.IsTouchActive;
        var movedFar = Distance(e.GetPosition(this), _touchStartViewport) > DragEngine.TouchMoveCancel;
        _touchDown = false;
        _touchBlockId = null;
        _touchPointer = null;
        e.Pointer.Capture(null);

        if (wasActive)
        {
            var outcome = Drag.DropTouch();
            EndTouchVisuals();
            e.Handled = true;
            ApplyDropOutcome(outcome);
            return;
        }

        _touchSource = null;

        if (Drag.IsTouchPending)
        {
            Drag.CancelTouch();
        }

        if (!movedFar && !Drag.SuppressClick)
        {
            if (blockId is not null)
            {
                Selection.Set(blockId);
            }
            else
            {
                Selection.Clear();
            }
        }

        e.Handled = true;
    }

    private void OnTouchActivated()
    {
        if (!_touchDown || _touchBlockId is null || _quest is null || _touchSource is null)
        {
            Drag.CancelTouch();
            return;
        }

        var node = QuestTree.Find(_quest.Steps, _touchBlockId);
        if (node is null)
        {
            Drag.CancelTouch();
            return;
        }

        var sourcePos = _touchSource.TranslatePoint(new Point(0, 0), this) ?? default;
        _touchGhostOffset = new Point(_touchStartViewport.X - sourcePos.X, _touchStartViewport.Y - sourcePos.Y);
        if (BlockFactory.Create(node.Value.Node, Registry, NpcRu) is { } clone)
        {
            clone.Width = _touchSource.Bounds.Width;
            clone.Margin = new Thickness(0);
            clone.Opacity = 0.92;
            clone.RenderTransform = new ScaleTransform(0.94, 0.94);
            clone.RenderTransformOrigin = RelativePoint.TopLeft;
            clone.IsHitTestVisible = false;
            Canvas.SetLeft(clone, sourcePos.X);
            Canvas.SetTop(clone, sourcePos.Y);
            _touchLayer.Children.Add(clone);
            _touchGhost = clone;
        }

        _touchSource.Opacity = 0.35;
        _touchPointer?.Capture(_canvasBorder);
        EnsureAutoScrollTimer();
        Drag.Update(BuildLayout(), _touchLastCanvas.X, _touchLastCanvas.Y);
        ApplyDropVisuals();
    }

    private void MoveTouchGhost(Point viewportPosition)
    {
        if (_touchGhost is null)
        {
            return;
        }

        Canvas.SetLeft(_touchGhost, viewportPosition.X - _touchGhostOffset.X);
        Canvas.SetTop(_touchGhost, viewportPosition.Y - _touchGhostOffset.Y);
    }

    private void EndTouchVisuals()
    {
        if (_touchGhost is not null)
        {
            _touchLayer.Children.Remove(_touchGhost);
            _touchGhost = null;
        }

        if (_touchSource is not null)
        {
            _touchSource.Opacity = 1;
            _touchSource = null;
        }

        EndDrag();
    }

    private void StartDrag(string id)
    {
        _pressedBlockId = null;
        var steps = _quest?.Steps ?? new List<QuestBlock>();
        DragContext context;
        if (Selection.Contains(id) && Selection.Ids.Count > 1)
        {
            var uids = Selection.TopSelected(steps);
            if (uids.Count == 0)
            {
                uids = new List<string> { id };
            }

            context = new DragContext { Kind = DragSourceKind.Multi, Uids = uids };
        }
        else
        {
            context = new DragContext { Kind = DragSourceKind.Block, Uid = id };
        }

        _dragActive = true;
        _draggingControls.Clear();
        var ids = context.Kind == DragSourceKind.Multi ? Selection.Ids : new[] { id };
        foreach (var selectedId in ids)
        {
            if (_controlsById.TryGetValue(selectedId, out var control) && control is BlockBase block)
            {
                block.Opacity = 0.35;
                _draggingControls.Add(block);
            }
        }

        Drag.Start(context);
        EnsureAutoScrollTimer();
    }

    private void UpdateDrag(Point canvasPosition)
    {
        if (!_dragActive || _quest is null)
        {
            return;
        }

        Drag.Update(BuildLayout(), canvasPosition.X, canvasPosition.Y);
        ApplyDropVisuals();
    }

    private void ApplyDropOutcome(DropOutcome outcome)
    {
        if (_quest is null)
        {
            return;
        }

        if (outcome.Moved)
        {
            SetQuest(_quest);
            if (outcome.SelectedIds.Count > 0)
            {
                Selection.SetMany(outcome.SelectedIds);
            }
            else
            {
                Selection.Clear();
            }
        }
    }

    private void EndDrag()
    {
        _dragActive = false;
        _autoScrollTimer?.Stop();
        foreach (var control in _draggingControls)
        {
            control.Opacity = 1;
        }

        _draggingControls.Clear();
        _dropLine.IsVisible = false;
        foreach (var control in _controlsById.Values)
        {
            switch (control)
            {
                case BlockContainer container:
                    container.SetDropInside(false);
                    break;
                case BlockSoft soft:
                    soft.SetDropInside(false);
                    break;
            }
        }
    }

    private void ApplyDropVisuals()
    {
        var line = Drag.Line;
        _dropLine.IsVisible = line is not null;
        if (line is { } l)
        {
            Canvas.SetLeft(_dropLine, l.Left);
            Canvas.SetTop(_dropLine, l.Y - 1.5);
            _dropLine.Width = l.Width;
        }

        var insideId = Drag.DropInsideUid;
        foreach (var (id, control) in _controlsById)
        {
            switch (control)
            {
                case BlockContainer container:
                    container.SetDropInside(id == insideId);
                    break;
                case BlockSoft soft:
                    soft.SetDropInside(id == insideId);
                    break;
            }
        }
    }

    private void EnsureAutoScrollTimer()
    {
        if (_autoScrollTimer is null)
        {
            _autoScrollTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _autoScrollTimer.Tick += OnAutoScrollTick;
        }

        if (!_autoScrollTimer.IsEnabled)
        {
            _autoScrollTimer.Start();
        }
    }

    private void OnAutoScrollTick(object? sender, EventArgs e)
    {
        var touchActive = Drag.IsTouchActive;
        if (!_dragActive && !touchActive)
        {
            _autoScrollTimer?.Stop();
            return;
        }

        var viewportHeight = _scroll.Bounds.Height;
        var pointerY = touchActive ? _touchLastViewport.Y : _lastDragViewport.Y;
        var delta = touchActive
            ? DragEngine.TouchScrollDelta(pointerY, 0, viewportHeight)
            : DragEngine.ScrollDelta(pointerY, 0, viewportHeight);
        if (delta == 0)
        {
            return;
        }

        var oldY = _scroll.Offset.Y;
        var max = Math.Max(0, _scroll.Extent.Height - _scroll.Viewport.Height);
        var newY = Math.Clamp(oldY + delta, 0, max);
        if (Math.Abs(newY - oldY) < 0.01)
        {
            return;
        }

        _scroll.Offset = new Vector(_scroll.Offset.X, newY);
        var actual = newY - oldY;
        if (touchActive)
        {
            _touchLastCanvas = new Point(_touchLastCanvas.X, _touchLastCanvas.Y + actual);
            Drag.Update(BuildLayout(), _touchLastCanvas.X, _touchLastCanvas.Y);
            ApplyDropVisuals();
        }
        else
        {
            _lastDragCanvas = new Point(_lastDragCanvas.X, _lastDragCanvas.Y + actual);
            UpdateDrag(_lastDragCanvas);
        }
    }

    private CanvasLayout BuildLayout()
    {
        var blocks = new List<BlockLayout>();
        if (_quest is not null)
        {
            Add(_quest.Steps, null);
        }

        return new CanvasLayout
        {
            CanvasWidth = _canvasBorder.Bounds.Width > 0 ? _canvasBorder.Bounds.Width : CanvasWidth,
            CanvasHeight = _canvasBorder.Bounds.Height,
            Blocks = blocks,
        };

        void Add(IEnumerable<QuestBlock> list, string? parentUid)
        {
            foreach (var node in list)
            {
                if (_controlsById.TryGetValue(node.Id, out var control)
                    && control is BlockBase
                    && RectOf(control) is { } rect)
                {
                    Rect? body = control switch
                    {
                        BlockContainer container when !container.IsCollapsed => RectOf(container.Body),
                        BlockSoft soft => RectOf(soft.Kids),
                        _ => null,
                    };
                    blocks.Add(new BlockLayout(
                        node.Id,
                        parentUid,
                        node.Tag,
                        control is BlockContainer,
                        rect,
                        body));
                }

                Add(node.Children, node.Id);
            }
        }
    }

    private void UpdateHover(Visual? source)
    {
        var block = source is null ? null : FindAncestor<BlockBase>(source);
        if (ReferenceEquals(block, _hovered))
        {
            return;
        }

        if (_hovered is not null)
        {
            _hovered.IsHovered = false;
        }

        _hovered = block;
        if (_hovered is not null)
        {
            _hovered.IsHovered = true;
        }
    }

    private void ApplySelectionVisuals()
    {
        var visible = new HashSet<string>(Selection.VisibleIds);
        foreach (var (id, control) in _controlsById)
        {
            if (control is BlockBase block)
            {
                block.Selected = visible.Contains(id);
            }
        }
    }

    private void UpdateMarqueeVisual()
    {
        var visible = Selection.MarqueeActive && Selection.MarqueeMoved;
        _marqueeBorder.IsVisible = visible;
        if (!visible)
        {
            return;
        }

        var rect = Selection.MarqueeRect;
        Canvas.SetLeft(_marqueeBorder, rect.X);
        Canvas.SetTop(_marqueeBorder, rect.Y);
        _marqueeBorder.Width = rect.Width;
        _marqueeBorder.Height = rect.Height;
    }

    private IEnumerable<(string Id, Rect Bounds)> BlockRects()
    {
        foreach (var (id, control) in _controlsById)
        {
            if (RectOf(control) is { } rect)
            {
                yield return (id, rect);
            }
        }
    }

    private Rect? RectOf(Control control)
    {
        var origin = control.TranslatePoint(new Point(0, 0), _canvasBorder);
        return origin is null ? null : new Rect(origin.Value, control.Bounds.Size);
    }

    private static T? FindAncestor<T>(Visual? visual) where T : Control
    {
        while (visual is not null)
        {
            if (visual is T match)
            {
                return match;
            }

            visual = visual.GetVisualParent();
        }

        return null;
    }

    private static double Distance(Point a, Point b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private static IBrush WithAlpha(Color color, double opacity) =>
        new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * opacity), color.R, color.G, color.B));

    private Control? CreateBlockControl(QuestBlock block) =>
        BlockFactory.Create(block, Registry, NpcRu);

    /// <summary>Регистрирует контрол и созданных фабрикой детей, чтобы они переиспользовались.</summary>
    private void RegisterCreated(QuestBlock block, Control control)
    {
        _controlsById[block.Id] = control;
        _idByControl[control] = block.Id;
        _snapshots[block.Id] = Clone(block);

        var host = control switch
        {
            BlockContainer container => (Panel)container.Body,
            BlockSoft soft => soft.Kids,
            _ => null,
        };
        if (host is null)
        {
            return;
        }

        var childIndex = 0;
        foreach (var child in block.Children)
        {
            if (Registry.Find(child.Tag) is null)
            {
                continue;
            }

            if (childIndex < host.Children.Count)
            {
                RegisterCreated(child, host.Children[childIndex]);
            }

            childIndex++;
        }
    }

    private static QuestBlock Clone(QuestBlock source) => new()
    {
        Id = source.Id,
        Tag = source.Tag,
        Text = source.Text,
        Attrs = new Dictionary<string, string>(source.Attrs),
    };

    private static bool Equal(QuestBlock? x, QuestBlock? y)
    {
        if (ReferenceEquals(x, y))
        {
            return true;
        }

        if (x is null || y is null)
        {
            return false;
        }

        if (x.Tag != y.Tag || x.Text != y.Text || x.Attrs.Count != y.Attrs.Count)
        {
            return false;
        }

        foreach (var pair in x.Attrs)
        {
            if (!y.Attrs.TryGetValue(pair.Key, out var value) || value != pair.Value)
            {
                return false;
            }
        }

        return true;
    }
}
