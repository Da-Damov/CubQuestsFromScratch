using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI.Controls;

namespace CubQuestsFromScratch.UI;

public sealed record PaletteCategory(string Key, string Ru, string ColorHex);

public enum PalettePresetKind
{
    Plain,
    CustomStep,
    SystemStep,
    Template,
    OptionButton,
    OptionAuto,
    Rewards,
    Reward,
}

/// <summary>Карточка палитры (HTML PALETTE[i], собранная из реестра).</summary>
public sealed class PaletteEntry
{
    public int Index { get; init; }
    public string Tag { get; init; } = "";
    public string Ru { get; init; } = "";
    public bool IsSystem { get; init; }
    public PalettePresetKind PresetKind { get; init; }
    public TagDefinition? Definition { get; init; }
    public string Description => Definition?.Description ?? "";
    public bool IsAuto => PresetKind == PalettePresetKind.OptionAuto;
    public string? SystemStepId { get; init; }
}

public sealed record PaletteTarget(IList<QuestBlock> Arr, int Idx, string? ParentUid);

/// <summary>
/// Палитра блоков: поиск, категории, легенда семейств, контекст-хинт и карточки-пресеты.
/// Логика 1:1 из renderPalette/resolveTarget/SHAPES desktop-HTML.
/// </summary>
public sealed class PalettePanel : UserControl
{
    public static readonly IReadOnlyList<PaletteCategory> Categories = new[]
    {
        new PaletteCategory("step", "Шаги", "#FFAA00"),
        new PaletteCategory("tpl", "Шаблоны", "#FF7A1A"),
        new PaletteCategory("option", "Опции", "#3D8BFF"),
        new PaletteCategory("cond", "Условия", "#FF4D6D"),
        new PaletteCategory("act", "Действия", "#2FBF71"),
        new PaletteCategory("text", "Текст и иконки", "#00B8D4"),
        new PaletteCategory("journal", "Журнал", "#A855F7"),
        new PaletteCategory("reward", "Награды", "#FFD500"),
        new PaletteCategory("fx", "Эффекты и HUD", "#E452C8"),
    };

    private const string DefaultHint =
        "Выбери блок на холсте — палитра подскажет, куда вставится новый. " +
        "Ctrl+клик или рамка ЛКМ по пустому месту — несколько блоков.";

    private readonly EditorContext _context;
    private readonly TextBox _search;
    private readonly WrapPanel _chips;
    private readonly TextBlock _hint;
    private readonly StackPanel _cards;
    private readonly TextBlock _empty;
    private readonly List<Button> _cardButtons = new();
    private readonly List<Button> _chipButtons = new();
    private readonly List<PaletteEntry> _entries = new();
    private bool _syncing;

    public PalettePanel() : this(new EditorContext())
    {
    }

    public PalettePanel(EditorContext context)
    {
        _context = context;
        _entries.AddRange(BuildEntries(context.Registry));

        _search = new TextBox
        {
            PlaceholderText = "Поиск блоков…",
            Text = context.PaletteQuery,
            FontSize = 12.5,
        };
        _search.TextChanged += (_, _) =>
        {
            if (_syncing)
            {
                return;
            }

            _context.PaletteQuery = _search.Text ?? "";
            RebuildCards();
        };

        _chips = new WrapPanel();
        var allChip = MakeCategoryChip("all", "Все", null);
        _chips.Children.Add(allChip);
        foreach (var category in Categories)
        {
            _chips.Children.Add(MakeCategoryChip(category.Key, category.Ru, category.ColorHex));
        }

        var legend = new WrapPanel { Orientation = Orientation.Horizontal };
        legend.Children.Add(new TextBlock
        {
            Text = "Паз = семейство:",
            FontSize = 10.5,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        foreach (var (family, label) in new[]
                 {
                     ("step", "шаг"), ("node", "стек"), ("cond", "условие"), ("param", "параметр"),
                 })
        {
            legend.Children.Add(new PaletteShape
            {
                Family = family,
                Width = 34,
                Height = 22,
                Margin = new Thickness(3, 0, 0, 0),
            });
            legend.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 10.5,
                Foreground = Themes.TokenBrush("dim"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 0, 0),
            });
        }

        _hint = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap };
        _cards = new StackPanel { Spacing = 5 };
        _empty = new TextBlock
        {
            Text = "Нет блоков по запросу",
            Foreground = Themes.TokenBrush("dim"),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(8, 12),
        };

        var root = new StackPanel { Spacing = 9 };
        root.Children.Add(_search);
        root.Children.Add(_chips);
        root.Children.Add(legend);
        root.Children.Add(_hint);
        root.Children.Add(_cards);
        root.Children.Add(_empty);

        Content = new ScrollViewer { Content = root };

        context.Changed += OnContextChanged;
        context.Selection.Changed += (_, _) => RebuildCards();
        context.Selection.Changed += (_, _) => UpdateHint();
        UpdateHint();
        RebuildCards();
    }

    public EditorContext Context => _context;

    public Registry Registry
    {
        get => _context.Registry;
        set
        {
            if (!ReferenceEquals(_context.Registry, value))
            {
                throw new InvalidOperationException("Реестр задаётся через EditorContext");
            }
        }
    }

    public event Action? Inserted;

    public IReadOnlyList<PaletteEntry> Entries => _entries;

    public IReadOnlyList<Button> Cards => _cardButtons;

    public IReadOnlyList<Button> CategoryChips => _chipButtons;

    public TextBox SearchBox => _search;

    public string Query
    {
        get => _context.PaletteQuery;
        set
        {
            _context.PaletteQuery = value;
            _syncing = true;
            _search.Text = value;
            _syncing = false;
            RebuildCards();
        }
    }

    public string Category
    {
        get => _context.PaletteCategory;
        set
        {
            _context.PaletteCategory = value;
            RebuildCards();
        }
    }

    public string ContextHintText => _hint.Text ?? "";

    public string EmptyText => _empty.Text ?? "";

    public PaletteTarget? ResolveTarget(string tag) => ResolveTarget(_context.ActiveQuest, tag, _context.Selection, _context.Registry);

    /// <summary>resolveTarget(tag) из desktop-HTML.</summary>
    public static PaletteTarget? ResolveTarget(
        ProjectNode? quest,
        string tag,
        Selection selection,
        Registry registry)
    {
        if (quest is null)
        {
            return null;
        }

        var definition = registry.Find(tag);
        if (definition?.IsStep == true)
        {
            var idx = quest.Steps.ToList().FindIndex(s => Attr(s, "id") == "#end");
            if (idx < 0)
            {
                idx = quest.Steps.Count;
            }

            if (selection.CurrentId is { Length: > 0 } selectedId)
            {
                var found = QuestTree.Find(quest.Steps, selectedId);
                if (found is not null && found.Value.Parent is null &&
                    registry.Find(found.Value.Node.Tag)?.IsStep == true)
                {
                    idx = found.Value.Idx + 1;
                }
            }

            return new PaletteTarget(quest.Steps, idx, null);
        }

        if (selection.CurrentId is not { Length: > 0 } blockId)
        {
            return null;
        }

        var block = QuestTree.Find(quest.Steps, blockId);
        if (block is null)
        {
            return null;
        }

        var selectedDefinition = registry.Find(block.Value.Node.Tag);
        if (selectedDefinition?.Allowed.Contains(tag, StringComparer.Ordinal) == true)
        {
            return new PaletteTarget(block.Value.Node.Children, block.Value.Node.Children.Count, block.Value.Node.Id);
        }

        if (block.Value.Parent is { } parent)
        {
            var parentDefinition = registry.Find(parent.Tag);
            if (parentDefinition?.Allowed.Contains(tag, StringComparer.Ordinal) == true)
            {
                return new PaletteTarget(parent.Children, block.Value.Idx + 1, parent.Id);
            }
        }

        return null;
    }

    public QuestBlock CreateNode(PaletteEntry entry, ProjectNode quest)
    {
        var registry = _context.Registry;
        var tag = entry.Tag;

        switch (entry.PresetKind)
        {
            case PalettePresetKind.SystemStep:
                return new QuestBlock
                {
                    Id = BlockId.New(),
                    Tag = "step",
                    Attrs = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["id"] = entry.SystemStepId ?? tag,
                    },
                };

            case PalettePresetKind.CustomStep:
                return MakeStep(entry, quest, new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["id"] = "new_step",
                }, new[]
                {
                    NewBlock("desc", new Dictionary<string, string>(), "Текст шага"),
                    NewBlock("option", new Dictionary<string, string> { ["to"] = "#close", ["text"] = "Ок" }),
                });

            case PalettePresetKind.Template:
            {
                var def = registry.Find(tag);
                var conditionTag = def?.Condition ?? "";
                return MakeStep(entry, quest, new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["id"] = "new_" + tag,
                }, new[]
                {
                    NewBlock("intro", new Dictionary<string, string>(), "Задание…"),
                    NewBlock("desc", new Dictionary<string, string>(), "Ещё не выполнено…"),
                    NewBlock("finish", new Dictionary<string, string>(), "Отлично!"),
                    MakeTemplateCondition(conditionTag),
                    NewBlock("rewards", new Dictionary<string, string>(), "", new[]
                    {
                        NewBlock("reward", new Dictionary<string, string>
                        {
                            ["mode"] = "exp",
                            ["exp"] = "50",
                        }),
                    }),
                    NewBlock("option", new Dictionary<string, string> { ["to"] = "#end", ["text"] = "Ок" }),
                });
            }

            case PalettePresetKind.OptionButton:
                return NewBlock("option", new Dictionary<string, string> { ["to"] = "#close", ["text"] = "Ок" });

            case PalettePresetKind.OptionAuto:
                return NewBlock("option", new Dictionary<string, string> { ["auto"] = "", ["check"] = "0.5" });

            case PalettePresetKind.Rewards:
                return NewBlock("rewards", new Dictionary<string, string> { ["type"] = "Display" });

            case PalettePresetKind.Reward:
                return NewBlock("reward", new Dictionary<string, string> { ["mode"] = "exp", ["exp"] = "100" });

            default:
                return NewBlock(tag, new Dictionary<string, string>());
        }
    }

    private QuestBlock MakeStep(
        PaletteEntry entry,
        ProjectNode quest,
        Dictionary<string, string> attrs,
        IEnumerable<QuestBlock> children)
    {
        var id = UniqStepId(quest, attrs.GetValueOrDefault("id") ?? "new_step");
        attrs["id"] = id;
        var node = NewBlock("step", attrs, "", children);
        return node;
    }

    private static QuestBlock MakeTemplateCondition(string conditionTag)
    {
        return conditionTag switch
        {
            "kill" => NewBlock("kill", new Dictionary<string, string> { ["enemy"] = "Spider", ["count"] = "2" }),
            "craft" => NewBlock("craft", new Dictionary<string, string>
            {
                ["name"] = "Axe", ["type"] = "Table", ["count"] = "1",
            }),
            "consume" => NewBlock("consume", new Dictionary<string, string>
            {
                ["target"] = "Player", ["item"] = "Apple", ["count"] = "1",
            }),
            _ => NewBlock(conditionTag.Length > 0 ? conditionTag : "collect",
                new Dictionary<string, string> { ["item"] = "Apple", ["count"] = "3" }),
        };
    }

    private static QuestBlock NewBlock(
        string tag,
        Dictionary<string, string> attrs,
        string text = "",
        IEnumerable<QuestBlock>? children = null) => new()
    {
        Id = BlockId.New(),
        Tag = tag,
        Attrs = attrs,
        Text = text,
        Children = children?.ToList() ?? new List<QuestBlock>(),
    };

    public static string UniqStepId(ProjectNode quest, string baseId)
    {
        var ids = new HashSet<string>(
            quest.Steps.Select(s => Attr(s, "id")).Where(x => x.Length > 0),
            StringComparer.Ordinal);
        var i = 1;
        var id = baseId;
        while (ids.Contains(id))
        {
            id = baseId + "_" + (++i);
        }

        return id;
    }

    /// <summary>Клик по карточке палитры (insertPal).</summary>
    public bool Insert(int index)
    {
        if (index < 0 || index >= _entries.Count)
        {
            return false;
        }

        return Insert(_entries[index]);
    }

    public bool Insert(PaletteEntry entry)
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            _context.Notify("Открой квест");
            return false;
        }

        if (entry.IsSystem)
        {
            var id = entry.SystemStepId ?? entry.Tag;
            if (quest.Steps.Any(s => Attr(s, "id") == id))
            {
                _context.Notify($"Шаг {id} уже есть в квесте");
                return false;
            }

            var sysNode = new QuestBlock
            {
                Id = BlockId.New(),
                Tag = "step",
                Attrs = new Dictionary<string, string>(StringComparer.Ordinal) { ["id"] = id },
            };

            _context.Commit(() => quest.Steps.Add(sysNode));
            _context.Selection.Set(sysNode.Id);
            _context.RightTab = "ins";
            _context.Refresh();
            _context.Notify("Добавлено: " + entry.Ru);
            Inserted?.Invoke();
            return true;
        }

        var target = ResolveTarget(entry.Tag);
        if (target is null)
        {
            var isStep = _context.Registry.Find(entry.Tag)?.IsStep == true;
            _context.Notify(isStep
                ? "Открой квест"
                : "Сначала выбери контейнер (шаг, опцию, info…) на холсте");
            return false;
        }

        var node = CreateNode(entry, quest);
        _context.Commit(() => target.Arr.Insert(Math.Min(target.Idx, target.Arr.Count), node));
        _context.Selection.Set(node.Id);
        _context.RightTab = "ins";
        _context.Refresh();
        _context.Notify("Добавлено: " + (entry.Ru.Length > 0 ? entry.Ru : _context.Registry.Find(entry.Tag)?.Ru ?? entry.Tag));
        Inserted?.Invoke();
        return true;
    }

    private void OnContextChanged()
    {
        UpdateHint();
        RebuildCards();
    }

    private void UpdateHint()
    {
        var selection = _context.Selection;
        var quest = _context.ActiveQuest;
        string plain;
        var inlines = new InlineCollection();

        if (selection.Ids.Count > 1)
        {
            plain = $"Выбрано {selection.Ids.Count} блоков — перетащи любой из них, чтобы перенести все.";
            inlines.Add(new Run("Выбрано "));
            inlines.Add(new Run(selection.Ids.Count.ToString()) { FontWeight = FontWeight.Bold });
            inlines.Add(new Run(" блоков — перетащи любой из них, чтобы перенести все."));
        }
        else if (selection.CurrentId is { Length: > 0 } blockId && quest is not null &&
                 QuestTree.Find(quest.Steps, blockId) is { } found)
        {
            var definition = _context.Registry.Find(found.Node.Tag);
            var ru = definition?.Ru ?? found.Node.Tag;
            var sum = BlockSummary.Sum(found.Node, definition ?? new TagDefinition { Name = found.Node.Tag });
            if (sum.Length > 40)
            {
                sum = sum[..40];
            }

            plain = $"Контекст: {ru} {sum}";
            inlines.Add(new Run("Контекст: "));
            inlines.Add(new Run(ru) { FontWeight = FontWeight.Bold });
            inlines.Add(new Run(" " + sum));
        }
        else if (selection.IsQuestSelected)
        {
            plain = "Контекст: квест — новые шаги встанут перед #end.";
            inlines.Add(new Run("Контекст: "));
            inlines.Add(new Run("квест") { FontWeight = FontWeight.Bold });
            inlines.Add(new Run(" — новые шаги встанут перед #end."));
        }
        else
        {
            plain = DefaultHint;
            inlines.Add(new Run(DefaultHint));
        }

        _hint.Text = plain;
        _hint.Inlines = inlines;
        _hint.Foreground = Themes.TokenBrush("dim");
    }

    private void RebuildCards()
    {
        _cardButtons.Clear();
        _cards.Children.Clear();

        var query = _context.PaletteQuery.Trim().ToLowerInvariant();
        var category = _context.PaletteCategory;
        var activeQuest = _context.ActiveQuest;

        foreach (var entry in _entries)
        {
            var definition = entry.Definition;
            if (category != "all" && definition?.Category != category)
            {
                continue;
            }

            if (query.Length > 0 && !(entry.Ru + " " + entry.Tag).ToLowerInvariant().Contains(query, StringComparison.Ordinal))
            {
                continue;
            }

            var ok = entry.IsSystem ? activeQuest is not null : ResolveTarget(entry.Tag) is not null;
            var tint = entry.IsAuto
                ? Themes.ParseColor("#6E5BFF")
                : definition is null
                    ? Themes.TokenColor("c-step")
                    : BlockFactory.TintOf(definition);

            var button = MakeCard(entry, tint, ok);
            _cards.Children.Add(button);
            _cardButtons.Add(button);
        }

        _empty.IsVisible = _cardButtons.Count == 0;

        for (var i = 0; i < _chipButtons.Count; i++)
        {
            var chip = _chipButtons[i];
            var key = (string?)chip.Tag ?? "all";
            var on = key == category;
            chip.Background = on ? Themes.TokenBrush("sf2") : Brushes.Transparent;
            chip.BorderBrush = on ? Themes.TokenBrush("acc") : Themes.TokenBrush("line");
            if (chip.Content is TextBlock tb)
            {
                tb.Foreground = on ? Themes.TokenBrush("tx") : Themes.TokenBrush("dim");
            }
        }
    }

    private Button MakeCategoryChip(string key, string label, string? colorHex)
    {
        var tb = new TextBlock
        {
            Text = label,
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
        };

        var button = new Button
        {
            Content = tb,
            Tag = key,
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(7),
            BorderThickness = new Thickness(1),
            Background = Brushes.Transparent,
            BorderBrush = Themes.TokenBrush("line"),
        };
        if (colorHex is not null)
        {
            button.BorderBrush = new SolidColorBrush(Themes.ParseColor(colorHex));
        }

        button.Click += (_, _) =>
        {
            _context.PaletteCategory = key;
            RebuildCards();
        };
        _chipButtons.Add(button);
        return button;
    }

    private Button MakeCard(PaletteEntry entry, Color tint, bool ok)
    {
        var family = entry.Definition?.Family ?? (entry.Tag == "step" ? "step" : "node");
        if (entry.Definition is null)
        {
            family = "step";
        }

        var shapeColor = entry.PresetKind is PalettePresetKind.CustomStep or PalettePresetKind.SystemStep or PalettePresetKind.Template
            ? Themes.TokenColor("c-step")
            : tint;

        var shape = new PaletteShape
        {
            Family = family,
            TintColor = shapeColor,
            Width = 34,
            Height = 22,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var textPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        textPanel.Children.Add(new TextBlock
        {
            Text = entry.Ru,
            FontSize = 12,
            FontWeight = FontWeight.Bold,
            Foreground = Themes.TokenBrush("tx"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        textPanel.Children.Add(new TextBlock
        {
            Text = $"<{entry.Tag}>",
            FontSize = 10.5,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
        });

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
        };
        grid.Children.Add(shape);
        Grid.SetColumn(shape, 0);
        grid.Children.Add(textPanel);
        Grid.SetColumn(textPanel, 1);
        var plus = new TextBlock
        {
            Text = Icons.Glyph(Icons.Kind.Plus),
            FontFamily = new FontFamily(Themes.IconFontUri),
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        grid.Children.Add(plus);
        Grid.SetColumn(plus, 2);

        var button = new Button
        {
            Content = grid,
            Tag = entry,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(8, 6),
            CornerRadius = new CornerRadius(8),
            Background = Themes.TokenBrush("sf2"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            Opacity = ok ? 1 : 0.45,
        };
        ToolTip.SetTip(button, entry.Description);
        button.Click += (_, _) => Insert(entry);
        return button;
    }

    private static IReadOnlyList<PaletteEntry> BuildEntries(Registry registry)
    {
        var list = new List<PaletteEntry>();
        var stepDef = registry.Find("step");

        Add(new PaletteEntry
        {
            Tag = "step",
            Ru = "Свой шаг",
            PresetKind = PalettePresetKind.CustomStep,
            Definition = stepDef,
        });

        foreach (var sys in new[] { "#end", "#end_dark_side" })
        {
            Add(new PaletteEntry
            {
                Tag = "step",
                Ru = "Шаг " + sys,
                IsSystem = true,
                PresetKind = PalettePresetKind.SystemStep,
                SystemStepId = sys,
                Definition = stepDef,
            });
        }

        foreach (var tag in registry.Tags.Values.Where(t => t.IsStep && t.Condition.Length > 0))
        {
            Add(new PaletteEntry
            {
                Tag = tag.Name,
                Ru = tag.Ru,
                PresetKind = PalettePresetKind.Template,
                Definition = tag,
            });
        }

        var optionDef = registry.Find("option");
        Add(new PaletteEntry
        {
            Tag = "option",
            Ru = "Кнопка",
            PresetKind = PalettePresetKind.OptionButton,
            Definition = optionDef,
        });
        Add(new PaletteEntry
        {
            Tag = "option",
            Ru = "Авто-опция",
            PresetKind = PalettePresetKind.OptionAuto,
            Definition = optionDef,
        });

        foreach (var tag in registry.Tags.Values)
        {
            if (tag.IsStep || tag.Name == "option")
            {
                continue;
            }

            var kind = tag.Name == "rewards"
                ? PalettePresetKind.Rewards
                : tag.Name == "reward"
                    ? PalettePresetKind.Reward
                    : PalettePresetKind.Plain;

            Add(new PaletteEntry
            {
                Tag = tag.Name,
                Ru = tag.Ru,
                PresetKind = kind,
                Definition = tag,
            });
        }

        return list;

        void Add(PaletteEntry entry)
        {
            entry = new PaletteEntry
            {
                Index = list.Count,
                Tag = entry.Tag,
                Ru = entry.Ru,
                IsSystem = entry.IsSystem,
                PresetKind = entry.PresetKind,
                SystemStepId = entry.SystemStepId,
                Definition = entry.Definition,
            };
            list.Add(entry);
        }
    }

    private static string Attr(QuestBlock block, string key) =>
        block.Attrs.TryGetValue(key, out var value) ? value : "";
}

/// <summary>Мини-силуэт семейства блоков (SVG SHAPES из HTML, viewBox 34×22).</summary>
public sealed class PaletteShape : Control
{
    private static readonly Point[] StepPoints =
    {
        new(1, 2), new(8, 2), new(11, 5), new(19, 5), new(22, 2), new(33, 2),
        new(33, 15), new(22, 15), new(19, 18), new(11, 18), new(8, 15), new(1, 15),
    };

    private static readonly Point[] NodePoints =
    {
        new(1, 2), new(6, 2), new(8, 5), new(14, 5), new(16, 2), new(33, 2),
        new(33, 15), new(16, 15), new(14, 18), new(8, 18), new(6, 15), new(1, 15),
    };

    private static readonly Point[] ParamPoints =
    {
        new(1, 2), new(18, 2), new(20, 5), new(26, 5), new(28, 2), new(33, 2),
        new(33, 15), new(28, 15), new(26, 18), new(20, 18), new(18, 15), new(1, 15),
    };

    private static readonly Point[] CondMarkPoints =
    {
        new(4, 6), new(8, 6), new(10, 9.5), new(8, 13), new(4, 13), new(2, 9.5),
    };

    public string Family { get; set; } = "node";

    public Color? TintColor { get; set; }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var color = TintColor ?? Family switch
        {
            "step" => Themes.TokenColor("c-step"),
            "cond" => Themes.TokenColor("c-cond"),
            "param" => Themes.TokenColor("c-fx"),
            _ => Themes.TokenColor("c-text"),
        };

        var points = Family switch
        {
            "step" => StepPoints,
            "param" => ParamPoints,
            _ => NodePoints,
        };

        context.DrawGeometry(new SolidColorBrush(color), null, Build(points));
        if (Family == "cond")
        {
            context.DrawGeometry(new SolidColorBrush(Color.FromArgb(191, 255, 255, 255)), null,
                Build(CondMarkPoints));
        }
    }

    private static StreamGeometry Build(IReadOnlyList<Point> points)
    {
        var geometry = new StreamGeometry();
        using var ctx = geometry.Open();
        ctx.BeginFigure(points[0], true);
        for (var i = 1; i < points.Count; i++)
        {
            ctx.LineTo(points[i]);
        }

        ctx.EndFigure(true);
        return geometry;
    }
}
