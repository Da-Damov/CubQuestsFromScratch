using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace CubQuestsFromScratch.Core;

/// <summary>Атрибут тега из реестра (SPEC §5).</summary>
public sealed class TagAttribute
{
    public string Key { get; init; } = "";
    public string Ru { get; init; } = "";
    public string Type { get; init; } = "text";
    public bool Required { get; init; }
    public string Default { get; init; } = "";
    public string Placeholder { get; init; } = "";
    public string List { get; init; } = "";
    public IReadOnlyList<string>? Options { get; init; }
}

/// <summary>Тег реестра (SPEC §5).</summary>
public sealed class TagDefinition
{
    public string Name { get; init; } = "";
    public string Ru { get; init; } = "";
    public string Category { get; init; } = "";
    public string Family { get; init; } = "";
    public string Kind { get; init; } = "";
    public bool IsText { get; init; }
    public string Condition { get; init; } = "";
    public string Description { get; init; } = "";
    public IReadOnlyList<TagAttribute> Attributes { get; init; } = Array.Empty<TagAttribute>();
    public IReadOnlyList<string> Allowed { get; init; } = Array.Empty<string>();

    public bool HasText => IsText;
    public bool IsContainer => Kind == "c";
    public bool IsCondition => Family == "cond";
    public bool IsStep => Family == "step";
}

/// <summary>Реестр тегов: data/registry.xml (SPEC §5). Теги в коде не хардкодим.</summary>
public sealed class Registry
{
    public const string AttributeElement = "attribute";

    private static readonly HashSet<string> KnownTypes = new(StringComparer.Ordinal)
    {
        "text", "number", "decimal", "select", "item", "mob", "npc",
        "recipe", "quest", "step", "ui", "color", "sprite",
    };

    private readonly Dictionary<string, TagDefinition> _tags;

    private Registry(Dictionary<string, TagDefinition> tags)
    {
        _tags = tags;
        Tags = tags;
        StepTags = tags.Values.Where(t => t.IsStep).ToArray();
        ConditionTags = tags.Values.Where(t => t.IsCondition).ToArray();
    }

    public IReadOnlyDictionary<string, TagDefinition> Tags { get; }

    public IReadOnlyList<TagDefinition> StepTags { get; }

    public IReadOnlyList<TagDefinition> ConditionTags { get; }

    public TagDefinition? Find(string name) => _tags.GetValueOrDefault(name);

    public bool Contains(string name) => _tags.ContainsKey(name);

    public static Registry Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Не найден реестр тегов", path);
        }

        return Parse(File.ReadAllText(path));
    }

    public static Registry Parse(string xml)
    {
        XDocument doc;
        try
        {
            doc = XDocument.Parse(xml, LoadOptions.None);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new InvalidDataException("Реестр тегов: некорректный XML", ex);
        }

        var tags = new Dictionary<string, TagDefinition>(StringComparer.Ordinal);
        foreach (var element in doc.Root?.Elements("tag") ?? Enumerable.Empty<XElement>())
        {
            var tag = ReadTag(element);
            if (tag.Name.Length == 0)
            {
                throw new InvalidDataException("Реестр тегов: <tag> без name");
            }

            if (!tags.TryAdd(tag.Name, tag))
            {
                throw new InvalidDataException($"Реестр тегов: дубликат <{tag.Name}>");
            }
        }

        if (tags.Count == 0)
        {
            throw new InvalidDataException("Реестр тегов пуст");
        }

        return new Registry(tags);
    }

    private static TagDefinition ReadTag(XElement element)
    {
        if (element.Element("attr") is not null)
        {
            throw new InvalidDataException(
                $"Реестр тегов: <{element.Attribute("name")?.Value}> использует <attr>, нужен <{AttributeElement}>");
        }

        var attributes = element.Elements(AttributeElement).Select(ReadAttribute).ToArray();
        var allowedText = element.Element("allowed")?.Value ?? "";
        var allowed = allowedText
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToArray();

        return new TagDefinition
        {
            Name = Str(element, "name"),
            Ru = Str(element, "ru"),
            Category = Str(element, "category"),
            Family = Str(element, "family"),
            Kind = Str(element, "kind"),
            IsText = Str(element, "text") == "true",
            Condition = Str(element, "condition"),
            Description = element.Element("description")?.Value.Trim() ?? "",
            Attributes = attributes,
            Allowed = allowed,
        };
    }

    private static TagAttribute ReadAttribute(XElement element)
    {
        var key = Str(element, "key");
        if (key.Length == 0)
        {
            throw new InvalidDataException("Реестр тегов: <attribute> без key");
        }

        var type = Str(element, "type");
        if (type.Length > 0 && !KnownTypes.Contains(type))
        {
            throw new InvalidDataException($"Реестр тегов: <{key}> неизвестный type «{type}»");
        }

        var options = element.Attribute("options")?.Value
            .Split('|')
            .Select(s => s.Trim())
            .ToArray();

        return new TagAttribute
        {
            Key = key,
            Ru = Str(element, "ru") is { Length: > 0 } ru ? ru : key,
            Type = type.Length > 0 ? type : "text",
            Required = Str(element, "required") == "true",
            Default = Str(element, "default"),
            Placeholder = Str(element, "placeholder"),
            List = Str(element, "list"),
            Options = options,
        };
    }

    private static string Str(XElement element, string name) =>
        (element.Attribute(name)?.Value ?? "").Trim();
}
