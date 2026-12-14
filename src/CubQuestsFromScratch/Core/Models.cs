using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;

namespace CubQuestsFromScratch.Core;

/// <summary>Корень app-data JSON (SPEC §6): {projects, pid, qid, theme}.</summary>
public sealed class Workspace
{
    public List<Project> Projects { get; set; } = new();
    public string Pid { get; set; } = "";
    public string Qid { get; set; } = "";
    public string Theme { get; set; } = "dark";

    [JsonIgnore]
    public Project? ActiveProject =>
        Projects.FirstOrDefault(p => p.Id == Pid) ?? Projects.FirstOrDefault();
}

/// <summary>Проект: {id, name, modified, tree}.</summary>
public sealed class Project
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public long Modified { get; set; }
    public List<ProjectNode> Tree { get; set; } = new();
}

/// <summary>Узел дерева проекта: папка либо квест (SPEC §6).</summary>
public sealed class ProjectNode
{
    public const string FolderType = "folder";
    public const string QuestType = "quest";

    public string Id { get; set; } = "";
    public string Type { get; set; } = FolderType;
    public string Name { get; set; } = "";
    public List<ProjectNode> Children { get; set; } = new();

    // Поля квеста
    public string File { get; set; } = "";
    public string Title { get; set; } = "";
    public string Npc { get; set; } = "";
    public bool Daily { get; set; }
    public QuestGate? Gate { get; set; }
    public List<QuestBlock> Steps { get; set; } = new();

    [JsonIgnore]
    public bool IsFolder => Type == FolderType;

    [JsonIgnore]
    public bool IsQuest => Type == QuestType;

    public static ProjectNode Folder(string name, IEnumerable<ProjectNode>? children = null) => new()
    {
        Id = BlockId.New(),
        Type = FolderType,
        Name = name,
        Children = children?.ToList() ?? new List<ProjectNode>(),
    };

    public static ProjectNode Quest(
        string file,
        string title,
        string npc,
        IEnumerable<QuestBlock>? steps = null,
        QuestGate? gate = null,
        bool daily = false) => new()
    {
        Id = BlockId.New(),
        Type = QuestType,
        File = file,
        Title = title,
        Npc = npc,
        Daily = daily,
        Gate = gate,
        Steps = steps?.ToList() ?? new List<QuestBlock>(),
    };
}

/// <summary>Условие запуска квеста: gate:{quest,step}|null.</summary>
public sealed class QuestGate
{
    public string Quest { get; set; } = "";
    public string Step { get; set; } = "";

    public bool IsEmpty => string.IsNullOrEmpty(Quest) && string.IsNullOrEmpty(Step);
}

/// <summary>Блок квеста: {id, tag, attrs, children, text}.</summary>
public sealed class QuestBlock
{
    public string Id { get; set; } = "";
    public string Tag { get; set; } = "";
    public Dictionary<string, string> Attrs { get; set; } = new();
    public List<QuestBlock> Children { get; set; } = new();
    public string Text { get; set; } = "";

    public QuestBlock NewChild(string tag, string text = "") => new()
    {
        Id = BlockId.New(),
        Tag = tag,
        Text = text,
    };
}

/// <summary>Генератор идентификаторов в духе HTML uid().</summary>
public static class BlockId
{
    private static long _counter;

    public static string New() =>
        "n" + Interlocked.Increment(ref _counter).ToString("x") +
        Guid.NewGuid().ToString("n")[..5];
}

/// <summary>Сериализация app-data JSON (SPEC §6).</summary>
public static class ProjectJson
{
    public static readonly JsonSerializerOptions Options = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };
        options.Converters.Add(new ProjectNodeConverter());
        options.Converters.Add(new JsonStringDictionaryConverter());
        return options;
    }

    public static string Serialize(Workspace workspace) => JsonSerializer.Serialize(workspace, Options);

    public static Workspace? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Workspace>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string SerializeProject(Project project) => JsonSerializer.Serialize(project, Options);

    public static Project? DeserializeProject(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<Project>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// Пишет только поля, положенные типу узла: папка — name/children,
/// квест — file/title/npc/daily/gate/steps. Чтение терпит отсутствие полей.
/// </summary>
internal sealed class ProjectNodeConverter : JsonConverter<ProjectNode>
{
    public override ProjectNode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var root = doc.RootElement;
        var node = new ProjectNode
        {
            Id = JsonHelp.Str(root, "id"),
            Type = JsonHelp.Str(root, "type", ProjectNode.FolderType),
            Name = JsonHelp.Str(root, "name"),
            File = JsonHelp.Str(root, "file"),
            Title = JsonHelp.Str(root, "title"),
            Npc = JsonHelp.Str(root, "npc"),
            Daily = JsonHelp.Bool(root, "daily"),
        };

        if (root.TryGetProperty("gate", out var gate) && gate.ValueKind == JsonValueKind.Object)
        {
            node.Gate = new QuestGate
            {
                Quest = JsonHelp.Str(gate, "quest"),
                Step = JsonHelp.Str(gate, "step"),
            };
        }

        foreach (var child in JsonHelp.Array(root, "children"))
        {
            node.Children.Add(child.Deserialize<ProjectNode>(options)!);
        }

        foreach (var step in JsonHelp.Array(root, "steps"))
        {
            node.Steps.Add(step.Deserialize<QuestBlock>(options)!);
        }

        return node;
    }

    public override void Write(Utf8JsonWriter writer, ProjectNode value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("id", value.Id);
        writer.WriteString("type", value.Type);
        if (value.IsFolder)
        {
            writer.WriteString("name", value.Name);
            writer.WriteStartArray("children");
            foreach (var child in value.Children)
            {
                JsonSerializer.Serialize(writer, child, options);
            }

            writer.WriteEndArray();
        }
        else
        {
            writer.WriteString("file", value.File);
            writer.WriteString("title", value.Title);
            writer.WriteString("npc", value.Npc);
            writer.WriteBoolean("daily", value.Daily);
            if (value.Gate is null)
            {
                writer.WriteNull("gate");
            }
            else
            {
                writer.WriteStartObject("gate");
                writer.WriteString("quest", value.Gate.Quest);
                writer.WriteString("step", value.Gate.Step);
                writer.WriteEndObject();
            }

            writer.WriteStartArray("steps");
            foreach (var step in value.Steps)
            {
                JsonSerializer.Serialize(writer, step, options);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }
}

/// <summary>Значения attrs всегда строки; числа/булевы из файла приводятся к тексту.</summary>
internal sealed class JsonStringDictionaryConverter : JsonConverter<Dictionary<string, string>>
{
    public override Dictionary<string, string> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        var result = new Dictionary<string, string>();
        if (doc.RootElement.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        foreach (var prop in doc.RootElement.EnumerateObject())
        {
            result[prop.Name] = JsonHelp.Scalar(prop.Value);
        }

        return result;
    }

    public override void Write(Utf8JsonWriter writer, Dictionary<string, string> value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var pair in value)
        {
            writer.WriteString(pair.Key, pair.Value);
        }

        writer.WriteEndObject();
    }
}

internal static class JsonHelp
{
    public static string Str(JsonElement obj, string name, string fallback = "") =>
        obj.TryGetProperty(name, out var value) ? Scalar(value) : fallback;

    public static bool Bool(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    public static IEnumerable<JsonElement> Array(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            yield break;
        }

        foreach (var item in value.EnumerateArray())
        {
            yield return item;
        }
    }

    public static string Scalar(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "",
        _ => value.GetRawText(),
    };
}
