using System.Linq;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI.Controls;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class BlockSilhouetteTests
{
    [AvaloniaFact]
    public void Simple_RendersTintInsideSilhouette()
    {
        var silhouette = new BlockSilhouette
        {
            Tint = Color.Parse("#FF4D6D"),
        };

        var frame = HeadlessRender.Capture(silhouette, 200, 80);

        // центр блока — цвет тега
        HeadlessRender.AssertClose(Color.Parse("#FF4D6D"), HeadlessRender.PixelAt(frame, 100, 40));
        // угол срезан (0,0) — фон
        Assert.Equal(0, HeadlessRender.PixelAt(frame, 0, 0).R);
    }

    [AvaloniaFact]
    public void Selected_StrokeFollowsSilhouette()
    {
        var silhouette = new BlockSilhouette
        {
            Tint = Color.Parse("#000000"),
            Selected = true,
        };

        var frame = HeadlessRender.Capture(silhouette, 200, 80);

        // обводка 3.2px: видимая половина (1.6) внутри клипа
        HeadlessRender.AssertClose(Color.Parse("#FFFFFF"), HeadlessRender.PixelAt(frame, 0, 40), 24);
        // в середине — заливка
        HeadlessRender.AssertClose(Color.Parse("#000000"), HeadlessRender.PixelAt(frame, 100, 40), 2);
    }

    [AvaloniaFact]
    public void AutoOption_RendersDiagonalStripes()
    {
        var silhouette = new BlockSilhouette
        {
            Tint = Color.Parse("#6E5BFF"),
            AutoOption = true,
        };

        var frame = HeadlessRender.Capture(silhouette, 200, 80);

        // полосы 135°: две точки на одной диагонали (x+y=const) — одинаковый цвет,
        // точки с разным x+y — разные фазы
        var colors = Enumerable.Range(20, 40)
            .Select(x => HeadlessRender.PixelAt(frame, x, 40))
            .Distinct()
            .ToList();
        Assert.True(colors.Count > 1, "полосы авто-опции не видны");
    }

    [AvaloniaFact]
    public void Container_ClipHasMouthAndTabs()
    {
        var silhouette = new BlockSilhouette
        {
            Kind = BlockSilhouetteKind.Container,
            Tint = Color.Parse("#FFAA00"),
            Width = 260,
            Height = 160,
        };

        var frame = HeadlessRender.Capture(silhouette, 260, 160);

        // рамка слева от рта (mouth-left=14) — заливка, сам рот прозрачный
        HeadlessRender.AssertClose(Color.Parse("#FFAA00"), HeadlessRender.PixelAt(frame, 5, 60));
        Assert.Equal(0, HeadlessRender.PixelAt(frame, 20, 60).R);
        // выше головы на 36px в зоне внутреннего выступа (ta..tb) рисуется контур контейнера
        var options = new BlockGeometryOptions();
        var metrics = options.Metrics();
        var x = metrics.Ta + 10;
        HeadlessRender.AssertClose(Color.Parse("#FFAA00"), HeadlessRender.PixelAt(frame, (int)x, 37));
        // левая рамка 14px на уровне рта — тоже заливка
        HeadlessRender.AssertClose(Color.Parse("#FFAA00"), HeadlessRender.PixelAt(frame, 5, 60));
    }
}
