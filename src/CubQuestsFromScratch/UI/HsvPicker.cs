using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Input;

namespace CubQuestsFromScratch.UI;

/// <summary>
/// HSV-пикер по cpickerHTML: sv (132×132), hue-строка (высота 14), hex-ввод и пресеты.
/// Hue сохраняется при s=0 или v=0 (setPick из HTML).
/// </summary>
public sealed class HsvPicker : Panel
{
    public static readonly string[] Presets = { "#FFFFFF", "#000000", "#FF0000", "#00FF00", "#0000FF", "#FFFF00", "#FFAA00", "#00FFFF", "#FF00FF", "#AA00FF", "#FF66CC", "#AAAAAA" };

    public HsvColor Hsv { get; set; }

    public event EventHandler? HsvChanged;

    private const double SvSize = 132;
    private const double HueHeight = 14;
    private const double KnobSize = 14;
    private const double HueKnobSize = 16;

    private readonly Border _svArea;
    private readonly Border _svHue;
    private readonly Border _svKnob;
    private readonly Border _hueArea;
    private readonly Border _hueKnob;
    private readonly TextBox _hex;
    private readonly StackPanel _presets;

    public HsvPicker()
    {
        Hsv = HsvColor.FromHex("#FFAA00");

        var svGrid = new Grid();
        _svArea = new Border
        {
            Width = (int)SvSize,
            Height = (int)SvSize,
            Background = LinearGradient(new (Themes.ParseColor("#000000"), 0.0), (Color.FromArgb(0, 0, 0, 0), 1.0)),
        };
        _svHue = new Border { Background = HorizontalHueBrush(Hsv.H), Width = (int)SvSize, Height = (int)SvSize };
        _svKnob = new Border
        {
            Width = (int)KnobSize,
            Height = (int)KnobSize,
            Background = Solid(HsvColor.ToHex(Hsv)),
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1),
        };
        svGrid.Children.Add(_svHue);
        svGrid.Children.Add(_svKnob);
        _svArea.Child = svGrid;

        _hueArea = new Border
        {
            Height = (int)HueHeight,
            Background = HueStripBrush(),
        };
        _hueKnob = new Border
        {
            Width = (int)HueKnobSize,
            Height = (int)HueKnobSize,
            Background = Solid(HsvColor.ToHex(Hsv)),
            BorderBrush = Brushes.White,
            BorderThickness = new Thickness(1),
        };

        _hex = new TextBox
        {
            Width = 92,
            FontFamily = new FontFamily(Themes.MonoFontUri),
            FontSize = 12,
            Text = HsvColor.ToHex(Hsv),
        };

        _presets = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
        };
        foreach (var preset in Presets)
        {
            var button = new Button
            {
                Width = 20,
                Height = 20,
                Background = Solid(preset),
                BorderThickness = default,
                Tag = preset,
            };

            button.Click += (_, _) => SelectHex((string)button.Tag!);
            _presets.Children.Add(button);
        }

        HsvChanged += (_, _) => UpdateVisual();
        _hex.TextChanged += (_, _) =>
        {
            var text = _hex.Text ?? "";
            if (!IsHex(text))
            {
                return;
            }

            var next = HsvColor.FromHexPreserving(Hsv, text);
            if (next != Hsv)
            {
                Hsv = next;
                HsvChanged?.Invoke(this, EventArgs.Empty);
            }
        };

        Children.Add(_svArea);
        Children.Add(_hueArea);
        Children.Add(_hex);
        Children.Add(_presets);
        UpdateVisual();
    }

    /// <summary>Поле hex (как <c>cp-hex</c> в HTML).</summary>
    public TextBox HexInput => _hex;

    public void SetColor(double s, double v)
    {
        Hsv = new HsvColor(Hsv.H, Math.Clamp(s, 0, 1), Math.Clamp(v, 0, 1));
        HsvChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetHue(double h)
    {
        Hsv = new HsvColor(Math.Clamp(h, 0, 360), Hsv.S, Hsv.V);
        HsvChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SelectHex(string hex)
    {
        Hsv = HsvColor.FromHexPreserving(Hsv, hex);
        HsvChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        if (ReferenceEquals(e.Source, _svArea))
        {
            var p = e.GetPosition(_svArea);
            var s = SvSize > 0 ? Math.Clamp(p.X / SvSize, 0, 1) : 0;
            var v = SvSize > 0 ? Math.Clamp(1 - p.Y / SvSize, 0, 1) : 0;
            SetColor(s, v);
        }
        else if (ReferenceEquals(e.Source, _hueArea))
        {
            var p = e.GetPosition(_hueArea);
            var h = p.X / HueHeight * 360;
            SetHue(h);
        }
    }

    private static SolidColorBrush Solid(string hex) => new SolidColorBrush(Themes.ParseColor(hex));

    private static bool IsHex(string text)
    {
        if (string.IsNullOrEmpty(text) || text.Length != 7 || text[0] != '#')
        {
            return false;
        }

        for (var i = 1; i < text.Length; i++)
        {
            if (!Uri.IsHexDigit(text[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static LinearGradientBrush LinearGradient(params (Color Color, double Offset)[] stops)
    {
        var brush = new LinearGradientBrush();
        foreach (var (color, offset) in stops)
        {
            brush.GradientStops.Add(new GradientStop(color, offset));
        }

        return brush;
    }

    private static LinearGradientBrush HorizontalHueBrush(double h)
    {
        var hueHex = HsvColor.ToHex(new HsvColor(h, 1, 1));
        return LinearGradient(new (Themes.ParseColor("#FFFFFF"), 0.0), (Themes.ParseColor(hueHex), 1.0));
    }

    private static LinearGradientBrush HueStripBrush()
    {
        var stops = new (Color Color, double Offset)[]
        {
            (Themes.ParseColor("#FF0000"), 0.0),
            (Themes.ParseColor("#FF00FF"), 1.0 / 6.0),
            (Themes.ParseColor("#00FF00"), 2.0 / 6.0),
            (Themes.ParseColor("#0000FF"), 3.0 / 6.0),
            (Themes.ParseColor("#FF00FF"), 4.0 / 6.0),
            (Themes.ParseColor("#FF0000"), 5.0 / 6.0),
        };
        return LinearGradient(stops);
    }

    private void UpdateVisual()
    {
        if (_svKnob != null)
        {
            _svKnob.Margin = new Thickness((Hsv.S * SvSize) - KnobSize / 2, ((1 - Hsv.V) * SvSize) - KnobSize / 2, 0, 0);
            _svHue.Background = HorizontalHueBrush(Hsv.H);
        }

        if (_hueKnob != null)
        {
            _hueKnob.Margin = new Thickness(Hsv.H / 360 * HueHeight - HueKnobSize / 2, (HueHeight - HueKnobSize) / 2, 0, 0);
        }

        if (_hex != null)
        {
            _hex.Text = HsvColor.ToHex(Hsv);
        }
    }
}
