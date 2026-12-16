using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace CubQuestsFromScratch.UI.Shells;

/// <summary>
/// Содержимое составной кнопки/вкладки: визуально набор TextBlock/иконок,
/// ToString() возвращает читаемую подпись (для тестов и доступности).
/// </summary>
public sealed class ShellLabel : StackPanel
{
    public ShellLabel()
    {
        Orientation = Orientation.Horizontal;
        Spacing = 6;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public string Text { get; init; } = "";

    public override string ToString() => Text;
}
