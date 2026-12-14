using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class ModelsTests
{
    [Fact]
    public void FolderNode_WritesOnlyFolderFields()
    {
        var project = new Project
        {
            Id = "p1",
            Name = "Проект",
            Modified = 42,
            Tree =
            {
                ProjectNode.Folder("Акт 1", new[]
                {
                    ProjectNode.Quest("q.xml", "Квест", "Wizard", new[]
                    {
                        new QuestBlock
                        {
                            Id = "b1",
                            Tag = "step",
                            Attrs = new Dictionary<string, string> { ["id"] = "#start" },
                            Text = "текст",
                        },
                    }),
                }),
            },
        };

        using var doc = JsonDocument.Parse(ProjectJson.SerializeProject(project));
        var root = doc.RootElement;
        var folder = root.GetProperty("tree")[0];
        Assert.Equal("folder", folder.GetProperty("type").GetString());
        Assert.Equal("Акт 1", folder.GetProperty("name").GetString());
        Assert.False(folder.TryGetProperty("file", out _));
        Assert.False(folder.TryGetProperty("steps", out _));

        var quest = folder.GetProperty("children")[0];
        Assert.Equal("quest", quest.GetProperty("type").GetString());
        Assert.Equal("q.xml", quest.GetProperty("file").GetString());
        Assert.False(quest.GetProperty("daily").GetBoolean());
        Assert.Equal(JsonValueKind.Null, quest.GetProperty("gate").ValueKind);
        Assert.False(quest.TryGetProperty("name", out _));
    }

    [Fact]
    public void Workspace_Roundtrips()
    {
        var workspace = new Workspace
        {
            Projects =
            {
                new Project
                {
                    Id = "p2",
                    Name = "Ежедневки",
                    Modified = 7,
                    Tree =
                    {
                        ProjectNode.Quest(
                            "Daily.xml",
                            "Тренировка",
                            "Viking",
                            new[]
                            {
                                new QuestBlock
                                {
                                    Id = "s",
                                    Tag = "step",
                                    Attrs = new Dictionary<string, string> { ["id"] = "#start" },
                                    Children =
                                    {
                                        new QuestBlock
                                        {
                                            Id = "c",
                                            Tag = "option",
                                            Attrs = new Dictionary<string, string>
                                            {
                                                ["to"] = "#close",
                                                ["text"] = "Ок",
                                                ["count"] = "1",
                                            },
                                        },
                                    },
                                },
                            },
                            daily: true),
                    },
                },
            },
            Pid = "p2",
            Qid = "nope",
            Theme = "light",
        };

        var json = ProjectJson.Serialize(workspace);
        var back = ProjectJson.Deserialize(json);

        Assert.NotNull(back);
        Assert.Equal("p2", back!.Pid);
        Assert.Equal("light", back.Theme);
        var quest = back.Projects.Single().Tree.Single();
        Assert.True(quest.Daily);
        Assert.Equal("Viking", quest.Npc);
        Assert.Equal("1", quest.Steps[0].Children[0].Attrs["count"]);
        Assert.Equal("Ок", quest.Steps[0].Children[0].Attrs["text"]);
    }

    [Fact]
    public void Serialize_IsCompactAndKeepsCyrillicLiteral()
    {
        var workspace = DemoProject.Create();
        var json = ProjectJson.Serialize(workspace);

        Assert.Contains("Кампания Волшебника", json, System.StringComparison.Ordinal);
        Assert.DoesNotContain("activeProject", json, System.StringComparison.Ordinal);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal(
            new[] { "projects", "pid", "qid", "theme" },
            doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.DoesNotContain("\\u", json, System.StringComparison.Ordinal);
        Assert.DoesNotContain("\n", json[..20], System.StringComparison.Ordinal);
    }

    [Fact]
    public void Deserialize_ToleratesMissingFieldsAndNumericAttrs()
    {
        const string json = """
        {"projects":[{"id":"p","name":"П","modified":1,"tree":[{"id":"q","type":"quest","file":"a.xml","title":"Т","npc":"Wizard","steps":[{"id":"b","tag":"kill","attrs":{"count":2}}]}]}],"pid":"p","qid":"q","theme":"dark"}
        """;

        var workspace = ProjectJson.Deserialize(json);

        Assert.NotNull(workspace);
        var quest = workspace!.Projects[0].Tree[0];
        Assert.False(quest.Daily);
        Assert.Null(quest.Gate);
        Assert.Equal("2", quest.Steps[0].Attrs["count"]);
        Assert.Empty(workspace.Projects[0].Tree[0].Steps[0].Children);
    }
}
