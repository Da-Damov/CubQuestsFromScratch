using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class ColoredTextTests
{
    [Fact]
    public void Parse_ReplacesClosedSpans()
    {
        var segments = ColoredText.Parse("a[FF0000]b[-]c");

        Assert.Equal(3, segments.Count);
        Assert.Equal(new ColoredText.Segment("a", null), segments[0]);
        Assert.Equal(new ColoredText.Segment("b", Color.Parse("#FF0000")), segments[1]);
        Assert.Equal(new ColoredText.Segment("c", null), segments[2]);
    }

    [Fact]
    public void Parse_IgnoresUnclosedMarkup_AndDropsStrayEnd()
    {
        Assert.Equal("[FF0000]abc", ColoredText.Parse("[FF0000]abc").Single().Text);
        Assert.Equal("[???]xy", ColoredText.Parse("[???]x[-]y[-]").Single().Text);
        Assert.Equal("x", ColoredText.Parse("[-]x").Single().Text);
        Assert.Empty(ColoredText.Parse("[-]"));
    }

    [Fact]
    public void Parse_MatchesHtmlNonGreedyBehavior()
    {
        // paintText: первый [RRGGBB]…[-] забирает всё до первого [-], остатки [-) удаляются
        var segments = ColoredText.Parse("[FF0000]a[00FF00]b[-]c[-]");

        Assert.Equal(2, segments.Count);
        Assert.Equal("a[00FF00]b", segments[0].Text);
        Assert.Equal(Color.Parse("#FF0000"), segments[0].Color);
        Assert.Equal(new ColoredText.Segment("c", null), segments[1]);
    }

    [Fact]
    public void Parse_MultilineSpanKeepsNewlines()
    {
        var segment = ColoredText.Parse("[00FF00]a\nb[-]").Single();

        Assert.Equal("a\nb", segment.Text);
        Assert.Equal(Color.Parse("#00FF00"), segment.Color);
    }

    [AvaloniaFact]
    public void Apply_BuildsInlinesWithColorAndLineBreaks()
    {
        var text = new TextBlock();
        ColoredText.Apply(text, "Привет, [FF0000]герой[-]!\nВторая строка");

        var runs = text.Inlines!.OfType<Run>().ToList();
        Assert.Equal(4, runs.Count);
        Assert.Equal("герой", runs[1].Text);
        Assert.Equal(Color.Parse("#FF0000"), ((ISolidColorBrush)runs[1].Foreground!).Color);
        Assert.Single(text.Inlines!.OfType<LineBreak>());

        ColoredText.Apply(text, "[-]чисто");
        Assert.Single(text.Inlines!.OfType<Run>());
        Assert.Empty(text.Inlines!.OfType<LineBreak>());
    }
}
