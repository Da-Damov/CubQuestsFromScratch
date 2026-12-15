using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>
/// Мягкий блок с текстом и детьми (.blk.s.soft): текст и шапка с отступом 12,
/// дети с отступом слева 14 и сверху 8, нижний отступ th + 10.
/// </summary>
public class BlockSoft : BlockBase
{
    private readonly Border _content;
    private readonly StackPanel _kids;
    private readonly TextBlock _text;

    public BlockSoft() : base(container: false)
    {
        SetControlsMargin(new Thickness(0, -4, 0, 0));

        var header = BuildLabelRow(chevron: false, out _, out _, out _, out _);
        _text = BuildBodyText();

        var headerWrap = new Border
        {
            Padding = new Thickness(12, 0, 12, 0),
            Child = header,
        };
        var textWrap = new Border
        {
            Padding = new Thickness(12, 0, 12, 0),
            Child = _text,
        };

        _kids = new StackPanel
        {
            Margin = new Thickness(BlockGeometry.MouthLeft, 8, 0, 0),
        };

        var stack = new StackPanel();
        stack.Children.Add(headerWrap);
        stack.Children.Add(textWrap);
        stack.Children.Add(_kids);

        _content = new Border
        {
            Padding = new Thickness(0, 11, 0, BlockGeometry.Thickness + 10),
            Child = stack,
        };
        ContentRoot.Children.Add(_content);
    }

    /// <summary>Дети мягкого блока (стопка, отступ слева 14).</summary>
    public StackPanel Kids => _kids;

    /// <summary>Подсветка .kids как drop-inside.</summary>
    public void SetDropInside(bool value)
    {
        if (value)
        {
            var c = Themes.TokenColor("acc");
            _kids.Background = new SolidColorBrush(Color.FromArgb((byte)Math.Round(255 * 0.12), c.R, c.G, c.B));
        }
        else
        {
            _kids.Background = null;
        }
    }

    protected override void UpdatePadding()
    {
        if (_content is null)
        {
            return;
        }

        _content.Padding = new Thickness(0, 11, 0, Options.Metrics().Th + 10);
    }
}
