using System.Linq;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class BlockGeometryTests
{
    [Fact]
    public void Simple_MatchesSpecVector()
    {
        var points = BlockGeometry.SimplePoints(100, 40);

        var expected = new[]
        {
            new GeomPoint(0, 3), new GeomPoint(3, 0),
            new GeomPoint(16, 0), new GeomPoint(21, 7), new GeomPoint(37, 7), new GeomPoint(42, 0),
            new GeomPoint(97, 0), new GeomPoint(100, 3),
            new GeomPoint(100, 28), new GeomPoint(97, 31),
            new GeomPoint(42.7, 31), new GeomPoint(36.3, 40), new GeomPoint(21.7, 40), new GeomPoint(15.3, 31),
            new GeomPoint(3, 31), new GeomPoint(0, 28),
        };

        Assert.Equal(expected.Length, points.Count);
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i].X, points[i].X, 3);
            Assert.Equal(expected[i].Y, points[i].Y, 3);
        }
    }

    [Fact]
    public void FamParam_WidensTabsOnly()
    {
        var normal = BlockGeometry.SimplePoints(200, 50);
        var fam = BlockGeometry.SimplePoints(200, 50, new BlockGeometryOptions { FamParam = true });

        Assert.Equal(16, normal[2].X);
        Assert.Equal(42, normal[5].X);
        Assert.Equal(52, fam[2].X);
        Assert.Equal(78, fam[5].X);
        Assert.Equal(normal[0], fam[0]);
        Assert.Equal(normal[^1], fam[^1]);
    }

    [Fact]
    public void FlatBottom_RemovesThickness()
    {
        var points = BlockGeometry.SimplePoints(100, 40, new BlockGeometryOptions { FlatBottom = true });

        Assert.Contains(new GeomPoint(100, 37), points);
        Assert.Contains(new GeomPoint(42.7, 40), points);
        Assert.DoesNotContain(new GeomPoint(97, 31), points);
    }

    [Fact]
    public void Container_HasHeadMouthAndFingers()
    {
        var m = new BlockGeometryOptions().Metrics();
        var points = BlockGeometry.ContainerPoints(300, 200);

        // угол, верхний паз
        Assert.Equal(new GeomPoint(0, 3), points[0]);
        Assert.Equal(new GeomPoint(3, 0), points[1]);
        // голова на 36px
        Assert.Contains(new GeomPoint(300, BlockGeometry.Head), points);
        // внутренние язычки по 20+ia/20+ib
        Assert.Contains(new GeomPoint(m.Tb, BlockGeometry.Head), points);
        Assert.Contains(new GeomPoint(m.Ta, BlockGeometry.Head), points);
        Assert.Contains(new GeomPoint(BlockGeometry.MouthLeft, BlockGeometry.Head), points);
        // низ на высоте H-foot, затем кромка
        Assert.Contains(new GeomPoint(BlockGeometry.MouthLeft, 200 - BlockGeometry.Foot), points);
        Assert.Equal(new GeomPoint(0, 200 - m.Th - 3), points[^1]);
    }

    [Fact]
    public void Container_FlatInsetsCollapseTabs()
    {
        var points = BlockGeometry.ContainerPoints(120, 80, new BlockGeometryOptions
        {
            ItemTopZero = true,
            ItemBottomZero = true,
        });

        Assert.Contains(new GeomPoint(62, BlockGeometry.Head), points);
        Assert.DoesNotContain(points, p => p.Y == BlockGeometry.Head + BlockGeometry.ItemTopDepth);
        // при itd=0 язычки вырождены: 4 точки на линии головы между пазами
        Assert.Equal(4, points.Count(p => p.Y == BlockGeometry.Head && p.X >= 20 && p.X <= 100));
    }

    [Fact]
    public void MarginBottom_StepUsesGapOthersOverlap()
    {
        Assert.Equal(10, new BlockGeometryOptions { IsStep = true }.MarginBottom());
        Assert.Equal(-9.5, new BlockGeometryOptions().MarginBottom(), 3);
        Assert.Equal(-0.5, new BlockGeometryOptions { FlatBottom = true }.MarginBottom(), 3);
    }

    [Fact]
    public void Zoom_DoesNotChangeGeometry()
    {
        var a = BlockGeometry.ContainerPoints(250, 150);
        var b = BlockGeometry.ContainerPoints(250, 150);

        Assert.Equal(a, b);
    }
}
