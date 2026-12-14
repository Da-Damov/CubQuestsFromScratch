using System;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class QuestXmlWriterTests
{
    private static QuestXmlWriter Writer() => new(Registry.Load(RepoPaths.Registry));

    private static QuestBlock Block(string tag, params (string Key, string Value)[] attrs)
    {
        var block = new QuestBlock { Id = "x", Tag = tag };
        foreach (var (key, value) in attrs)
        {
            block.Attrs[key] = value;
        }

        return block;
    }

    [Fact]
    public void AttrStr_OptionAutoSkipsToAndText()
    {
        var writer = Writer();
        var option = Block("option", ("to", "a"), ("text", "Т"), ("auto", "b"), ("check", "0.5"));

        Assert.Equal(" auto=\"b\" check=\"0.5\"", writer.AttrStr(option));
    }

    [Fact]
    public void AttrStr_OptionButtonSkipsAutoCheckStart()
    {
        var writer = Writer();
        var option = Block("option", ("to", "#close"), ("text", "Ок"), ("check", "0.5"), ("start", "3"));

        Assert.Equal(" to=\"#close\" text=\"Ок\"", writer.AttrStr(option));
    }

    [Fact]
    public void AttrStr_RewardModeFiltersFields()
    {
        var writer = Writer();

        Assert.Equal(" exp=\"300\"", writer.AttrStr(Block("reward", ("mode", "exp"), ("exp", "300"), ("item", "Axe"))));
        Assert.Equal(" item=\"Axe\" count=\"5\"", writer.AttrStr(Block("reward", ("mode", "item"), ("item", "Axe"), ("count", "5"), ("exp", "1"))));
        Assert.Equal(" recipe=\"R\" type=\"Table\"", writer.AttrStr(Block("reward", ("mode", "recipe"), ("recipe", "R"), ("type", "Table"))));
        Assert.Equal("", writer.AttrStr(Block("reward", ("mode", "exp"))));
    }

    [Fact]
    public void AttrStr_CompleteCountExcludesQuestAndStep()
    {
        var writer = Writer();
        var complete = Block("complete", ("quest", "К"), ("step", "s"), ("count", "10"));

        Assert.Equal(" count=\"10\"", writer.AttrStr(complete));
    }

    [Fact]
    public void AttrStr_ColorNameExcludesChannels()
    {
        var writer = Writer();
        var color = Block("color", ("name", "white"), ("r", "1"), ("g", "1"));

        Assert.Equal(" name=\"white\"", writer.AttrStr(color));
    }

    [Fact]
    public void AttrStr_EmptyValueSkipped()
    {
        var writer = Writer();
        var item = Block("item", ("name", ""), ("count", "0"));

        Assert.Equal(" count=\"0\"", writer.AttrStr(item));
    }

    [Fact]
    public void EscapesTextAndAttributes()
    {
        var writer = Writer();
        var label = Block("label", ("location", "HUD"));
        label.Text = "a < b & c > d \"e\"";

        var xml = writer.NodeXml(label, 1);

        Assert.Contains("a &lt; b &amp; c &gt; d \"e\"", xml);
        Assert.Equal("&quot;", QuestXmlWriter.EscAttr("\""));
    }

    [Fact]
    public void UnknownTagThrows()
    {
        var writer = Writer();
        var ex = Assert.Throws<InvalidOperationException>(() => writer.NodeXml(Block("nope"), 1));
        Assert.Contains("nope", ex.Message);
    }

    [Fact]
    public void QuestXml_GateAndDailyAndBlankLines()
    {
        var quest = ProjectNode.Quest(
            "a.xml",
            "Т",
            "Wizard",
            new[]
            {
                Block("step", ("id", "#start")),
                Block("step", ("id", "#end")),
            },
            new QuestGate { Quest = "Другой", Step = "" },
            daily: true);

        var xml = Writer().QuestXml(quest);

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<quest npc=\"Wizard\" title=\"Т\">", xml);
        Assert.Contains("\n  <complete quest=\"Другой\"/>\n  <daily/>\n\n", xml);
        Assert.Contains("  <step id=\"#start\"/>\n\n  <step id=\"#end\"/>", xml);
        Assert.EndsWith("</quest>", xml);
    }

    [Fact]
    public void EmptyTextContainer_WritesEmptyPair()
    {
        var xml = Writer().NodeXml(Block("desc"), 1);

        Assert.Equal("  <desc></desc>", xml);
    }
}
