using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using CubQuestsFromScratch.UI;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Сервис модальных окон (html openModal/openPrompt/openConfirm/closeModal):
/// скрин, диалог, кнопка «✕»; для prompt — input с Name="modalInput".
/// </summary>
public sealed class DialogService : IDialogService
{
    private sealed class ModalState
    {
        public Control Scrim = new Border();
        public Border Dialog = new Border();
        public StackPanel Content = new StackPanel();
        public Action? OnClose;
    }

    private ModalState? _state;

    public Control? CurrentDialog => _state?.Dialog;

    public event Action? StateChanged;

    public void ShowPrompt(string title, string value, string okLabel, Action<string> onOk)
    {
        var panel = new StackPanel { Spacing = 10 };

        var input = new TextBox { Name = "modalInput", Text = value };
        panel.Children.Add(input);

        var foot = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
        };
        var cancel = new Button { Content = "Отмена" };
        cancel.Click += (_, _) => Close();
        var ok = new Button { Content = okLabel };
        ok.Click += (_, _) =>
        {
            Close();
            onOk(input.Text ?? "");
        };
        foot.Children.Add(cancel);
        foot.Children.Add(ok);
        panel.Children.Add(foot);

        Show(panel, null, title);
        FocusInput();
    }

    public void ShowConfirm(string title, string text, string okLabel, Action onOk)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock { Text = text });
        var foot = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 8, 0, 0),
        };
        var cancel = new Button { Content = "Отмена" };
        cancel.Click += (_, _) => Close();
        var ok = new Button { Content = okLabel };
        ok.Click += (_, _) =>
        {
            Close();
            onOk();
        };
        foot.Children.Add(cancel);
        foot.Children.Add(ok);
        panel.Children.Add(foot);

        Show(panel, null, title);
    }

    public void ShowCustom(string title, bool wide, Func<Control> build, Action? onClose = null)
    {
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(build());
        Show(panel, onClose, title);
    }

    public void Close()
    {
        if (_state is null)
        {
            return;
        }

        _state = null;
        StateChanged?.Invoke();
    }

    public void SetContent(Control content)
    {
        if (_state is null)
        {
            return;
        }

        _state.Content.Children.Clear();
        _state.Content.Children.Add(content);
    }

    private void Show(StackPanel panel, Action? onClose, string title)
    {
        var state = new ModalState();
        state.Scrim = new Border
        {
            Background = Themes.TokenBrush("scrim"),
        };
        state.Dialog = new Border
        {
            Background = Themes.TokenBrush("sf"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20),
        };

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 15,
            FontWeight = FontWeight.Bold,
        });
        var close = new Button { Content = "✕" };
        close.Click += (_, _) => Close();
        header.Children.Add(close);

        var dialogContent = new StackPanel();
        dialogContent.Children.Add(header);
        dialogContent.Children.Add(panel);

        state.Dialog.Child = dialogContent;
        var root = new StackPanel();
        root.Children.Add(state.Scrim);
        state.Dialog.Margin = new Thickness(40);
        root.Children.Add(state.Dialog);
        state.Content = panel;
        state.OnClose = onClose;
        _state = state;
        StateChanged?.Invoke();
    }

    private void FocusInput()
    {
        if (_state is null)
        {
            return;
        }

        var input = LogicalExtensions.GetLogicalDescendants(_state.Dialog)
            .OfType<TextBox>()
            .FirstOrDefault(b => b.Name == "modalInput");
        if (input is not null)
        {
            input.SelectAll();
            input.Focus();
        }
    }
}
