using System.Linq;
using CubQuestsFromScratch.UI.Controls;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class IconsTests
{
    [Fact]
    public void GlyphMap_MatchesHtmlSymbols()
    {
        Assert.Equal("\uF0E7", Icons.Glyph(Icons.Kind.Bolt));
        Assert.Equal("\uF0D7", Icons.Glyph(Icons.Kind.ChevronDown));
        Assert.Equal("\uF0DA", Icons.Glyph(Icons.Kind.ChevronRight));
        Assert.Equal("\uF0D9", Icons.Glyph(Icons.Kind.ChevronLeft));
        Assert.Equal("\uF062", Icons.Glyph(Icons.Kind.Up));
        Assert.Equal("\uF063", Icons.Glyph(Icons.Kind.Down));
        Assert.Equal("\uF24D", Icons.Glyph(Icons.Kind.Duplicate));
        Assert.Equal("\uF00D", Icons.Glyph(Icons.Kind.Delete));
        Assert.Equal("\uF040", Icons.Glyph(Icons.Kind.Rename));
        Assert.Equal("\uF047", Icons.Glyph(Icons.Kind.Move));
        Assert.Equal("\uF067", Icons.Glyph(Icons.Kind.Plus));
        Assert.Equal("\uF019", Icons.Glyph(Icons.Kind.Download));
        Assert.Equal("\uF149", Icons.Glyph(Icons.Kind.Enter));
        Assert.Equal("\uF00C", Icons.Glyph(Icons.Kind.Check));
        Assert.Equal("\uF07B", Icons.Glyph(Icons.Kind.Folder));
        Assert.Equal("\uF07C", Icons.Glyph(Icons.Kind.FolderOpen));
        Assert.Equal("\uF15B", Icons.Glyph(Icons.Kind.File));
        Assert.Equal("\uF071", Icons.Glyph(Icons.Kind.Warning));
        Assert.Equal("\uF0B1", Icons.Glyph(Icons.Kind.Hexagon));
        Assert.Equal("\uF0C5", Icons.Glyph(Icons.Kind.Copy));
        Assert.Equal("\uF0EC", Icons.Glyph(Icons.Kind.Exchange));
        Assert.Equal("\uF002", Icons.Glyph(Icons.Kind.Search));
        Assert.Equal("\uF013", Icons.Glyph(Icons.Kind.Settings));
        Assert.Equal("\uF021", Icons.Glyph(Icons.Kind.Refresh));
        Assert.Equal("\uF0C7", Icons.Glyph(Icons.Kind.Save));
        Assert.Equal("\uF121", Icons.Glyph(Icons.Kind.Code));
        Assert.Equal("\uF0E2", Icons.Glyph(Icons.Kind.Undo));
        Assert.Equal("\uF00B", Icons.Glyph(Icons.Kind.List));
        Assert.Equal("\uF128", Icons.Glyph(Icons.Kind.Question));
    }

    [Fact]
    public void AllGlyphsAreDefined()
    {
        Assert.Equal(System.Enum.GetValues<Icons.Kind>().Length, Icons.All.Count);
    }
}
