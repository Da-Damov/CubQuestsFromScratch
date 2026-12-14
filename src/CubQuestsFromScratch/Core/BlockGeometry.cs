using System.Collections.Generic;

namespace CubQuestsFromScratch.Core;

/// <summary>Точка силуэта блока (Core не знает про Avalonia).</summary>
public readonly record struct GeomPoint(double X, double Y);

/// <summary>
/// Метрики силуэта: значения CSS-переменных .blk (SPEC §2).
/// Все величины — уже разрешённые px после модификаторов .nt/.nb/.it0/.in0/.fam-param/.in-param.
/// </summary>
public readonly record struct BlockMetrics(
    double Nd,
    double Th,
    double Itd,
    double Ind,
    double A,
    double B,
    double Ia,
    double Ib)
{
    public double Ta => BlockGeometry.TabOffset + Ia;

    public double Tb => BlockGeometry.TabOffset + Ib;

    public bool IsFlatBottom => Th == 0;
}

/// <summary>Модификаторы силуэта, соответствующие CSS-классам блока.</summary>
public sealed record BlockGeometryOptions
{
    /// <summary>.fam-param — значения a/b увеличиваются (label/image/lerp/from/to/fade).</summary>
    public bool FamParam { get; init; }

    /// <summary>.in-param — внутренние пазы ia/ib увеличиваются.</summary>
    public bool InParam { get; init; }

    /// <summary>.nt — верхний паз отсутствует (nd=0).</summary>
    public bool FlatTop { get; init; }

    /// <summary>.nb — нижняя кромка отсутствует (th=0).</summary>
    public bool FlatBottom { get; init; }

    /// <summary>.it0 — верхний внутренний паз отсутствует (itd=0).</summary>
    public bool ItemTopZero { get; init; }

    /// <summary>.in0 — нижний внутренний паз отсутствует (ind=0).</summary>
    public bool ItemBottomZero { get; init; }

    /// <summary>Шаг квеста: отступ между шагами 10px вместо нахлёста.</summary>
    public bool IsStep { get; init; }

    public BlockMetrics Metrics() => new(
        FlatTop ? 0 : BlockGeometry.NotchDepth,
        FlatBottom ? 0 : BlockGeometry.Thickness,
        ItemTopZero ? 0 : BlockGeometry.ItemTopDepth,
        ItemBottomZero ? 0 : BlockGeometry.ItemBottomDepth,
        FamParam ? BlockGeometry.FamTabA : BlockGeometry.TabA,
        FamParam ? BlockGeometry.FamTabB : BlockGeometry.TabB,
        InParam ? BlockGeometry.InTabA : BlockGeometry.TabA,
        InParam ? BlockGeometry.InTabB : BlockGeometry.TabB);

    /// <summary>CSS .blk margin-bottom: -th - .5px, у шага — step-gap.</summary>
    public double MarginBottom()
    {
        var metrics = Metrics();
        return IsStep ? BlockGeometry.StepGap : -metrics.Th - BlockGeometry.Overlap;
    }
}

/// <summary>
/// Полигоны силуэтов 1:1 из CSS `.blk.s` / `.blk.c` clip-path (SPEC §2).
/// Точки — до применения zoom: zoom меняет только font-size.
/// </summary>
public static class BlockGeometry
{
    public const double NotchDepth = 7;
    public const double Thickness = 9;
    public const double ItemTopDepth = 9;
    public const double ItemBottomDepth = 7;
    public const double TabA = 16;
    public const double TabB = 42;
    public const double Slope = 5;
    public const double Corner = 3;
    public const double Head = 36;
    public const double Foot = 20;
    public const double Spine = 14;
    public const double MouthLeft = 14;
    public const double StepGap = 10;
    public const double Overlap = 0.5;
    public const double TabSlope = 5.7;
    public const double TabSlopeTail = 0.7;
    public const double FamTabA = 52;
    public const double FamTabB = 78;
    public const double InTabA = 52;
    public const double InTabB = 78;
    public const double TabOffset = 20;

    /// <summary>Полигон «.blk.s» — одиночный блок.</summary>
    public static IReadOnlyList<GeomPoint> SimplePoints(double width, double height, BlockGeometryOptions? options = null)
    {
        var o = options ?? new BlockGeometryOptions();
        var m = o.Metrics();
        var bottom = height - m.Th;

        return new[]
        {
            new GeomPoint(0, Corner),
            new GeomPoint(Corner, 0),
            new GeomPoint(m.A, 0),
            new GeomPoint(m.A + Slope, m.Nd),
            new GeomPoint(m.B - Slope, m.Nd),
            new GeomPoint(m.B, 0),
            new GeomPoint(width - Corner, 0),
            new GeomPoint(width, Corner),
            new GeomPoint(width, bottom - Corner),
            new GeomPoint(width - Corner, bottom),
            new GeomPoint(m.B + TabSlopeTail, bottom),
            new GeomPoint(m.B - TabSlope, height),
            new GeomPoint(m.A + TabSlope, height),
            new GeomPoint(m.A - TabSlopeTail, bottom),
            new GeomPoint(Corner, bottom),
            new GeomPoint(0, bottom - Corner),
        };
    }

    /// <summary>Полигон «.blk.c» — контейнер (шаг, опция, info, row...).</summary>
    public static IReadOnlyList<GeomPoint> ContainerPoints(double width, double height, BlockGeometryOptions? options = null)
    {
        var o = options ?? new BlockGeometryOptions();
        var m = o.Metrics();
        var bottom = height - m.Th;
        var innerBottom = height - Foot;

        return new[]
        {
            new GeomPoint(0, Corner),
            new GeomPoint(Corner, 0),
            new GeomPoint(m.A, 0),
            new GeomPoint(m.A + Slope, m.Nd),
            new GeomPoint(m.B - Slope, m.Nd),
            new GeomPoint(m.B, 0),
            new GeomPoint(width - Corner, 0),
            new GeomPoint(width, Corner),
            new GeomPoint(width, Head),
            new GeomPoint(m.Tb, Head),
            new GeomPoint(m.Tb - Slope, Head + m.Itd),
            new GeomPoint(m.Ta + Slope, Head + m.Itd),
            new GeomPoint(m.Ta, Head),
            new GeomPoint(MouthLeft, Head),
            new GeomPoint(MouthLeft, innerBottom),
            new GeomPoint(m.Ta, innerBottom),
            new GeomPoint(m.Ta + Slope, innerBottom + m.Ind),
            new GeomPoint(m.Tb - Slope, innerBottom + m.Ind),
            new GeomPoint(m.Tb, innerBottom),
            new GeomPoint(width, innerBottom),
            new GeomPoint(width, bottom - Corner),
            new GeomPoint(width - Corner, bottom),
            new GeomPoint(m.B + TabSlopeTail, bottom),
            new GeomPoint(m.B - TabSlope, height),
            new GeomPoint(m.A + TabSlope, height),
            new GeomPoint(m.A - TabSlopeTail, bottom),
            new GeomPoint(Corner, bottom),
            new GeomPoint(0, bottom - Corner),
        };
    }
}
