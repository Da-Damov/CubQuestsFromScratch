using System.IO;
using System.Linq;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class SeedXmlTests
{
    private static Registry Registry => Registry.Load(RepoPaths.Registry);

    private static ProjectNode Quest(string file) =>
        AllNodes(DemoProject.Create()).Single(n => n.IsQuest && n.File == file);

    private static System.Collections.Generic.IEnumerable<ProjectNode> AllNodes(Workspace workspace) =>
        workspace.Projects.SelectMany(p => p.Tree.SelectMany(Flatten));

    private static System.Collections.Generic.IEnumerable<ProjectNode> Flatten(ProjectNode node)
    {
        yield return node;
        foreach (var child in node.Children.SelectMany(Flatten))
        {
            yield return child;
        }
    }

    [Theory]
    [InlineData("MyQuest.xml")]
    [InlineData("WarriorFirstQuest.xml")]
    [InlineData("DailyViking.xml")]
    public void Seed_MatchesReferenceFixture(string file)
    {
        var writer = new QuestXmlWriter(Registry);
        var actual = writer.QuestXml(Quest(file));
        var expected = File.ReadAllText(Path.Combine(RepoPaths.Fixtures, file));

        Assert.Equal(expected, actual);
    }
}
