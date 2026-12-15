using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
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

    private readonly Dictionary<string, Control> _controlsById = new();
    private readonly Dictionary<Control, string> _idByControl = new();
    private readonly Dictionary<string, QuestBlock> _snapshots = new();

    private readonly TextBlock _hatTitle;
    private readonly StackPanel _chips;

    private Registry? _registry;
    private double _zoom = 1;

    private string? _pressedBlockId;
    private Point _pressStart;
    private bool _pressedAdditive;
    private BlockBase? _hovered;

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
        _overlay = new Canvas { IsHitTestVisible = false };
        _overlay.Children.Add(_marqueeBorder);

        var grid = new Grid();
        grid.Children.Add(column);
        grid.Children.Add(_overlay);
        _canvasBorder.Child = grid;
        _scroll.Content = _canvasBorder;

        Children.Add(_scroll);

        Selection.Changed += (_, _) => ApplySelectionVisuals();
        _canvasBorder.PointerPressed += OnCanvasPointerPressed;
        _canvasBorder.PointerMoved += OnCanvasPointerMoved;
        _canvasBorder.PointerReleased += OnCanvasPointerReleased;
    }

    /// <summary>Выделение блоков холста.</summary>
    public Selection Selection { get; } = new();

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
        RebuildHat(quest);
        SyncBlocks(quest is null ? Enumerable.Empty<QuestBlock>() : quest.Steps, _blockList);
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
    private void SyncBlocks(IEnumerable<QuestBlock> list, Panel host)
    {
        var current = new Dictionary<string, QuestBlock>();
        foreach (var block in list)
        {
            current[block.Id] = block;
        }

        for (var i = host.Children.Count - 1; i >= 0; i--)
        {
            var child = host.Children[i];
            var keep = _idByControl.TryGetValue(child, out var id)
                && current.TryGetValue(id, out var fresh)
                && _snapshots.TryGetValue(id, out var snapshot)
                && Equal(snapshot, fresh);
            if (keep)
            {
                continue;
            }

            host.Children.RemoveAt(i);
            if (_idByControl.Remove(child, out var mapped))
            {
                _controlsById.Remove(mapped);
                _snapshots.Remove(mapped);
            }
        }

        foreach (var block in current.Values)
        {
            if (_snapshots.TryGetValue(block.Id, out var snapshot) && Equal(snapshot, block))
            {
                continue;
            }

            if (CreateBlockControl(block) is { } control)
            {
                host.Children.Add(control);
                RegisterCreated(block, control);
            }
        }

        // Дети контейнеров и мягких блоков синхронизируются в их зонах.
        foreach (var block in current.Values)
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

    private void OnCanvasPointerPressed(object? sender, PointerPressedEventArgs e)
    {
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

        UpdateHover(e.Source as Visual);
    }

    private void OnCanvasPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (Selection.MarqueeActive)
        {
            Selection.EndMarquee();
            UpdateMarqueeVisual();
            e.Pointer.Capture(null);
            e.Handled = true;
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
