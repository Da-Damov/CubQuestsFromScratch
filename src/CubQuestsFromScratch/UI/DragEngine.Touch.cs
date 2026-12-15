using System;
using Avalonia;
using Avalonia.Threading;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI;

/// <summary>Результат движения касания (до/после long-press).</summary>
public enum TouchMoveState
{
    None,
    Pending,
    Active,
    Cancelled,
}

/// <summary>
/// Тач-часть единого pointer-движка (mobile startTouchDrag/updateTouchDrop):
/// удержание 320мс, ghost-клон, вибрация 15мс, те же правила плана.
/// </summary>
public sealed partial class DragEngine
{
    /// <summary>Длительность удержания до старта перетаскивания (mobile: 320мс).</summary>
    public const int TouchLongPressMs = 320;

    /// <summary>Движение пальца до старта, отменяющее удержание (mobile: hypot &gt; 10).</summary>
    public const double TouchMoveCancel = 10;

    /// <summary>Вибрация при старте перетаскивания (mobile: navigator.vibrate(15)).</summary>
    public const int TouchVibroMs = 15;

    /// <summary>Подавление тапа после перетаскивания (mobile: 350мс).</summary>
    public const int TouchSuppressClickMs = 350;

    /// <summary>Максимум автоскролла касания за тик (mobile: 14px).</summary>
    public const double TouchAutoScrollMax = 14;

    private DispatcherTimer? _touchTimer;
    private DispatcherTimer? _suppressTimer;
    private bool _touchPending;
    private bool _touchActive;
    private bool _suppressClick;
    private string? _touchPendingId;
    private Point _touchStart;
    private Point _touchCurrent;

    /// <summary>Вибрация (Android-хед подключает платформенный вибратор в скилле 06).</summary>
    public Action<int>? Vibrate { get; set; }

    /// <summary>Удержание завершилось — можно показать ghost и обновить план.</summary>
    public event Action? TouchActivated;

    public bool IsTouchPending => _touchPending;

    public bool IsTouchActive => _touchActive;

    /// <summary>Короткое подавление тапа после тач-перетаскивания.</summary>
    public bool SuppressClick => _suppressClick;

    public string? TouchSourceId => _touchActive || _touchPending
        ? _touchPendingId
        : Context?.Kind == DragSourceKind.Block ? Context.Uid : null;

    /// <summary>Касание блока: запускает таймер long-press 320мс.</summary>
    public bool BeginTouch(string id, Point canvasPosition)
    {
        if (_touchPending || _touchActive)
        {
            return false;
        }

        var quest = _questProvider();
        if (quest is null || QuestTree.Find(quest.Steps, id) is null)
        {
            return false;
        }

        _touchPending = true;
        _touchPendingId = id;
        _touchStart = canvasPosition;
        _touchCurrent = canvasPosition;

        if (_touchTimer is null)
        {
            _touchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(TouchLongPressMs) };
            _touchTimer.Tick += OnTouchLongPress;
        }

        _touchTimer.Stop();
        _touchTimer.Start();
        return true;
    }

    /// <summary>Движение пальца до/во время перетаскивания.</summary>
    public TouchMoveState MoveTouch(Point canvasPosition)
    {
        _touchCurrent = canvasPosition;
        if (_touchPending)
        {
            var dx = canvasPosition.X - _touchStart.X;
            var dy = canvasPosition.Y - _touchStart.Y;
            if (Math.Sqrt(dx * dx + dy * dy) > TouchMoveCancel)
            {
                CancelTouch();
                return TouchMoveState.Cancelled;
            }

            return TouchMoveState.Pending;
        }

        return _touchActive ? TouchMoveState.Active : TouchMoveState.None;
    }

    /// <summary>Завершение касания: drop по плану (правила mobile) с подавлением тапа.</summary>
    public DropOutcome DropTouch()
    {
        var wasActive = _touchActive;
        StopTouchTimer();
        _touchPending = false;
        _touchActive = false;

        if (!wasActive)
        {
            return new DropOutcome();
        }

        BeginSuppressClick();
        var outcome = DropCore(touch: true);
        _touchPendingId = null;
        return outcome;
    }

    /// <summary>Отмена касания (уход пальца до long-press/отмена жеста) без изменений.</summary>
    public void CancelTouch()
    {
        StopTouchTimer();
        _touchPending = false;
        _touchPendingId = null;
        if (_touchActive)
        {
            _touchActive = false;
            Cancel();
        }
    }

    private void OnTouchLongPress(object? sender, EventArgs e)
    {
        StopTouchTimer();
        if (!_touchPending || _touchPendingId is null)
        {
            return;
        }

        var quest = _questProvider();
        if (quest is null || QuestTree.Find(quest.Steps, _touchPendingId) is null)
        {
            CancelTouch();
            return;
        }

        _touchPending = false;
        _touchActive = true;
        Start(new DragContext { Kind = DragSourceKind.Block, Uid = _touchPendingId });
        Vibrate?.Invoke(TouchVibroMs);
        TouchActivated?.Invoke();
    }

    private void StopTouchTimer()
    {
        _touchTimer?.Stop();
    }

    private void BeginSuppressClick()
    {
        _suppressClick = true;
        if (_suppressTimer is null)
        {
            _suppressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(TouchSuppressClickMs) };
            _suppressTimer.Tick += (_, _) =>
            {
                _suppressTimer?.Stop();
                _suppressClick = false;
            };
        }

        _suppressTimer.Stop();
        _suppressTimer.Start();
    }
}
