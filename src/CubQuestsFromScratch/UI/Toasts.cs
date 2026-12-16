using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CubQuestsFromScratch.UI;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Сервис тостов (html toast): div.toast, через 4.2 сек отваливается,
/// максимум 3 тоста; действие — кнопка с меткой сообщения.
/// </summary>
public sealed class ToastService : IToastService
{
    private readonly List<Control> _visuals = new();
    private readonly List<DispatcherTimer> _timers = new();

    public IReadOnlyList<Control> Visuals => _visuals;

    public event Action? Changed;

    public void ShowToast(ToastMessage message)
    {
        var border = new Border
        {
            Background = Themes.TokenBrush("sf3"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 14),
            MaxWidth = 460,
        };
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 11 };
        panel.Children.Add(new TextBlock
        {
            Text = message.Message,
            FontSize = 13,
            FontWeight = FontWeight.Bold,
        });
        if (message.ActionLabel is { } label)
        {
            var button = new Button { Content = label };
            button.Click += (_, _) => message.Action?.Invoke();
            panel.Children.Add(button);
        }

        border.Child = panel;
        _visuals.Add(border);
        while (_visuals.Count > 3)
        {
            _visuals.RemoveAt(0);
        }

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(4200) };
        timer.Tick += (_, _) =>
        {
            _visuals.Remove(border);
            Changed?.Invoke();
        };
        timer.Start();
        _timers.Add(timer);
        Changed?.Invoke();
    }
}
