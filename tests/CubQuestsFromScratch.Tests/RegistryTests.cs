using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class RegistryTests
{
    private static Registry Load() => Registry.Load(RepoPaths.Registry);

    /// <summary>Число тегов в HTML-константе REGISTRY_XML (desktop — источник истины).</summary>
    private static int HtmlRegistryTagCount()
    {
        var html = File.ReadAllText(RepoPaths.DesktopHtml);
        var start = html.IndexOf("const REGISTRY_XML=`", System.StringComparison.Ordinal);
        Assert.True(start >= 0, "в HTML нет константы REGISTRY_XML");
        start += "const REGISTRY_XML=`".Length;
        var end = html.IndexOf("</registry>`", start, System.StringComparison.Ordinal);
        Assert.True(end > start);
        var xml = html[start..end];
        return Regex.Matches(xml, "<tag name=").Count;
    }

    [Fact]
    public void Registry_HasAsManyTagsAsHtmlPlusClose()
    {
        var registry = Load();
        var htmlCount = HtmlRegistryTagCount();

        Assert.Equal(htmlCount + 1, registry.Tags.Count);
        Assert.True(registry.Contains("close"), "тег close должен быть добавлен (SPEC §5)");
    }

    [Fact]
    public void Registry_MatchesHtmlTagSet()
    {
        var registry = Load();
        var html = File.ReadAllText(RepoPaths.DesktopHtml);
        var start = html.IndexOf("const REGISTRY_XML=`", System.StringComparison.Ordinal) + "const REGISTRY_XML=`".Length;
        var end = html.IndexOf("</registry>`", start, System.StringComparison.Ordinal);
        var htmlTags = Regex.Matches(html[start..end], "<tag name=\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value)
            .ToHashSet();

        htmlTags.Add("close");
        Assert.Equal(htmlTags.OrderBy(x => x), registry.Tags.Keys.OrderBy(x => x));
    }

    [Fact]
    public void Registry_UsesAttributeElementAndTrimmedValues()
    {
        var registry = Load();

        Assert.All(registry.Tags.Values, tag =>
        {
            Assert.False(string.IsNullOrWhiteSpace(tag.Name));
            Assert.False(string.IsNullOrWhiteSpace(tag.Ru));
            Assert.Contains(tag.Family, new[] { "step", "node", "cond", "param" });
            Assert.Contains(tag.Kind, new[] { "s", "c" });
            Assert.Equal(tag.Name.Trim(), tag.Name);
            Assert.Equal(tag.Ru.Trim(), tag.Ru);
        });

        Assert.All(registry.Tags.Values.SelectMany(t => t.Attributes), attr =>
        {
            Assert.False(string.IsNullOrWhiteSpace(attr.Key));
            Assert.DoesNotContain(' ', attr.Key);
        });
    }

    [Fact]
    public void Registry_AllowedListsMatchHtmlExceptCloseInOption()
    {
        var html = File.ReadAllText(RepoPaths.DesktopHtml);
        var start = html.IndexOf("const REGISTRY_XML=`", System.StringComparison.Ordinal) + "const REGISTRY_XML=`".Length;
        var end = html.IndexOf("</registry>`", start, System.StringComparison.Ordinal);
        var htmlXml = html[start..end];
        var registry = Load();

        var htmlAllowed = System.Text.RegularExpressions.Regex
            .Matches(htmlXml, "<tag name=\"([^\"]+)\"[\\s\\S]*?</tag>")
            .ToDictionary(
                m => m.Groups[1].Value,
                m => System.Text.RegularExpressions.Regex.Match(m.Value, "<allowed>([^<]*)</allowed>")
                    .Groups[1].Value
                    .Split((char[]?)null, System.StringSplitOptions.RemoveEmptyEntries)
                    .ToHashSet());

        foreach (var (tag, allowed) in htmlAllowed)
        {
            var expected = allowed.ToHashSet();
            if (tag == "option")
            {
                expected.Add("close");
            }

            Assert.Equal(expected.OrderBy(x => x), registry.Find(tag)!.Allowed.OrderBy(x => x));
        }
    }

    [Fact]
    public void Registry_OptionHasNoEndAndAllowsClose()
    {
        var registry = Load();
        var option = registry.Find("option");

        Assert.NotNull(option);
        Assert.DoesNotContain(option!.Attributes, a => a.Key == "end");
        Assert.Contains("close", option.Allowed);
    }

    [Fact]
    public void Registry_CloseTagMatchesSpec()
    {
        var close = Load().Find("close");

        Assert.NotNull(close);
        Assert.Equal("act", close!.Category);
        Assert.Equal("node", close.Family);
        Assert.Equal("s", close.Kind);
        Assert.Empty(close.Attributes);
    }

    [Fact]
    public void Registry_AllowsAnyChildMustPointToKnownTags()
    {
        var registry = Load();

        var unknown = registry.Tags.Values
            .SelectMany(t => t.Allowed.Select(child => (parent: t.Name, child)))
            .Where(x => !registry.Contains(x.child))
            .ToArray();

        Assert.Empty(unknown);
    }

    [Fact]
    public void Registry_RejectsLegacyAttrElement()
    {
        const string xml = "<registry><tag name=\"x\" ru=\"X\" category=\"c\" family=\"node\" kind=\"s\"><attr key=\"a\" type=\"text\"/></tag></registry>";

        var ex = Assert.Throws<System.IO.InvalidDataException>(() => Registry.Parse(xml));
        Assert.Contains("<attribute>", ex.Message);
    }
}
