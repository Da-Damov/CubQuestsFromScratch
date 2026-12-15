using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>Источник перетаскивания (HTML dragCtx.type).</summary>
public enum DragSourceKind
{
    Palette,
    Block,
    Multi,
    Node,
}

/// <summary>Контекст перетаскивания (HTML dragCtx).</summary>
public sealed class DragContext
{
    public DragSourceKind Kind { get; init; }

    /// <summary>Блок для Kind=Block.</summary>
    public string? Uid { get; init; }

    /// <summary>Блоки для Kind=Multi (topSelected).</summary>
    public IReadOnlyList<string> Uids { get; init; } = Array.Empty<string>();

    /// <summary>Тег для Kind=Palette.</summary>
    public string? Tag { get; init; }

    /// <summary>Системный шаг палитры (Kind=Palette).</summary>
    public bool IsSystem { get; init; }
}

/// <summary>План вставки (HTML dragCtx.plan): список, индекс, родитель.</summary>
public readonly record struct DropPlan(IList<QuestBlock> Arr, int Idx, string? ParentUid);

/// <summary>Линия дропа в координатах холста.</summary>
public readonly record struct DropLine(double Y, double Left, double Width);

/// <summary>Прямоугольник блока в координатах холста (для расчёта плана).</summary>
public sealed record BlockLayout(
    string Id,
    string? ParentUid,
    string Tag,
    bool IsContainer,
    Rect Bounds,
    Rect? BodyBounds = null);

/// <summary>Снимок геометрии холста для DragEngine.</summary>
public sealed class CanvasLayout
{
    public double CanvasWidth { get; init; }
    public double CanvasHeight { get; init; }
    public IReadOnlyList<BlockLayout> Blocks { get; init; } = Array.Empty<BlockLayout>();
}

/// <summary>Итог drop: какие блоки перемещены/выделены и сообщение.</summary>
public sealed class DropOutcome
{
    public bool Moved { get; init; }
    public IReadOnlyList<string> SelectedIds { get; init; } = Array.Empty<string>();
    public string? Message { get; init; }
}

/// <summary>Ссылка на блок в дереве квеста (HTML findIn/findBlk).</summary>
public readonly record struct BlockRef(QuestBlock Node, IList<QuestBlock> Arr, int Idx, QuestBlock? Parent);

/// <summary>Поиск/обход блоков квеста (HTML findBlk/isDesc/topSelected).</summary>
public static class QuestTree
{
    public static BlockRef? Find(IList<QuestBlock> steps, string id)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var node = steps[i];
            if (node.Id == id)
            {
                return new BlockRef(node, steps, i, null);
            }

            var inner = FindIn(node.Children, id, node);
            if (inner is not null)
            {
                return inner;
            }
        }

        return null;
    }

    private static BlockRef? FindIn(IList<QuestBlock> arr, string id, QuestBlock parent)
    {
        for (var i = 0; i < arr.Count; i++)
        {
            var node = arr[i];
            if (node.Id == id)
            {
                return new BlockRef(node, arr, i, parent);
            }

            var inner = FindIn(node.Children, id, node);
            if (inner is not null)
            {
                return inner;
            }
        }

        return null;
    }

    /// <summary>HTML isDesc(a,b): b находится внутри поддерева a.</summary>
    public static bool IsDescendant(IList<QuestBlock> steps, string ancestorId, string candidateId)
    {
        var found = Find(steps, ancestorId);
        return found is not null && FindIn(found.Value.Node.Children, candidateId, found.Value.Node) is not null;
    }

    /// <summary>Обход блоков в глубину (как walkBlk).</summary>
    public static IEnumerable<QuestBlock> Walk(IEnumerable<QuestBlock> roots)
    {
        foreach (var node in roots)
        {
            yield return node;
            foreach (var child in Walk(node.Children))
            {
                yield return child;
            }
        }
    }
}

/// <summary>
/// Единый pointer-движок DnD (SPEC §1.7): план цели, линия дропа, гистерезис 4-6px,
/// автоскролл у краёв, шаги между шагами, mouth/kids-зоны, multi-drag.
/// Логика 1:1 из updateDrop/showLineAt/asTick/drop desktop-HTML.
/// </summary>
public sealed partial class DragEngine
{
    /// <summary>Гистерезис у границы блока (HTML: Math.abs(y-boundary) &lt; 5).</summary>
    public const double HysteresisPx = 5;

    /// <summary>Зона автоскролла у верхнего/нижнего края (HTML: 56px).</summary>
    public const double AutoScrollMargin = 56;

    /// <summary>Коэффициент автоскролла (HTML: *.3).</summary>
    public const double AutoScrollFactor = 0.3;

    /// <summary>Максимум автоскролла за тик (HTML: 16px).</summary>
    public const double AutoScrollMax = 16;

    /// <summary>Высота шапки контейнера (.chead 36px).</summary>
    public const double HeadHeight = BlockGeometry.Head;

    /// <summary>Высота подвала контейнера (.cfoot 20px).</summary>
    public const double FootHeight = BlockGeometry.Foot;

    /// <summary>Отступ «рта» слева (14px).</summary>
    public const double MouthLeft = BlockGeometry.MouthLeft;

    private readonly Func<ProjectNode?> _questProvider;
    private readonly Registry _registry;

    private string? _lastKey;
    private bool _lastAfter;

    public DragEngine(Func<ProjectNode?> questProvider, Registry registry)
    {
        _questProvider = questProvider;
        _registry = registry;
    }

    /// <summary>Текущий контекст перетаскивания (null — не тащим).</summary>
    public DragContext? Context { get; private set; }

    /// <summary>Текущий план вставки.</summary>
    public DropPlan? Plan { get; private set; }

    /// <summary>Линия дропа (null — скрыта, например в mouth-зоне).</summary>
    public DropLine? Line { get; private set; }

    /// <summary>Контейнер, подсвеченный как drop-inside (id или null).</summary>
    public string? DropInsideUid { get; private set; }

    /// <summary>Последнее сообщение (toast).</summary>
    public string? LastMessage { get; private set; }

    /// <summary>Визуал (линия/подсветка) изменился.</summary>
    public event Action? VisualChanged;

    /// <summary>Тост-сообщение (1:1 русские строки HTML).</summary>
    public event Action<string>? Notify;

    /// <summary>Создание узла из палитры (подключается скиллом 05).</summary>
    public Func<string, QuestBlock?>? CreatePaletteNode { get; set; }

    public bool IsActive => Context is not null;

    /// <summary>Начать перетаскивание.</summary>
    public void Start(DragContext context)
    {
        Context = context;
        Plan = null;
        Line = null;
        DropInsideUid = null;
        _lastKey = null;
        _lastAfter = false;
        VisualChanged?.Invoke();
    }

    /// <summary>Отменить перетаскивание без изменений (dragend).</summary>
    public void Cancel()
    {
        Context = null;
        Plan = null;
        Line = null;
        DropInsideUid = null;
        _lastKey = null;
        VisualChanged?.Invoke();
    }

    /// <summary>HTML payloadSteps: все перетаскиваемые — шаги (или палитра с шагом).</summary>
    public bool IsPayloadSteps()
    {
        var ctx = Context;
        var quest = _questProvider();
        if (ctx is null || quest is null)
        {
            return false;
        }

        if (ctx.Kind == DragSourceKind.Palette)
        {
            if (ctx.IsSystem || ctx.Tag is null)
            {
                return false;
            }

            return _registry.Find(ctx.Tag)?.IsStep == true;
        }

        var ids = ctx.Kind == DragSourceKind.Multi
            ? ctx.Uids
            : ctx.Uid is null ? Array.Empty<string>() : new[] { ctx.Uid };
        if (ids.Count == 0)
        {
            return false;
        }

        foreach (var id in ids)
        {
            var found = QuestTree.Find(quest.Steps, id);
            if (found is null || _registry.Find(found.Value.Node.Tag)?.IsStep != true)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Пересчёт цели по позиции указателя в координатах холста.
    /// Линия дропа в промежутках не скачет (держится прошлый план).
    /// </summary>
    public void Update(CanvasLayout layout, double x, double y)
    {
        var quest = _questProvider();
        var ctx = Context;
        if (quest is null || ctx is null)
        {
            return;
        }

        if (IsPayloadSteps())
        {
            UpdateStepsPlan(layout, quest, y);
            VisualChanged?.Invoke();
            return;
        }

        var zone = ResolveZone(layout, x, y);
        if (zone is null)
        {
            // в промежутках держим прошлый план — линия не скачет, подсветка снимается
            if (DropInsideUid is not null)
            {
                DropInsideUid = null;
                VisualChanged?.Invoke();
            }

            return;
        }

        if (zone.Value.Kind == ZoneKind.Body)
        {
            var parent = QuestTree.Find(quest.Steps, zone.Value.Uid!);
            if (parent is null)
            {
                return;
            }

            Plan = new DropPlan(parent.Value.Node.Children, parent.Value.Node.Children.Count, parent.Value.Node.Id);
            DropInsideUid = parent.Value.Node.Id;
            Line = null;
            VisualChanged?.Invoke();
            return;
        }

        var tf = QuestTree.Find(quest.Steps, zone.Value.Uid!);
        if (tf is null)
        {
            return;
        }

        var rect = zone.Value.Rect;
        var boundary = rect.Top + rect.Height / 2;
        bool after;
        if (_lastKey == tf.Value.Node.Id && Math.Abs(y - boundary) < HysteresisPx)
        {
            after = _lastAfter;
        }
        else
        {
            after = y >= boundary;
        }

        _lastKey = tf.Value.Node.Id;
        _lastAfter = after;

        var idx = tf.Value.Idx + (after ? 1 : 0);
        var parentUid = tf.Value.Parent is not null ? tf.Value.Parent.Id : null;
        Plan = new DropPlan(tf.Value.Arr, idx, parentUid);
        DropInsideUid = null;

        if (idx < tf.Value.Arr.Count)
        {
            var next = FindLayout(layout, tf.Value.Arr[idx].Id);
            if (next is not null)
            {
                Line = new DropLine(next.Bounds.Top - 3, next.Bounds.Left, next.Bounds.Width);
            }
        }
        else if (tf.Value.Arr.Count > 0)
        {
            var last = FindLayout(layout, tf.Value.Arr[^1].Id);
            if (last is not null)
            {
                Line = new DropLine(last.Bounds.Bottom + 4, last.Bounds.Left, last.Bounds.Width);
            }
        }

        VisualChanged?.Invoke();
    }

    private void UpdateStepsPlan(CanvasLayout layout, ProjectNode quest, double y)
    {
        var els = new List<Rect>();
        foreach (var step in quest.Steps)
        {
            if (FindLayout(layout, step.Id) is { } block)
            {
                els.Add(block.Bounds);
            }
        }

        var idx = els.Count;
        for (var i = 0; i < els.Count; i++)
        {
            if (y < els[i].Top + els[i].Height / 2)
            {
                idx = i;
                break;
            }
        }

        Plan = new DropPlan(quest.Steps, idx, null);
        DropInsideUid = null;

        if (idx < els.Count)
        {
            Line = new DropLine(els[idx].Top - 4, 0, layout.CanvasWidth);
        }
        else if (els.Count > 0)
        {
            Line = new DropLine(els[^1].Bottom + 6, 0, layout.CanvasWidth);
        }
        else
        {
            Line = new DropLine(10, 0, layout.CanvasWidth);
        }

        VisualChanged?.Invoke();
    }

    /// <summary>Применить drop по текущему плану (HTML drop для pal/blk/multi).</summary>
    public DropOutcome Drop() => DropCore(touch: false);

    private DropOutcome DropCore(bool touch)
    {
        var ctx = Context;
        var plan = Plan;
        Context = null;
        Plan = null;
        Line = null;
        DropInsideUid = null;
        _lastKey = null;
        VisualChanged?.Invoke();

        var outcome = new DropOutcome();
        var quest = _questProvider();
        if (ctx is null || plan is null || quest is null)
        {
            return outcome;
        }

        var steps = quest.Steps;

        bool Check(string tag, string? parentUid)
        {
            var tagDef = _registry.Find(tag);
            if (tagDef?.IsStep == true)
            {
                return parentUid is null;
            }

            if (parentUid is null)
            {
                return false;
            }

            var parentFound = QuestTree.Find(steps, parentUid);
            return parentFound is not null
                && _registry.Find(parentFound.Value.Node.Tag)?.Allowed.Contains(tag) == true;
        }

        if (ctx.Kind == DragSourceKind.Palette)
        {
            var tag = ctx.Tag ?? "";
            if (ctx.IsSystem)
            {
                Message("Системные шаги добавляются кликом в палитре");
                return outcome;
            }

            if (!Check(tag, plan.Value.ParentUid))
            {
                var isStep = _registry.Find(tag)?.IsStep == true;
                Message(plan.Value.ParentUid is null && isStep
                    ? "Шаги живут на верхнем уровне квеста"
                    : $"Нельзя вложить <{tag}> сюда");
                return outcome;
            }

            if (CreatePaletteNode is null)
            {
                return outcome;
            }

            var node = CreatePaletteNode(tag);
            if (node is null)
            {
                return outcome;
            }

            var arr = plan.Value.Arr;
            arr.Insert(Math.Min(plan.Value.Idx, arr.Count), node);
            return new DropOutcome { Moved = true, SelectedIds = new[] { node.Id } };
        }

        var uids = ctx.Kind == DragSourceKind.Multi
            ? ctx.Uids
            : ctx.Uid is null ? Array.Empty<string>() : new[] { ctx.Uid };

        foreach (var id in uids)
        {
            var found = QuestTree.Find(steps, id);
            if (found is null)
            {
                return outcome;
            }

            if (plan.Value.ParentUid is string parentUid
                && (parentUid == id || QuestTree.IsDescendant(steps, id, parentUid)))
            {
                Message("Нельзя вложить блок в самого себя");
                return outcome;
            }

            if (!Check(found.Value.Node.Tag, plan.Value.ParentUid))
            {
                if (touch && plan.Value.ParentUid is null
                    && _registry.Find(found.Value.Node.Tag)?.IsStep != true)
                {
                    Message("Этот блок — только внутрь контейнера");
                }
                else
                {
                    Message($"Нельзя вложить <{found.Value.Node.Tag}> сюда");
                }

                return outcome;
            }
        }

        if (uids.Count == 1)
        {
            var f0 = QuestTree.Find(steps, uids[0]);
            if (f0 is not null
                && ReferenceEquals(plan.Value.Arr, f0.Value.Arr)
                && (plan.Value.Idx == f0.Value.Idx || plan.Value.Idx == f0.Value.Idx + 1))
            {
                return outcome;
            }
        }

        var nodes = new List<QuestBlock>();
        foreach (var id in uids)
        {
            var found = QuestTree.Find(steps, id);
            if (found is null)
            {
                return outcome;
            }

            nodes.Add(found.Value.Node);
        }

        var originalIdx = plan.Value.Idx;
        var sameArrAsSingle = false;
        for (var i = 0; i < uids.Count; i++)
        {
            var found = QuestTree.Find(steps, uids[i]);
            if (found is null)
            {
                continue;
            }

            if (uids.Count == 1 && ReferenceEquals(found.Value.Arr, plan.Value.Arr))
            {
                sameArrAsSingle = true;
                if (touch && found.Value.Idx < originalIdx)
                {
                    originalIdx--;
                }
            }

            found.Value.Arr.RemoveAt(found.Value.Idx);
        }

        var target = plan.Value.Arr;
        var ins = Math.Min(sameArrAsSingle ? originalIdx : plan.Value.Idx, target.Count);
        foreach (var node in nodes)
        {
            target.Insert(ins++, node);
        }

        if (touch)
        {
            Message("Перемещено");
        }
        else if (nodes.Count > 1)
        {
            Message($"Перемещено блоков: {nodes.Count}");
        }

        return new DropOutcome
        {
            Moved = true,
            SelectedIds = nodes.Select(n => n.Id).ToList(),
            Message = LastMessage,
        };
    }

    /// <summary>Автоскролл: дельта прокрутки для указателя (HTML asTick).</summary>
    public static double ScrollDelta(double pointerY, double viewportTop, double viewportBottom) =>
        ScrollDelta(pointerY, viewportTop, viewportBottom, AutoScrollMax);

    /// <summary>Автоскролл касания: как ScrollDelta, но шаг 14px (mobile asTick).</summary>
    public static double TouchScrollDelta(double pointerY, double viewportTop, double viewportBottom) =>
        ScrollDelta(pointerY, viewportTop, viewportBottom, TouchAutoScrollMax);

    private static double ScrollDelta(double pointerY, double viewportTop, double viewportBottom, double max)
    {
        if (pointerY < viewportTop + AutoScrollMargin)
        {
            return -Math.Min(max, (viewportTop + AutoScrollMargin - pointerY) * AutoScrollFactor);
        }

        if (pointerY > viewportBottom - AutoScrollMargin)
        {
            return Math.Min(max, (pointerY - (viewportBottom - AutoScrollMargin)) * AutoScrollFactor);
        }

        return 0;
    }

    private void Message(string text)
    {
        LastMessage = text;
        Notify?.Invoke(text);
    }

    private enum ZoneKind
    {
        Block,
        Body,
    }

    private readonly record struct Zone(ZoneKind Kind, string Uid, Rect Rect);

    private Zone? ResolveZone(CanvasLayout layout, double x, double y)
    {
        var point = new Point(x, y);
        // Обходим в обратном порядке (глубокие/нижние блоки поверх родителей).
        for (var i = layout.Blocks.Count - 1; i >= 0; i--)
        {
            var block = layout.Blocks[i];
            if (!block.Bounds.Contains(point))
            {
                continue;
            }

            if (block.BodyBounds is { } body && body.Contains(point))
            {
                return new Zone(ZoneKind.Body, block.Id, body);
            }

            if (block.IsContainer)
            {
                var head = new Rect(block.Bounds.X, block.Bounds.Y, block.Bounds.Width, HeadHeight);
                var foot = new Rect(
                    block.Bounds.X,
                    block.Bounds.Bottom - FootHeight,
                    block.Bounds.Width,
                    FootHeight);
                if (head.Contains(point))
                {
                    return new Zone(ZoneKind.Block, block.Id, head);
                }

                if (foot.Contains(point))
                {
                    return new Zone(ZoneKind.Block, block.Id, foot);
                }
            }

            return new Zone(ZoneKind.Block, block.Id, block.Bounds);
        }

        return null;
    }

    private static BlockLayout? FindLayout(CanvasLayout layout, string id) =>
        layout.Blocks.FirstOrDefault(b => b.Id == id);
}
