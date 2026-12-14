using Avalonia;
using Avalonia.Controls;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>
/// Одиночный блок (.blk.s): шапка (метка + сводка) и, у текстовых тегов, текст.
/// padding 11px 12px (th + 8px); верхний паз при flatTop.
/// </summary>
public class BlockSimple : BlockBase
{
    private readonly Border _content;
    private readonly TextBlock _text;

    public BlockSimple() : base(container: false)
    {
        SetControlsMargin(new Thickness(0, -4, 0, 0));

        var header = BuildLabelRow(chevron: false, out _, out _, out _, out _);
        _text = BuildBodyText();

        var stack = new StackPanel();
        stack.Children.Add(header);
        stack.Children.Add(_text);

        _content = new Border
        {
            Padding = new Thickness(12, 11, 12, 17),
            Child = stack,
        };
        ContentRoot.Children.Add(_content);
    }

    protected override void UpdatePadding()
    {
        if (_content is null)
        {
            return;
        }

        _content.Padding = new Thickness(12, 11, 12, Options.Metrics().Th + 8);
    }
}
