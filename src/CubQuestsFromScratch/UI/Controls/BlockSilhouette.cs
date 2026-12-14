using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.UI.Controls;

/// <summary>Тип силуэта: одиночный блок (.blk.s) или контейнер (.blk.c).</summary>
public enum BlockSilhouetteKind
{
    Simple,
    Container,
}

/// <summary>
/// Фон-силуэт блока: Clip = StreamGeometry по точкам <see cref="BlockGeometry"/> (SPEC §1.2),
/// полоски авто-опции под 135° в Render (SPEC §1.4), обводка выделения 3.2 (SPEC §1.3).
/// Размещается позади контента, событий мыши не принимает.
/// </summary>
public class BlockSilhouette : Control
{
    public const double SelectionStrokeWidth = 3.2;
    private const double StripePeriod = 18;
    private const double StripeWidth = 9;

    public static readonly StyledProperty<BlockSilhouetteKind> KindProperty =
        AvaloniaProperty.Register<BlockSilhouette, BlockSilhouetteKind>(nameof(Kind));

    public static readonly StyledProperty<BlockGeometryOptions?> OptionsProperty =
        AvaloniaProperty.Register<BlockSilhouette, BlockGeometryOptions?>(nameof(Options));

    public static readonly StyledProperty<Color> TintProperty =
        AvaloniaProperty.Register<BlockSilhouette, Color>(nameof(Tint), Colors.Transparent);

    public static readonly StyledProperty<bool> HoverProperty =
        AvaloniaProperty.Register<BlockSilhouette, bool>(nameof(Hover));

    public static readonly StyledProperty<bool> SelectedProperty =
        AvaloniaProperty.Register<BlockSilhouette, bool>(nameof(Selected));

    public static readonly StyledProperty<bool> AutoOptionProperty =
        AvaloniaProperty.Register<BlockSilhouette, bool>(nameof(AutoOption));

    private StreamGeometry? _geometry;

    static BlockSilhouette()
    {
        AffectsRender<BlockSilhouette>(KindProperty, OptionsProperty, TintProperty, HoverProperty, SelectedProperty, AutoOptionProperty);
        AffectsArrange<BlockSilhouette>(KindProperty, OptionsProperty);
    }

    public BlockSilhouetteKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public BlockGeometryOptions? Options
    {
        get => GetValue(OptionsProperty);
        set => SetValue(OptionsProperty, value);
    }

    public Color Tint
    {
        get => GetValue(TintProperty);
        set => SetValue(TintProperty, value);
    }

    public bool Hover
    {
        get => GetValue(HoverProperty);
        set => SetValue(HoverProperty, value);
    }

    public bool Selected
    {
        get => GetValue(SelectedProperty);
        set => SetValue(SelectedProperty, value);
    }

    public bool AutoOption
    {
        get => GetValue(AutoOptionProperty);
        set => SetValue(AutoOptionProperty, value);
    }

    /// <summary>Геометрия текущего силуэта (после Arrange). Для тестов и оверлеев.</summary>
    public StreamGeometry? SilhouetteGeometry => _geometry;

    protected override Size MeasureOverride(Size availableSize) => default;

    protected override Size ArrangeOverride(Size finalSize)
    {
        _geometry = BuildGeometry(finalSize);
        Clip = _geometry;
        return finalSize;
    }

    public override void Render(DrawingContext context)
    {
        if (_geometry is null || Bounds.Width < 2 || Bounds.Height < 2)
        {
            return;
        }

        var tint = Tint;
        var fill = Hover ? Mix(tint, Colors.White, 0.11) : tint;
        context.DrawGeometry(new SolidColorBrush(fill), null, _geometry);

        if (AutoOption)
        {
            DrawAutoStripes(context, tint);
        }

        if (Selected)
        {
            var brush = this.TryFindResource("Sel", out var value) && value is IBrush selection
                ? selection
                : Brushes.White;
            var pen = new Pen(brush, SelectionStrokeWidth, lineJoin: PenLineJoin.Round);
            context.DrawGeometry(null, pen, _geometry);
        }
    }

    private void DrawAutoStripes(DrawingContext context, Color tint)
    {
        // repeating-linear-gradient(135deg, микс16% 0 9px, tint 9px 18px)
        // Полоса перпендикулярна градиенту, поэтому шаг линий 18px * sqrt(2), толщина 9px.
        var baseColor = Hover ? Mix(tint, Colors.White, 0.12) : tint;
        var stripeColor = Mix(tint, Colors.White, Hover ? 0.28 : 0.16);
        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(new SolidColorBrush(baseColor), bounds);

        var pen = new Pen(new SolidColorBrush(stripeColor), StripeWidth);
        var step = StripePeriod * Math.Sqrt(2);
        var diagonal = bounds.Width + bounds.Height;
        for (var d = 0d; d <= diagonal; d += step)
        {
            context.DrawLine(pen, new Point(d, 0), new Point(0, d));
        }
    }

    private StreamGeometry? BuildGeometry(Size size)
    {
        if (size.Width < 2 || size.Height < 2)
        {
            return null;
        }

        var points = Kind == BlockSilhouetteKind.Container
            ? BlockGeometry.ContainerPoints(size.Width, size.Height, Options)
            : BlockGeometry.SimplePoints(size.Width, size.Height, Options);

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(points[0].X, points[0].Y), true);
            for (var i = 1; i < points.Count; i++)
            {
                ctx.LineTo(new Point(points[i].X, points[i].Y));
            }

            ctx.EndFigure(true);
        }

        return geometry;
    }

    /// <summary>Смешивание в sRGB как CSS color-mix (t=0 → a, t=1 → b).</summary>
    public static Color Mix(Color a, Color b, double t)
    {
        static byte Channel(byte x, byte y, double k) => (byte)Math.Round(x + (y - x) * k);
        return Color.FromArgb(
            Channel(a.A, b.A, t),
            Channel(a.R, b.R, t),
            Channel(a.G, b.G, t),
            Channel(a.B, b.B, t));
    }
}
