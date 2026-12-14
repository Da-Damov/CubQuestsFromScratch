using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class ColoredTextEditorTests
{
    [AvaloniaFact]
    public void Text_SyncsPreviewAndGrowsWithoutScroll()
    {
        var editor = new ColoredTextEditor { Width = 340 };
        editor.Measure(new Size(340, double.PositiveInfinity));
        editor.Arrange(new Rect(editor.DesiredSize));
        var initial = editor.Bounds.Height;
        Assert.True(initial >= 122);

        editor.Text = "[FF0000]красный[-]\nвторая строка";
        editor.Measure(new Size(340, double.PositiveInfinity));
        editor.Arrange(new Rect(editor.DesiredSize));

        var runs = editor.Preview.Inlines!.OfType<Run>().ToList();
        Assert.Contains(runs, r => r.Text == "красный" && ((ISolidColorBrush)r.Foreground!).Color == Color.Parse("#FF0000"));
        // внутренний перевод строки + служебный «\n» подложки, как paintText(...) + "\n" в HTML
        Assert.Equal(2, editor.Preview.Inlines!.OfType<LineBreak>().Count());
        Assert.Equal(editor.Text, editor.Input.Text);

        editor.Text = string.Join("\n", Enumerable.Repeat("строка", 24));
        editor.Measure(new Size(340, double.PositiveInfinity));
        editor.Arrange(new Rect(editor.DesiredSize));
        Assert.True(editor.Bounds.Height > initial, "поле не выросло по высоте");
    }

    [AvaloniaFact]
    public void RendersOverlay()
    {
        var editor = new ColoredTextEditor
        {
            Width = 360,
            Text = "Обычный [00B8D4]цветной[-] текст\nВторая строка\n[FFAA00]Ещё цвет[-]",
        };

        var host = new Border
        {
            Background = new SolidColorBrush(Themes.TokenColor("canvas")),
            Padding = new Thickness(16),
            Child = editor,
        };

        var frame = HeadlessRender.Capture(host, 392, 220, "03-editor");
        Assert.True(frame.PixelSize.Width > 0);
    }
}
