using System;
using System.Collections.Generic;
using Avalonia;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Выделение блоков холста: клик / ctrl+клик / marquee-рамка по пустому месту (additive с ctrl).
/// Семантика 1:1 из desktop-HTML (#canvas click, #marquee, topSelected).
/// </summary>
public sealed class Selection
{
    /// <summary>Порог начала рамки (HTML: Math.hypot(dx,dy) &lt; 5).</summary>
    public const double MarqueeThreshold = 5;

    private readonly List<string> _ids = new();
    private readonly List<string> _marqueeBase = new();
    private readonly List<string> _marqueeHits = new();

    private Point _marqueeStart;

    public Selection()
    {
        MarqueeRect = default;
    }

    /// <summary>Выбранные id в порядке добавления (последний = sel.id).</summary>
    public IReadOnlyList<string> Ids => _ids;

    /// <summary>Последний выбранный блок (HTML: sel.id).</summary>
    public string? CurrentId => _ids.Count > 0 ? _ids[^1] : null;

    /// <summary>Выбрана шапка квеста (HTML: sel = {type:"quest"}).</summary>
    public bool IsQuestSelected { get; private set; }

    /// <summary>Активна рамка (ЛКМ по пустому месту).</summary>
    public bool MarqueeActive { get; private set; }

    /// <summary>Рамка сдвинута дальше порога.</summary>
    public bool MarqueeMoved { get; private set; }

    /// <summary>Рамка additive (ctrl/meta при старте).</summary>
    public bool MarqueeAdditive { get; private set; }

    /// <summary>Текущий прямоугольник рамки в координатах холста.</summary>
    public Rect MarqueeRect { get; private set; }

    /// <summary>Видимые сейчас выделенные id (во время рамки — предпросмотр попаданий).</summary>
    public IReadOnlyList<string> VisibleIds =>
        MarqueeActive && MarqueeMoved ? _marqueeHits : _ids;

    public event EventHandler? Changed;

    public bool Contains(string id) => _ids.Contains(id);

    /// <summary>Одиночный выбор блока (setSel).</summary>
    public void Set(string id)
    {
        if (_ids.Count == 1 && _ids[0] == id && !IsQuestSelected)
        {
            return;
        }

        _ids.Clear();
        _ids.Add(id);
        IsQuestSelected = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Ctrl+клик: добавить/убрать блок (selIds.add/delete).</summary>
    public void Toggle(string id)
    {
        if (!_ids.Remove(id))
        {
            _ids.Add(id);
        }

        IsQuestSelected = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Клик по блоку: ctrl — переключение, иначе одиночный выбор.</summary>
    public void Click(string id, bool additive)
    {
        if (additive)
        {
            Toggle(id);
        }
        else
        {
            Set(id);
        }
    }

    /// <summary>Выбрать набор id (как после рамки или multi-select).</summary>
    public void SetMany(IEnumerable<string> ids)
    {
        _ids.Clear();
        foreach (var id in ids)
        {
            if (!_ids.Contains(id))
            {
                _ids.Add(id);
            }
        }

        IsQuestSelected = false;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Выбрать шапку квеста (sel = {type:"quest"}), блоки снимаются.</summary>
    public void SelectQuest()
    {
        var changed = _ids.Count > 0 || !IsQuestSelected;
        _ids.Clear();
        IsQuestSelected = true;
        if (changed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Снять выделение (clearSel).</summary>
    public void Clear()
    {
        if (_ids.Count == 0 && !IsQuestSelected)
        {
            return;
        }

        ClearInternal();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>topSelected(): выбранные блоки, не вложенные в другой выбранный блок.</summary>
    public List<string> TopSelected(IEnumerable<QuestBlock> steps)
    {
        var result = new List<string>();
        Walk(steps, insideSelected: false);
        return result;

        void Walk(IEnumerable<QuestBlock> list, bool insideSelected)
        {
            foreach (var node in list)
            {
                var hit = _ids.Contains(node.Id);
                if (hit && !insideSelected)
                {
                    result.Add(node.Id);
                }

                Walk(node.Children, insideSelected || hit);
            }
        }
    }

    /// <summary>Старт рамки по пустому месту (mousedown на #canvasScroll).</summary>
    public void BeginMarquee(Point start, bool additive)
    {
        MarqueeActive = true;
        MarqueeMoved = false;
        MarqueeAdditive = additive;
        _marqueeStart = start;
        MarqueeRect = new Rect(start.X, start.Y, 0, 0);
        _marqueeBase.Clear();
        _marqueeBase.AddRange(_ids);
        _marqueeHits.Clear();
    }

    /// <summary>Движение рамки; true — порог 5px пройден и прямоугольник обновлён.</summary>
    public bool UpdateMarquee(Point current)
    {
        if (!MarqueeActive)
        {
            return false;
        }

        var dx = current.X - _marqueeStart.X;
        var dy = current.Y - _marqueeStart.Y;
        if (!MarqueeMoved && Math.Sqrt(dx * dx + dy * dy) < MarqueeThreshold)
        {
            return false;
        }

        MarqueeMoved = true;
        MarqueeRect = new Rect(
            Math.Min(_marqueeStart.X, current.X),
            Math.Min(_marqueeStart.Y, current.Y),
            Math.Abs(dx),
            Math.Abs(dy));
        return true;
    }

    /// <summary>Пересчёт попаданий рамки: пересечение прямоугольников с учётом additive.</summary>
    public void UpdateHits(IEnumerable<(string Id, Rect Bounds)> blocks)
    {
        if (!MarqueeActive || !MarqueeMoved)
        {
            return;
        }

        _marqueeHits.Clear();
        if (MarqueeAdditive)
        {
            _marqueeHits.AddRange(_marqueeBase);
        }

        foreach (var (id, bounds) in blocks)
        {
            if (Intersects(MarqueeRect, bounds) && !_marqueeHits.Contains(id))
            {
                _marqueeHits.Add(id);
            }
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Завершение рамки: moved → зафиксировать попадания; без движения и не additive — снять выделение.
    /// Возвращает true, если было движение рамки (click подавляется).
    /// </summary>
    public bool EndMarquee()
    {
        if (!MarqueeActive)
        {
            return false;
        }

        var moved = MarqueeMoved;
        var additive = MarqueeAdditive;
        var hits = new List<string>(_marqueeHits);
        MarqueeActive = false;
        MarqueeMoved = false;
        _marqueeBase.Clear();
        _marqueeHits.Clear();

        if (moved)
        {
            _ids.Clear();
            _ids.AddRange(hits);
            IsQuestSelected = false;
        }
        else if (!additive)
        {
            ClearInternal();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return moved;
    }

    /// <summary>Пересечение прямоугольников (HTML: br.left&lt;x2 &amp;&amp; br.right&gt;x1 &amp;&amp; ...).</summary>
    public static bool Intersects(Rect a, Rect b) =>
        a.Left < b.Right && a.Right > b.Left && a.Top < b.Bottom && a.Bottom > b.Top;

    private void ClearInternal()
    {
        _ids.Clear();
        IsQuestSelected = false;
    }
}
