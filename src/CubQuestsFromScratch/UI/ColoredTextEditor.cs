using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// Поле цветного текста: TextBlock с Inlines позади + прозрачный TextBox поверх
/// (.tawrap/.taback/.tafront). Авто-рост без внутреннего скролла (SPEC §1.6).
/// </summary>
public sealed class ColoredTextEditor : Panel
{
    private const double EditorFontSize = 13;
    private const double EditorLineHeight = EditorFontSize * 1.5;
    private const double EditorMinHeight = 122;
    private const double SelectionAlpha = 0.38;

    private readonly TextBlock _preview;
    private readonly TextBox _input;
    private readonly Border _frame;
    private readonly Grid _stack;

    public ColoredTextEditor()
    {
        MinHeight = EditorMinHeight;

        var mono = ThemeResource<FontFamily>(Themes.MonoFontKey) ?? new FontFamily(Themes.MonoFontUri);

        _preview = new TextBlock
        {
            FontFamily = mono,
            FontSize = EditorFontSize,
            LineHeight = EditorLineHeight,
            TextWrapping = TextWrapping.Wrap,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Top,
        };

        _input = new TextBox
        {
            FontFamily = mono,
            FontSize = EditorFontSize,
            LineHeight = EditorLineHeight,
            TextWrapping = TextWrapping.Wrap,
            AcceptsReturn = true,
            Foreground = Brushes.Transparent,
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = default,
            MinHeight = 0,
            CaretBrush = ThemeBrush("tx"),
            SelectionBrush = new SolidColorBrush(WithAlpha(ThemeColor("acc"), SelectionAlpha)),
            VerticalContentAlignment = VerticalAlignment.Top,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(_input, ScrollBarVisibility.Disabled);
        ScrollViewer.SetHorizontalScrollBarVisibility(_input, ScrollBarVisibility.Disabled);

        _frame = new Border
        {
            Padding = new Thickness(10, 8, 10, 8),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            BorderBrush = ThemeBrush("line"),
            Background = ThemeBrush("sf3"),
        };

        _input.TextChanged += (_, _) => SyncPreview();
        _input.GotFocus += (_, _) => _frame.BorderBrush = ThemeBrush("acc");
        _input.LostFocus += (_, _) => _frame.BorderBrush = ThemeBrush("line");

        _stack = new Grid();
        _stack.Children.Add(_preview);
        _stack.Children.Add(_input);
        _frame.Child = _stack;

        Children.Add(_frame);
        SyncPreview();
    }

    /// <summary>Сырой текст с разметкой [RRGGBB]…[-].</summary>
    public string Text
    {
        get => _input.Text ?? "";
        set
        {
            if (Text == value)
            {
                return;
            }

            _input.Text = value;
            SyncPreview();
        }
    }

    public TextBox Input => _input;

    public TextBlock Preview => _preview;

    public void FocusEditor() => _input.Focus();

    private void SyncPreview()
    {
        // HTML держит в подложке перевод строки — каретка может стоять на пустой последней строке.
        ColoredText.Apply(_preview, Text + "\n");
        _preview.InvalidateMeasure();
        _stack.InvalidateMeasure();
        _frame.InvalidateMeasure();
        InvalidateMeasure();
    }

    private T? ThemeResource<T>(string key) where T : class =>
        this.TryFindResource(key, out var value) ? value as T : null;

    private IBrush ThemeBrush(string cssVar) =>
        this.TryFindResource(key: Themes.KeyOf(cssVar), out var value) && value is IBrush brush
            ? brush
            : new SolidColorBrush(Themes.TokenColor(cssVar));

    private Color ThemeColor(string cssVar) =>
        this.TryFindResource(key: Themes.KeyOf(cssVar), out var value) && value is ISolidColorBrush brush
            ? brush.Color
            : Themes.TokenColor(cssVar);

    private static Color WithAlpha(Color color, double alpha) =>
        Color.FromArgb((byte)Math.Round(alpha * 255), color.R, color.G, color.B);
}
