using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI.Controls;

namespace CubQuestsFromScratch.UI;

/// <summary>Описание видимого поля инспектора (для тестов и хоста).</summary>
public sealed record InspectorFieldInfo(
    string Key,
    string Ru,
    string Type,
    bool Required,
    string List,
    Control Control,
    bool IsDisabled = false,
    bool IsDataPicker = false,
    IReadOnlyList<string>? Options = null);

/// <summary>Двойная интерпретация data (SPEC §7): цвет 0..63 и номер моба.</summary>
public sealed record DataInterpretation(
    bool HasColor,
    string? ColorHex,
    bool HasMob,
    string? MobLabel);

public sealed record DataColorOption(int Id, string Hex);

public sealed record DataMobOption(int Id, string Ru, string Name, string Label);

/// <summary>
/// Инспектор: сводка/настройки квеста, multiselect-действия, поля по type реестра,
/// seg option/reward, цветной редактор с HSV-пикером, двойной data-пикер (SPEC §7).
/// Логика 1:1 из inspectorHTML/fieldHTML/cpickerHTML и обработчиков change/click.
/// </summary>
public sealed class InspectorPanel : UserControl
{
    private sealed record SelectOption(string Value, string Label)
    {
        public override string ToString() => Label;
    }

    private readonly EditorContext _context;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _body;
    private readonly List<InspectorFieldInfo> _fields = new();
    private readonly List<Button> _actionButtons = new();
    private readonly List<Button> _segButtons = new();
    private readonly List<Button> _dataColorButtons = new();
    private readonly List<Button> _dataMobButtons = new();
    private readonly List<DataColorOption> _dataColors;
    private readonly List<DataMobOption> _dataMobs;

    private bool _building;
    private bool _syncingPick;
    private string? _dataPickerMode;
    private string _dataMobQuery = "";
    private TextBox? _dataMobQueryBox;
    private StackPanel? _dataMobList;

    private ColoredTextEditor? _textEditor;
    private string? _editorBlockId;
    private HsvPicker? _colorPicker;
    private Border? _pickSwatch;
    private TextBox? _pickHexBox;

    public InspectorPanel() : this(new EditorContext())
    {
    }

    public InspectorPanel(EditorContext context)
    {
        _context = context;
        _dataColors = LoadDataColors(context.Dictionaries);
        _dataMobs = LoadDataMobs(context.Dictionaries);

        _body = new StackPanel
        {
            Margin = new Thickness(10),
            Spacing = 10,
        };
        _scroll = new ScrollViewer { Content = _body };
        Content = _scroll;

        context.Changed += OnContextChanged;
        context.Selection.Changed += OnSelectionChanged;

        Rebuild();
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

    public IReadOnlyList<InspectorFieldInfo> Fields => _fields;

    public IReadOnlyList<Button> ActionButtons => _actionButtons;

    public IReadOnlyList<Button> SegButtons => _segButtons;

    public IReadOnlyList<DataColorOption> DataColors => _dataColors;

    public IReadOnlyList<DataMobOption> DataMobs => _dataMobs;

    public IReadOnlyList<Button> DataColorButtons => _dataColorButtons;

    public IReadOnlyList<Button> DataMobButtons => _dataMobButtons;

    public ColoredTextEditor? TextEditor => _textEditor;

    public HsvPicker? ColorPicker => _colorPicker;

    public string? DataPickerMode => _dataPickerMode;

    public string DataColorInfo { get; private set; } = "";

    public string DataMobInfo { get; private set; } = "";

    public string DataMobQuery
    {
        get => _dataMobQuery;
        set
        {
            _dataMobQuery = value ?? "";
            if (_dataMobQueryBox is not null && _dataMobQueryBox.Text != _dataMobQuery)
            {
                _dataMobQueryBox.Text = _dataMobQuery;
            }

            UpdateDataMobList();
        }
    }

    public InspectorFieldInfo? Field(string key) =>
        _fields.FirstOrDefault(f => f.Key == key);

    public IEnumerable<string> Texts() =>
        Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(this)
            .OfType<TextBlock>()
            .Select(t => t.Text ?? "");

    public void OpenDataPicker(string? mode)
    {
        _dataPickerMode = mode;
        Rebuild();
    }

    public void ToggleColorPicker()
    {
        _context.ColorPickerOpen = !_context.ColorPickerOpen;
        _context.Refresh();
    }

    // ── Команды модели (HTML change/click handlers) ──

    public bool SetPickHex(string hex)
    {
        var value = (hex ?? "").Trim();
        if (value.Length > 0 && !value.StartsWith("#", StringComparison.Ordinal))
        {
            value = "#" + value;
        }

        if (!IsHex(value))
        {
            _context.Notify("Нужен HEX вида #FFAA00");
            if (_pickHexBox is not null)
            {
                _pickHexBox.Text = _context.PickHex;
            }

            return false;
        }

        _context.SetPick(value.ToUpperInvariant());
        if (_pickHexBox is not null && _pickHexBox.Text != _context.PickHex)
        {
            _pickHexBox.Text = _context.PickHex;
        }

        if (_pickSwatch is not null)
        {
            _pickSwatch.Background = new SolidColorBrush(Themes.ParseColor(_context.PickHex));
        }

        if (_colorPicker is not null)
        {
            _syncingPick = true;
            _colorPicker.Hsv = _context.PickHsv;
            _colorPicker.SelectHex(_context.PickHex);
            _syncingPick = false;
        }

        return true;
    }

    public bool SetQuestField(string key, string value)
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            return false;
        }

        value ??= "";
        if (key == "file")
        {
            var file = value.Trim();
            if (file.Length > 0 && !file.EndsWith(".xml", StringComparison.Ordinal))
            {
                file += ".xml";
            }

            if (file.Length == 0 || file.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) >= 0)
            {
                _context.Notify("Недопустимое имя файла");
                Rebuild();
                return false;
            }

            if (ProjectTree.AllQuests(_context.ActiveProject!.Tree)
                .Any(x => !ReferenceEquals(x.Quest, quest) && x.Quest.File == file))
            {
                _context.Notify("Файл с таким именом уже есть");
                Rebuild();
                return false;
            }

            _context.Commit(() => quest.File = file);
            return true;
        }

        if (key.StartsWith("gate.", StringComparison.Ordinal))
        {
            var sub = key["gate.".Length..];
            _context.Commit(() =>
            {
                quest.Gate ??= new QuestGate();
                if (sub == "quest")
                {
                    quest.Gate.Quest = value;
                }
                else
                {
                    quest.Gate.Step = value;
                }

                if (quest.Gate.IsEmpty)
                {
                    quest.Gate = null;
                }
            });
            return true;
        }

        switch (key)
        {
            case "title":
                _context.Commit(() => quest.Title = value);
                return true;
            case "npc":
                _context.Commit(() => quest.Npc = value);
                return true;
            case "daily":
                _context.Commit(() => quest.Daily = value == "true" || value == "1");
                return true;
            default:
                return false;
        }
    }

    public bool SetQuestDaily(bool daily)
    {
        if (_context.ActiveQuest is not { } quest)
        {
            return false;
        }

        _context.Commit(() => quest.Daily = daily);
        return true;
    }

    public bool SetAttribute(string blockId, string key, string value)
    {
        var quest = _context.ActiveQuest!;
        var blockIdLocal = blockId;
        value ??= "";
        var found = QuestTree.Find(quest.Steps, blockIdLocal);
        if (found is null)
        {
            return false;
        }

        var node = found.Value.Node;
        if (key == "__text")
        {
            _context.Commit(() => node.Text = value);
            return true;
        }

        if (node.Tag == "step" && key == "id")
        {
            var old = Attr(node, "id");
            if (value.Trim().Length == 0 || (QuestValidator.SystemSteps.Contains(value, StringComparer.Ordinal) &&
                                              !QuestValidator.SystemSteps.Contains(old, StringComparer.Ordinal)))
            {
                _context.Notify("Недопустимый id");
                Rebuild();
                return false;
            }

            if (quest.Steps.Any(s => !ReferenceEquals(s, node) && Attr(s, "id") == value))
            {
                _context.Notify("Такой id уже есть в квесте");
                Rebuild();
                return false;
            }

            _context.Commit(() =>
            {
                node.Attrs["id"] = value;
                foreach (var x in QuestTree.Walk(quest.Steps))
                {
                    if (x.Tag != "option")
                    {
                        continue;
                    }

                    if (Attr(x, "to") == old)
                    {
                        x.Attrs["to"] = value;
                    }

                    if (Attr(x, "auto") == old)
                    {
                        x.Attrs["auto"] = value;
                    }
                }
            });
            _context.Notify("id обновлён, ссылки переписаны");
            return true;
        }

        _context.Commit(() =>
        {
            node.Attrs[key] = value;
            if (node.Tag == "image" && key == "atlas")
            {
                var sprites = SpritesForAtlas(value);
                node.Attrs["sprite"] = sprites.Count > 0 ? sprites[0] : "";
            }
        });
        return true;
    }

    public bool SetOptionMode(string blockId, string mode)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, blockId);
        if (found is null)
        {
            return false;
        }

        var node = found.Value.Node;
        var toAuto = mode == "auto";
        _context.Commit(() =>
        {
            if (toAuto)
            {
                node.Attrs.Remove("to");
                node.Attrs.Remove("text");
                if (!node.Attrs.TryGetValue("auto", out var auto) || string.IsNullOrEmpty(auto))
                {
                    node.Attrs["auto"] = "";
                }

                if (!node.Attrs.TryGetValue("check", out var check) || string.IsNullOrEmpty(check))
                {
                    node.Attrs["check"] = "0.5";
                }
            }
            else
            {
                node.Attrs.Remove("auto");
                node.Attrs.Remove("check");
                node.Attrs.Remove("start");
                node.Attrs["to"] = "#close";
                if (!node.Attrs.TryGetValue("text", out var text) || string.IsNullOrEmpty(text))
                {
                    node.Attrs["text"] = "Ок";
                }
            }
        });
        return true;
    }

    public bool SetRewardMode(string blockId, string mode)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, blockId);
        if (found is null)
        {
            return false;
        }

        var node = found.Value.Node;
        _context.Commit(() =>
        {
            node.Attrs["mode"] = mode;
            if (mode == "exp" &&
                (!node.Attrs.TryGetValue("exp", out var exp) || string.IsNullOrEmpty(exp)))
            {
                node.Attrs["exp"] = "100";
            }
        });
        return true;
    }

    public bool ShiftBlock(string id, int dir)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, id);
        if (found is null)
        {
            return false;
        }

        var f = found.Value;
        var j = f.Idx + dir;
        if (j < 0 || j >= f.Arr.Count)
        {
            return false;
        }

        _context.Commit(() =>
        {
            f.Arr.RemoveAt(f.Idx);
            f.Arr.Insert(j, f.Node);
        });
        return true;
    }

    public bool DuplicateBlock(string id)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, id);
        if (found is null)
        {
            return false;
        }

        var node = found.Value.Node;
        if (IsSystemStep(node))
        {
            return false;
        }

        var copy = CloneNode(node);
        if (_context.Registry.Find(copy.Tag)?.IsStep == true)
        {
            var baseId = Attr(copy, "id") is { Length: > 0 } b ? b : "step";
            copy.Attrs["id"] = PalettePanel.UniqStepId(quest!, baseId + "_copy");
        }

        _context.Commit(() => found.Value.Arr.Insert(found.Value.Idx + 1, copy));
        _context.Selection.Set(copy.Id);
        _context.Refresh();
        _context.Notify("Дубликат создан");
        return true;
    }

    public bool DeleteBlock(string id)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, id);
        if (found is null)
        {
            return false;
        }

        var node = found.Value.Node;
        if (IsSystemStep(node))
        {
            _context.Notify("Системный шаг удалить нельзя");
            return false;
        }

        var f = found.Value;
        _context.Commit(() =>
        {
            f.Arr.RemoveAt(f.Idx);
            if (_context.Selection.Contains(id))
            {
                var rest = _context.Selection.Ids.Where(x => x != id).ToList();
                if (rest.Count > 0)
                {
                    _context.Selection.SetMany(rest);
                }
                else
                {
                    _context.Selection.Clear();
                }
            }
        });
        _context.Notify("Блок удалён", "Отменить", UndoAction);
        return true;
    }

    public bool DuplicateSelected()
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            return false;
        }

        var tops = _context.Selection.TopSelected(quest.Steps)
            .Where(id =>
            {
                var f = QuestTree.Find(quest.Steps, id);
                return f is not null && !IsSystemStep(f.Value.Node);
            })
            .ToList();
        if (tops.Count == 0)
        {
            _context.Notify("Системные шаги нельзя дублировать");
            return false;
        }

        var newIds = new List<string>();
        _context.Commit(() =>
        {
            for (var i = tops.Count - 1; i >= 0; i--)
            {
                var f = QuestTree.Find(quest.Steps, tops[i]);
                if (f is null)
                {
                    continue;
                }

                var copy = CloneNode(f.Value.Node);
                if (_context.Registry.Find(copy.Tag)?.IsStep == true)
                {
                    var baseId = Attr(copy, "id") is { Length: > 0 } b ? b : "step";
                    copy.Attrs["id"] = PalettePanel.UniqStepId(quest, baseId + "_copy");
                }

                f.Value.Arr.Insert(f.Value.Idx + 1, copy);
                newIds.Insert(0, copy.Id);
            }
        });
        _context.Selection.SetMany(newIds);
        _context.Refresh();
        _context.Notify($"Дублировано: {newIds.Count}");
        return true;
    }

    public bool DeleteSelected()
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            return false;
        }

        var tops = _context.Selection.TopSelected(quest.Steps)
            .Where(id =>
            {
                var f = QuestTree.Find(quest.Steps, id);
                return f is not null && !IsSystemStep(f.Value.Node);
            })
            .ToList();
        if (tops.Count == 0)
        {
            _context.Notify("Системные шаги удалить нельзя");
            return false;
        }

        var count = tops.Count;
        _context.Commit(() =>
        {
            foreach (var id in tops)
            {
                var f = QuestTree.Find(quest.Steps, id);
                if (f is not null)
                {
                    f.Value.Arr.RemoveAt(f.Value.Idx);
                }
            }

            _context.Selection.Clear();
        });
        _context.Notify($"Удалено блоков: {count}", "Отменить", UndoAction);
        return true;
    }

    public void ClearSelection()
    {
        _context.Selection.Clear();
        _context.Refresh();
    }

    public bool InsertColor(string blockId, int selectionStart, int selectionEnd)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, blockId);
        if (found is null)
        {
            return false;
        }

        var node = found.Value.Node;
        var text = EditorTextFor(blockId);
        var (selS, selE) = EditorSelectionFor(blockId, selectionStart, selectionEnd);
        var s = Math.Clamp(selS, 0, text.Length);
        var e = Math.Clamp(selE, s, text.Length);
        var piece = text[s..e];
        if (piece.Length == 0)
        {
            piece = "текст";
        }

        var hex = _context.PickHex.TrimStart('#').ToUpperInvariant();
        var next = text[..s] + $"[{hex}]{piece}[-]" + text[e..];
        _context.Commit(() => node.Text = next);
        return true;
    }

    public bool InsertNewline(string blockId, int selectionStart, int selectionEnd)
    {
        var quest = _context.ActiveQuest;
        var found = quest is null ? null : QuestTree.Find(quest.Steps, blockId);
        if (found is null)
        {
            return false;
        }

        var node = found.Value.Node;
        var text = EditorTextFor(blockId);
        var (selS, selE) = EditorSelectionFor(blockId, selectionStart, selectionEnd);
        var s = Math.Clamp(selS, 0, text.Length);
        var e = Math.Clamp(selE, s, text.Length);
        var next = text[..s] + "\n" + text[e..];
        _context.Commit(() => node.Text = next);
        return true;
    }

    public bool AddStep()
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            _context.Notify("Сначала создай квест");
            return false;
        }

        var node = new QuestBlock
        {
            Id = BlockId.New(),
            Tag = "step",
            Attrs = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["id"] = PalettePanel.UniqStepId(quest, "new_step"),
            },
            Children =
            {
                new QuestBlock { Id = BlockId.New(), Tag = "desc", Text = "Текст шага" },
                new QuestBlock
                {
                    Id = BlockId.New(),
                    Tag = "option",
                    Attrs = new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["to"] = "#close",
                        ["text"] = "Ок",
                    },
                },
            },
        };

        _context.Commit(() =>
        {
            var idx = quest.Steps.FindIndex(s => Attr(s, "id") == "#end");
            if (idx < 0)
            {
                idx = quest.Steps.Count;
            }

            quest.Steps.Insert(idx, node);
        });
        _context.Selection.Set(node.Id);
        _context.RightTab = "ins";
        _context.Refresh();
        _context.Notify("Шаг добавлен");
        return true;
    }

    public void ShowQuestProps()
    {
        _context.Selection.SelectQuest();
        _context.RightTab = "ins";
        _context.Refresh();
    }

    public void UndoAction()
    {
        if (_context.Store.Undo())
        {
            PruneSelection();
            _context.Refresh();
        }
    }

    public DataInterpretation DescribeData(string? raw)
    {
        if (!int.TryParse((raw ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
        {
            return new DataInterpretation(false, null, false, null);
        }

        string? hex = null;
        if (n >= 0 && n <= 63)
        {
            hex = _dataColors.FirstOrDefault(c => c.Id == n)?.Hex;
        }

        var mob = _dataMobs.FirstOrDefault(m => m.Id == n);
        return new DataInterpretation(
            hex is not null,
            hex,
            mob is not null,
            mob?.Label);
    }

    public IReadOnlyList<string> SpritesForAtlas(string atlas)
    {
        var dict = _context.Dictionaries.Get("sprites");
        if (dict is null)
        {
            return Array.Empty<string>();
        }

        return dict.Rows
            .Where(r => r.Values.TryGetValue("atlas", out var a) && string.Equals(a, atlas, StringComparison.Ordinal))
            .Select(r => r.Name)
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    // ── Построение UI ──

    private void OnSelectionChanged(object? sender, EventArgs e)
    {
        _dataPickerMode = null;
        _dataMobQuery = "";
        Rebuild();
    }

    private void OnContextChanged()
    {
        Rebuild();
    }

    private void Rebuild()
    {
        if (_building)
        {
            return;
        }

        _building = true;
        var scrollY = _scroll.Offset.Y;
        _fields.Clear();
        _actionButtons.Clear();
        _segButtons.Clear();
        _dataColorButtons.Clear();
        _dataMobButtons.Clear();
        _body.Children.Clear();
        _textEditor = null;
        _editorBlockId = null;
        _colorPicker = null;
        _pickSwatch = null;
        _pickHexBox = null;
        _dataMobQueryBox = null;
        _dataMobList = null;

        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            BuildNoQuest();
        }
        else if (_context.Selection.Ids.Count > 1)
        {
            BuildMultiSelect();
        }
        else if (_context.Selection.IsQuestSelected)
        {
            BuildQuest();
        }
        else if (_context.Selection.CurrentId is not { Length: > 0 } blockId)
        {
            BuildSummary(quest);
        }
        else if (QuestTree.Find(quest.Steps, blockId) is { } found)
        {
            BuildBlock(quest, blockId, found.Node);
        }

        _building = false;
        _scroll.Offset = new Vector(_scroll.Offset.X, scrollY);
    }

    private void BuildNoQuest()
    {
        var empty = new StackPanel
        {
            Spacing = 6,
            Margin = new Thickness(18, 26),
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        empty.Children.Add(new TextBlock
        {
            Text = "Нет квеста",
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        empty.Children.Add(new TextBlock
        {
            Text = "Открой квест из дерева проекта.",
            FontSize = 12.5,
            Foreground = Themes.TokenBrush("dim"),
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        });
        _body.Children.Add(empty);
    }

    private void BuildMultiSelect()
    {
        var count = _context.Selection.Ids.Count;
        var box = new StackPanel { Spacing = 9 };
        box.Children.Add(Header("info", $"Выбрано блоков: {count}", ""));
        box.Children.Add(Hint("Групповые действия применяются ко всем выбранным блокам. " +
                              "Вложенные блоки учитываются один раз — вместе с родителем."));
        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(MakeActionButton("⧉ Дублировать все", Icons.Kind.Duplicate, () => DuplicateSelected(), "sel-dup"));
        actions.Children.Add(MakeActionButton("✕ Удалить все", Icons.Kind.Delete, () => DeleteSelected(), "sel-del", danger: true));
        actions.Children.Add(MakeActionButton("Снять выделение", null, () => ClearSelection(), "sel-clear", ghost: true));
        box.Children.Add(actions);
        box.Children.Add(Hint("Ctrl+клик — добавить/убрать блок. Рамка ЛКМ по пустому месту холста — " +
                              "выделить область. Delete — удалить выбранные. Перетаскивание любого выбранного блока переносит всю группу."));
        _body.Children.Add(box);
    }

    private void BuildQuest()
    {
        var quest = _context.ActiveQuest!;
        var box = new StackPanel { Spacing = 9 };
        box.Children.Add(Header("acc", "Квест", "<quest>"));

        var desc = new TextBlock
        {
            FontSize = 12,
            Foreground = Themes.TokenBrush("dim"),
            TextWrapping = TextWrapping.Wrap,
        };
        var inlines = new InlineCollection();
        inlines.Add(new Run("Корневой тег. Гейт "));
        inlines.Add(new Run("<complete>") { FontWeight = FontWeight.Bold, Foreground = Themes.TokenBrush("tx") });
        inlines.Add(new Run(" скрывает квест, пока игрок не дойдёт до нужного шага другого квеста. "));
        inlines.Add(new Run("daily") { FontWeight = FontWeight.Bold, Foreground = Themes.TokenBrush("tx") });
        inlines.Add(new Run(" — раз в сутки."));
        desc.Inlines = inlines;
        box.Children.Add(desc);

        box.Children.Add(MakeTextBoxField(
            "title",
            "Название (title)",
            required: true,
            value: quest.Title,
            onCommit: v => SetQuestField("title", v)));

        var fileBox = MakeTextBoxField(
            "file",
            "Имя файла",
            required: false,
            value: quest.File,
            onCommit: v => SetQuestField("file", v),
            mono: true);
        if (fileBox is StackPanel filePanel)
        {
            filePanel.Children.Add(Hint("Латиница, без пробелов, .xml"));
        }

        box.Children.Add(fileBox);

        box.Children.Add(BuildNpcSelect(quest));

        var dailyCheck = new CheckBox
        {
            Content = "Ежедневный квест <daily/>",
            IsChecked = quest.Daily,
            Tag = "field:daily",
        };
        dailyCheck.IsCheckedChanged += (_, _) =>
        {
            if (!_building)
            {
                SetQuestDaily(dailyCheck.IsChecked == true);
            }
        };
        box.Children.Add(dailyCheck);

        var gate = quest.Gate;
        box.Children.Add(MakeAutoCompleteField(
            "gate.quest",
            "Гейт: квест (title, регистр важен)",
            value: gate?.Quest ?? "",
            placeholder: "пусто — без гейта",
            suggestions: ProjectTree.AllQuests(_context.ActiveProject!.Tree).Select(x => x.Quest.Title).ToList(),
            onCommit: v => SetQuestField("gate.quest", v)));

        box.Children.Add(MakeTextBoxField(
            "gate.step",
            "Гейт: шаг",
            required: false,
            value: gate?.Step ?? "",
            onCommit: v => SetQuestField("gate.step", v),
            placeholder: "go_to_warrior_step / #end"));

        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(MakeActionButton("⇩ XML квеста", Icons.Kind.Download,
            () => { _context.RightTab = "xml"; _context.Refresh(); }, "export-xml"));
        actions.Children.Add(MakeActionButton("Проверить", null,
            () => { _context.RightTab = "prob"; _context.Refresh(); }, "rtab-prob"));
        box.Children.Add(actions);
        _body.Children.Add(box);
    }

    private Control BuildNpcSelect(ProjectNode quest)
    {
        var options = NpcOptions(quest.Npc);
        var combo = new ComboBox
        {
            ItemsSource = options,
            SelectedIndex = Math.Max(0, options.FindIndex(o => o.Value == quest.Npc)),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Tag = "field:npc",
        };
        combo.SelectionChanged += (_, _) =>
        {
            if (_building || combo.SelectedItem is not SelectOption option)
            {
                return;
            }

            if (option.Value != quest.Npc)
            {
                SetQuestField("npc", option.Value);
            }
        };
        _fields.Add(new InspectorFieldInfo("npc", "NPC", "npc", false, "", combo));
        return WrapLabeledField("NPC", false, "", combo);
    }

    private List<SelectOption> NpcOptions(string current)
    {
        var result = new List<SelectOption>();
        var npcs = _context.Dictionaries.Get("npcs");
        if (npcs is not null)
        {
            foreach (var row in npcs.Rows)
            {
                if (row.Name.Length == 0)
                {
                    continue;
                }

                result.Add(new SelectOption(row.Name, $"{row.Ru} ({row.Name})"));
            }
        }

        if (current.Length > 0 && result.All(o => o.Value != current))
        {
            result.Insert(0, new SelectOption(current, current));
        }

        return result;
    }

    private void BuildSummary(ProjectNode quest)
    {
        var steps = quest.Steps.Count;
        var buttons = 0;
        var conditions = 0;
        foreach (var node in QuestTree.Walk(quest.Steps))
        {
            if (node.Tag == "option" && !node.Attrs.ContainsKey("auto"))
            {
                buttons++;
            }

            if (_context.Registry.Find(node.Tag)?.IsCondition == true)
            {
                conditions++;
            }
        }

        var box = new StackPanel { Spacing = 9 };
        box.Children.Add(Header("info", "Сводка квеста", ""));

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*,*"),
            ColumnSpacing = 6,
        };
        AddStat(grid, 0, steps.ToString(CultureInfo.InvariantCulture), "шагов");
        AddStat(grid, 1, buttons.ToString(CultureInfo.InvariantCulture), "кнопок");
        AddStat(grid, 2, conditions.ToString(CultureInfo.InvariantCulture), "условий");
        AddStat(grid, 3, quest.Daily ? "∞" : "1", "прохождений");
        box.Children.Add(grid);

        box.Children.Add(Hint("Выбери блок на холсте, чтобы редактировать атрибуты. " +
                              "Клик по шапке квеста — его настройки (NPC, daily, гейт)."));

        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(MakeActionButton("Настройки квеста", null, ShowQuestProps, "quest-props"));
        actions.Children.Add(MakeActionButton("＋ Шаг", Icons.Kind.Plus, () => AddStep(), "add-step"));
        box.Children.Add(actions);
        _body.Children.Add(box);
    }

    private static void AddStat(Grid grid, int column, string value, string label)
    {
        var panel = new Border
        {
            Background = Themes.TokenBrush("sf2"),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(8, 9),
        };
        var stack = new StackPanel
        {
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        stack.Children.Add(new TextBlock
        {
            Text = value,
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        stack.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 10.5,
            Foreground = Themes.TokenBrush("dim"),
            HorizontalAlignment = HorizontalAlignment.Center,
        });
        panel.Child = stack;
        Grid.SetColumn(panel, column);
        grid.Children.Add(panel);
    }

    private void BuildBlock(ProjectNode quest, string blockId, QuestBlock? node)
    {
        if (node is null)
        {
            return;
        }

        var definition = _context.Registry.Find(node.Tag);
        if (definition is null)
        {
            return;
        }

        var isSystem = IsSystemStep(node);
        var box = new StackPanel { Spacing = 9 };
        var tint = BlockFactory.TintOf(definition);
        box.Children.Add(Header(tint, definition.Ru, $"<{node.Tag}>"));
        if (definition.Description.Length > 0)
        {
            box.Children.Add(Desc(definition.Description));
        }

        if (node.Tag == "option")
        {
            var isAuto = node.Attrs.ContainsKey("auto");
            var seg = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            seg.Children.Add(MakeSegButton("option-mode:button", "Кнопка", null, !isAuto,
                () => SetOptionMode(node.Id, "button")));
            seg.Children.Add(MakeSegButton("option-mode:auto", "⚡ Авто-опция", null, isAuto,
                () => SetOptionMode(node.Id, "auto")));
            box.Children.Add(seg);

            var keys = isAuto ? new[] { "auto", "check", "start" } : new[] { "to", "text" };
            foreach (var attribute in definition.Attributes.Where(a => keys.Contains(a.Key, StringComparer.Ordinal)))
            {
                box.Children.Add(BuildAttributeField(quest, node, definition, attribute));
            }
        }
        else if (node.Tag == "reward")
        {
            var mode = node.Attrs.TryGetValue("mode", out var m) && m.Length > 0 ? m : "exp";
            var seg = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
            seg.Children.Add(MakeSegButton("reward-mode:exp", "Опыт", null, mode == "exp",
                () => SetRewardMode(node.Id, "exp")));
            seg.Children.Add(MakeSegButton("reward-mode:item", "Предмет", null, mode == "item",
                () => SetRewardMode(node.Id, "item")));
            seg.Children.Add(MakeSegButton("reward-mode:recipe", "Рецепт", null, mode == "recipe",
                () => SetRewardMode(node.Id, "recipe")));
            box.Children.Add(seg);

            foreach (var attribute in definition.Attributes)
            {
                if (attribute.Key == "mode")
                {
                    continue;
                }

                var show = mode switch
                {
                    "exp" => attribute.Key == "exp",
                    "item" => attribute.Key is "item" or "count",
                    _ => attribute.Key is "recipe" or "type",
                };
                if (show)
                {
                    box.Children.Add(BuildAttributeField(quest, node, definition, attribute));
                }
            }
        }
        else
        {
            foreach (var attribute in definition.Attributes)
            {
                if (node.Tag == "step" && attribute.Key == "id" && isSystem)
                {
                    var disabled = new TextBox
                    {
                        Text = Attr(node, "id"),
                        IsEnabled = false,
                        FontFamily = new FontFamily(Themes.MonoFontUri),
                        Tag = "field:id",
                    };
                    _fields.Add(new InspectorFieldInfo(
                        "id", "ID (системный)", attribute.Type, attribute.Required, attribute.List, disabled, true));
                    box.Children.Add(WrapLabeledField("ID (системный)", false, "", disabled));
                    continue;
                }

                box.Children.Add(BuildAttributeField(quest, node, definition, attribute));
            }
        }

        if (definition.HasText)
        {
            box.Children.Add(BuildTextEditor(node));
        }

        if (node.Tag == "step" && !isSystem)
        {
            box.Children.Add(Hint("Правила id: snake_case, латиница, суффикс _step. " +
                                  "При переименовании ссылки to/auto обновятся автоматически."));
        }

        var actions = new WrapPanel { Orientation = Orientation.Horizontal };
        actions.Children.Add(MakeActionButton("↑ Выше", Icons.Kind.Up, () => ShiftBlock(node.Id, -1), "b-up"));
        actions.Children.Add(MakeActionButton("↓ Ниже", Icons.Kind.Down, () => ShiftBlock(node.Id, 1), "b-down"));
        actions.Children.Add(MakeActionButton("⧉ Дубликат", Icons.Kind.Duplicate, () => DuplicateBlock(node.Id),
            "b-dup", disabled: isSystem));
        actions.Children.Add(MakeActionButton("✕ Удалить", Icons.Kind.Delete, () => DeleteBlock(node.Id),
            "b-del", danger: true, disabled: isSystem));
        box.Children.Add(actions);

        _body.Children.Add(box);
    }

    private Control BuildAttributeField(
        ProjectNode quest,
        QuestBlock node,
        TagDefinition definition,
        TagAttribute attribute)
    {
        var value = Attr(node, attribute.Key);
        if (attribute.Key == "data")
        {
            return BuildDataField(node, attribute, value);
        }

        if (attribute.Type == "select")
        {
            var options = attribute.Options ?? Array.Empty<string>();
            var combo = new ComboBox
            {
                ItemsSource = options.Select(o => new SelectOption(o, o.Length == 0 ? "— не указано —" : o)).ToList(),
                SelectedIndex = -1,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Tag = "field:" + attribute.Key,
            };
            var selected = options.ToList().FindIndex(o => o == value);
            if (selected >= 0)
            {
                combo.SelectedIndex = selected;
            }

            combo.SelectionChanged += (_, _) =>
            {
                if (_building || combo.SelectedItem is not SelectOption option)
                {
                    return;
                }

                if (option.Value != Attr(node, attribute.Key))
                {
                    SetAttribute(node.Id, attribute.Key, option.Value);
                }
            };
            return WrapField(attribute, combo, options.Select(o => o.Length == 0 ? "— не указано —" : o).ToList());
        }

        if (attribute.Type == "sprite")
        {
            var atlas = node.Attrs.TryGetValue("atlas", out var a) && a.Length > 0 ? a : "GUI";
            var options = SpritesForAtlas(atlas).ToList();
            var combo = new ComboBox
            {
                ItemsSource = options,
                SelectedIndex = options.IndexOf(value),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Tag = "field:" + attribute.Key,
            };
            combo.SelectionChanged += (_, _) =>
            {
                if (_building)
                {
                    return;
                }

                if (combo.SelectedItem is string selectedValue && selectedValue != Attr(node, attribute.Key))
                {
                    SetAttribute(node.Id, attribute.Key, selectedValue);
                }
            };
            return WrapField(attribute, combo, options);
        }

        if (attribute.Type == "step")
        {
            var options = new List<string> { "" };
            options.AddRange(QuestValidator.SystemSteps);
            options.AddRange(quest.Steps
                .Select(s => Attr(s, "id"))
                .Where(id => id.Length > 0 && !QuestValidator.SystemSteps.Contains(id, StringComparer.Ordinal)));
            var combo = new ComboBox
            {
                ItemsSource = options.Select(o => new SelectOption(o, o.Length == 0 ? "— выбери шаг —" : o)).ToList(),
                SelectedIndex = Math.Max(0, options.IndexOf(value)),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Tag = "field:" + attribute.Key,
            };
            combo.SelectionChanged += (_, _) =>
            {
                if (_building || combo.SelectedItem is not SelectOption option)
                {
                    return;
                }

                if (option.Value != Attr(node, attribute.Key))
                {
                    SetAttribute(node.Id, attribute.Key, option.Value);
                }
            };
            return WrapField(attribute, combo, options.Select(o => o.Length == 0 ? "— выбери шаг —" : o).ToList());
        }

        if (attribute.Type == "number")
        {
            var box = new TextBox
            {
                Text = value,
                PlaceholderText = attribute.Default,
                Tag = "field:" + attribute.Key,
            };
            AttachCommit(box, () => Attr(node, attribute.Key), v => SetAttribute(node.Id, attribute.Key, v));
            return WrapField(attribute, box);
        }

        if (attribute.Type == "decimal")
        {
            var placeholder = attribute.Placeholder.Length > 0
                ? attribute.Placeholder
                : attribute.Default.Length > 0 ? attribute.Default : "0.5";
            var box = new TextBox
            {
                Text = value,
                PlaceholderText = placeholder,
                Tag = "field:" + attribute.Key,
            };
            AttachCommit(box, () => Attr(node, attribute.Key), v => SetAttribute(node.Id, attribute.Key, v));
            return WrapField(attribute, box);
        }

        var suggestions = SuggestionsFor(attribute);
        if (suggestions.Count > 0 || attribute.List.Length > 0)
        {
            var auto = new AutoCompleteBox
            {
                Text = value,
                PlaceholderText = attribute.Placeholder,
                ItemsSource = suggestions,
                MinimumPrefixLength = 0,
                Tag = "field:" + attribute.Key,
            };
            AttachAutoCommit(auto, () => Attr(node, attribute.Key), v => SetAttribute(node.Id, attribute.Key, v));
            return WrapField(attribute, auto);
        }

        var textBox = new TextBox
        {
            Text = value,
            PlaceholderText = attribute.Placeholder,
            Tag = "field:" + attribute.Key,
        };
        AttachCommit(textBox, () => Attr(node, attribute.Key), v => SetAttribute(node.Id, attribute.Key, v));
        return WrapField(attribute, textBox);
    }

    private Control BuildDataField(QuestBlock node, TagAttribute attribute, string value)
    {
        var stack = new StackPanel { Spacing = 5 };
        var numberBox = new TextBox
        {
            Text = value,
            PlaceholderText = attribute.Default,
            Tag = "field:data",
        };
        AttachCommit(numberBox, () => Attr(node, "data"), v => SetAttribute(node.Id, "data", v));

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        var colorButton = new Button
        {
            Content = "Цвет",
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(7),
        };
        colorButton.Click += (_, _) =>
        {
            _dataPickerMode = _dataPickerMode == "color" ? null : "color";
            Rebuild();
        };
        var mobButton = new Button
        {
            Content = "Моб",
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(7),
        };
        mobButton.Click += (_, _) =>
        {
            _dataPickerMode = _dataPickerMode == "mob" ? null : "mob";
            Rebuild();
        };
        buttons.Children.Add(colorButton);
        buttons.Children.Add(mobButton);

        var interpretation = DescribeData(value);
        DataColorInfo = interpretation.HasColor ? "Цвет: " + interpretation.ColorHex : "Цвет: —";
        DataMobInfo = interpretation.HasMob ? "Моб: " + interpretation.MobLabel : "Моб: —";
        var colorInfo = new TextBlock
        {
            Text = DataColorInfo,
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
        };
        var mobInfo = new TextBlock
        {
            Text = DataMobInfo,
            FontSize = 11,
            Foreground = Themes.TokenBrush("dim"),
        };

        stack.Children.Add(numberBox);
        stack.Children.Add(buttons);
        stack.Children.Add(colorInfo);
        stack.Children.Add(mobInfo);

        if (_dataPickerMode == "color")
        {
            stack.Children.Add(BuildColorGrid(node, value));
        }
        else if (_dataPickerMode == "mob")
        {
            stack.Children.Add(BuildMobPicker(node, value));
        }

        var wrapped = WrapLabeledField(attribute.Ru, attribute.Required, attribute.Key, stack);
        _fields.Add(new InspectorFieldInfo(
            attribute.Key, attribute.Ru, attribute.Type, attribute.Required, attribute.List,
            numberBox, false, true));
        return wrapped;
    }

    private Control BuildColorGrid(QuestBlock node, string current)
    {
        var count = _dataColors.Count;
        var columns = 8;
        var rows = Math.Max(1, (count + columns - 1) / columns);
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(string.Join(",", Enumerable.Repeat("*", columns))),
            RowDefinitions = new RowDefinitions(string.Join(",", Enumerable.Repeat("22", rows))),
            ColumnSpacing = 3,
            RowSpacing = 3,
        };
        int? currentData = int.TryParse(current, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? n
            : null;

        for (var i = 0; i < count; i++)
        {
            var option = _dataColors[i];
            var button = new Button
            {
                Background = new SolidColorBrush(Themes.ParseColor(option.Hex)),
                BorderBrush = option.Id == currentData ? Themes.TokenBrush("acc") : Themes.TokenBrush("line"),
                BorderThickness = new Thickness(option.Id == currentData ? 2 : 1),
                CornerRadius = new CornerRadius(4),
                Padding = default,
                Margin = default,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Tag = option,
            };
            ToolTip.SetTip(button, $"{option.Id} · {option.Hex}");
            button.Click += (_, _) => SetAttribute(node.Id, "data", option.Id.ToString(CultureInfo.InvariantCulture));
            Grid.SetColumn(button, i % columns);
            Grid.SetRow(button, i / columns);
            grid.Children.Add(button);
            _dataColorButtons.Add(button);
        }

        return grid;
    }

    private Control BuildMobPicker(QuestBlock node, string current)
    {
        var stack = new StackPanel { Spacing = 5 };
        _dataMobQueryBox = new TextBox
        {
            Text = _dataMobQuery,
            PlaceholderText = "Моб",
        };
        _dataMobQueryBox.TextChanged += (_, _) =>
        {
            if (_building)
            {
                return;
            }

            _dataMobQuery = _dataMobQueryBox.Text ?? "";
            UpdateDataMobList();
        };
        stack.Children.Add(_dataMobQueryBox);

        _dataMobList = new StackPanel { Spacing = 2 };
        stack.Children.Add(new ScrollViewer
        {
            Content = _dataMobList,
            MaxHeight = 220,
        });
        UpdateDataMobList();
        return stack;
    }

    private void UpdateDataMobList()
    {
        if (_dataMobList is null)
        {
            return;
        }

        var node = _context.Selection.CurrentId is { Length: > 0 } id && _context.ActiveQuest is { } quest
            ? QuestTree.Find(quest.Steps, id)?.Node
            : null;
        _dataMobList.Children.Clear();
        _dataMobButtons.Clear();
        if (node is null)
        {
            return;
        }

        var query = _dataMobQuery.Trim().ToLowerInvariant();
        var current = Attr(node, "data");
        foreach (var mob in _dataMobs)
        {
            if (query.Length > 0 && !mob.Label.ToLowerInvariant().Contains(query, StringComparison.Ordinal))
            {
                continue;
            }

            var button = new Button
            {
                Content = mob.Label,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 5),
                CornerRadius = new CornerRadius(6),
                Background = mob.Id.ToString(CultureInfo.InvariantCulture) == current
                    ? Themes.TokenBrush("sf3")
                    : Themes.TokenBrush("sf2"),
                BorderBrush = Themes.TokenBrush("line"),
                BorderThickness = new Thickness(1),
                Tag = mob,
                FontSize = 12,
            };
            button.Click += (_, _) => SetAttribute(node.Id, "data", mob.Id.ToString(CultureInfo.InvariantCulture));
            _dataMobList.Children.Add(button);
            _dataMobButtons.Add(button);
        }
    }

    private Control BuildTextEditor(QuestBlock node)
    {
        var stack = new StackPanel { Spacing = 5 };
        var label = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            Foreground = Themes.TokenBrush("dim"),
        };
        label.Inlines = new InlineCollection { new Run("Текст") };
        stack.Children.Add(label);

        var editor = new ColoredTextEditor
        {
            Text = node.Text ?? "",
            Tag = "field:__text",
        };
        editor.Input.LostFocus += (_, _) =>
        {
            if (!_building && (editor.Text ?? "") != (node.Text ?? ""))
            {
                SetAttribute(node.Id, "__text", editor.Text ?? "");
            }
        };
        _textEditor = editor;
        _editorBlockId = node.Id;
        stack.Children.Add(editor);

        var bar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
        };

        _pickSwatch = new Border
        {
            Width = 22,
            Height = 22,
            CornerRadius = new CornerRadius(6),
            BorderBrush = Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Themes.ParseColor(_context.PickHex)),
        };
        var swatchButton = new Button
        {
            Content = _pickSwatch,
            Padding = default,
            Background = Brushes.Transparent,
            BorderThickness = default,
        };
        ToolTip.SetTip(swatchButton, "Открыть палитру");
        swatchButton.Click += (_, _) => ToggleColorPicker();
        bar.Children.Add(swatchButton);

        _pickHexBox = new TextBox
        {
            Width = 92,
            MaxLength = 7,
            FontFamily = new FontFamily(Themes.MonoFontUri),
            FontSize = 12,
            Text = _context.PickHex,
        };
        _pickHexBox.LostFocus += (_, _) =>
        {
            if (_building)
            {
                return;
            }

            if (!SetPickHex(_pickHexBox.Text ?? ""))
            {
                _pickHexBox.Text = _context.PickHex;
            }
        };
        _pickHexBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                if (!SetPickHex(_pickHexBox.Text ?? ""))
                {
                    _pickHexBox.Text = _context.PickHex;
                }

                e.Handled = true;
            }
        };
        bar.Children.Add(_pickHexBox);

        var insertColor = new Button
        {
            Content = "[цвет]…[-]",
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(7),
            FontSize = 11.5,
        };
        insertColor.Click += (_, _) =>
        {
            var input = editor.Input;
            InsertColor(node.Id, input.SelectionStart, input.SelectionEnd);
        };
        bar.Children.Add(insertColor);

        var insertNewline = new Button
        {
            Content = "Перенос",
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(7),
            FontSize = 11.5,
        };
        var nlContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        nlContent.Children.Add(new TextBlock
        {
            Text = Icons.Glyph(Icons.Kind.Enter),
            FontFamily = new FontFamily(Themes.IconFontUri),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
        });
        nlContent.Children.Add(new TextBlock { Text = "Перенос", VerticalAlignment = VerticalAlignment.Center });
        insertNewline.Content = nlContent;
        insertNewline.Click += (_, _) =>
        {
            var input = editor.Input;
            InsertNewline(node.Id, input.SelectionStart, input.SelectionEnd);
        };
        bar.Children.Add(insertNewline);
        stack.Children.Add(bar);

        if (_context.ColorPickerOpen)
        {
            var picker = new HsvPicker
            {
                Hsv = _context.PickHsv,
            };
            picker.HexInput.Text = _context.PickHex;
            picker.HsvChanged += (_, _) =>
            {
                if (_building || _syncingPick)
                {
                    return;
                }

                _context.PickHsv = picker.Hsv;
                _context.PickHex = HsvColor.ToHex(picker.Hsv);
                if (_pickHexBox is not null)
                {
                    _pickHexBox.Text = _context.PickHex;
                }

                if (_pickSwatch is not null)
                {
                    _pickSwatch.Background = new SolidColorBrush(Themes.ParseColor(_context.PickHex));
                }
            };
            _colorPicker = picker;
            stack.Children.Add(picker);
            _syncingPick = true;
            picker.SelectHex(_context.PickHex);
            _syncingPick = false;
        }

        stack.Children.Add(Hint("Цвет в игре: [RRGGBB]текст[-]. Выдели фрагмент и вставь цвет — " +
                                "превью на холсте и в поле покажет его сразу."));
        return stack;
    }

    private Control MakeTextBoxField(
        string key,
        string label,
        bool required,
        string value,
        Action<string> onCommit,
        bool mono = false,
        string placeholder = "")
    {
        var box = new TextBox
        {
            Text = value,
            PlaceholderText = placeholder,
            Tag = "field:" + key,
        };
        if (mono)
        {
            box.FontFamily = new FontFamily(Themes.MonoFontUri);
        }

        box.LostFocus += (_, _) =>
        {
            if (!_building && (box.Text ?? "") != value)
            {
                onCommit(box.Text ?? "");
            }
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                if ((box.Text ?? "") != value)
                {
                    onCommit(box.Text ?? "");
                }

                e.Handled = true;
            }
        };
        _fields.Add(new InspectorFieldInfo(key, label, "text", required, "", box));
        return WrapLabeledField(label, required, "", box);
    }

    private Control MakeAutoCompleteField(
        string key,
        string label,
        string value,
        string placeholder,
        IReadOnlyList<string> suggestions,
        Action<string> onCommit)
    {
        var auto = new AutoCompleteBox
        {
            Text = value,
            PlaceholderText = placeholder,
            ItemsSource = suggestions,
            MinimumPrefixLength = 0,
            Tag = "field:" + key,
        };
        AttachAutoCommit(auto, () => value, onCommit);
        _fields.Add(new InspectorFieldInfo(key, label, "text", false, "", auto));
        return WrapLabeledField(label, false, "", auto);
    }

    private Control WrapField(TagAttribute attribute, Control input, IReadOnlyList<string>? options = null)
    {
        _fields.Add(new InspectorFieldInfo(
            attribute.Key,
            attribute.Ru,
            attribute.Type,
            attribute.Required,
            attribute.List,
            input,
            false,
            false,
            options));
        return WrapLabeledField(attribute.Ru, attribute.Required, attribute.Key, input);
    }

    private static Control WrapLabeledField(string ru, bool required, string key, Control input)
    {
        var stack = new StackPanel { Spacing = 4 };
        var label = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeight.Bold,
            Foreground = Themes.TokenBrush("dim"),
        };
        var inlines = new InlineCollection();
        inlines.Add(new Run(ru));
        if (required)
        {
            inlines.Add(new Run(" *") { Foreground = Themes.TokenBrush("err") });
        }

        if (key.Length > 0)
        {
            inlines.Add(new Run("  " + key)
            {
                FontFamily = new FontFamily(Themes.MonoFontUri),
                FontWeight = FontWeight.Normal,
                Foreground = Themes.TokenBrush("dim"),
            });
        }

        label.Inlines = inlines;
        stack.Children.Add(label);
        stack.Children.Add(input);
        return stack;
    }

    private static Control Header(string colorToken, string title, string tag)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(new Border
        {
            Width = 8,
            Height = 8,
            CornerRadius = new CornerRadius(4),
            Background = Themes.TokenBrush(colorToken),
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (tag.Length > 0)
        {
            row.Children.Add(new TextBlock
            {
                Text = tag,
                FontFamily = new FontFamily(Themes.MonoFontUri),
                FontSize = 10.5,
                Foreground = Themes.TokenBrush("dim"),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        return row;
    }

    private static Control Header(Color tint, string title, string tag)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
        };
        row.Children.Add(new Border
        {
            Width = 8,
            Height = 8,
            CornerRadius = new CornerRadius(4),
            Background = new SolidColorBrush(tint),
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (tag.Length > 0)
        {
            row.Children.Add(new TextBlock
            {
                Text = tag,
                FontFamily = new FontFamily(Themes.MonoFontUri),
                FontSize = 10.5,
                Foreground = Themes.TokenBrush("dim"),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        return row;
    }

    private static TextBlock Hint(string text) => new()
    {
        Text = text,
        FontSize = 11.5,
        Foreground = Themes.TokenBrush("dim"),
        TextWrapping = TextWrapping.Wrap,
    };

    private Button MakeActionButton(
        string label,
        Icons.Kind? icon,
        Action onClick,
        string act,
        bool danger = false,
        bool ghost = false,
        bool disabled = false)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (icon is { } kind)
        {
            content.Children.Add(new TextBlock
            {
                Text = Icons.Glyph(kind),
                FontFamily = new FontFamily(Themes.IconFontUri),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = danger ? Themes.TokenBrush("err") : Themes.TokenBrush("tx"),
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = danger ? Themes.TokenBrush("err") : Themes.TokenBrush("tx"),
        });
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(8, 5),
            CornerRadius = new CornerRadius(7),
            Background = ghost ? Brushes.Transparent : Themes.TokenBrush("sf2"),
            BorderBrush = danger ? Themes.TokenBrush("err") : Themes.TokenBrush("line"),
            BorderThickness = new Thickness(1),
            IsEnabled = !disabled,
            Tag = "act:" + act,
        };
        button.Click += (_, _) => onClick();
        _actionButtons.Add(button);
        return button;
    }

    private Button MakeSegButton(
        string tag,
        string label,
        Icons.Kind? icon,
        bool active,
        Action onClick)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (icon is { } kind)
        {
            content.Children.Add(new TextBlock
            {
                Text = Icons.Glyph(kind),
                FontFamily = new FontFamily(Themes.IconFontUri),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(9, 5),
            CornerRadius = new CornerRadius(7),
            Background = active ? Themes.TokenBrush("sf3") : Themes.TokenBrush("sf2"),
            BorderBrush = active ? Themes.TokenBrush("acc") : Themes.TokenBrush("line"),
            BorderThickness = new Thickness(active ? 2 : 1),
            Tag = tag,
        };
        button.Click += (_, _) => onClick();
        _segButtons.Add(button);
        return button;
    }

    private void AttachCommit(TextBox box, Func<string> current, Action<string> commit)
    {
        box.LostFocus += (_, _) =>
        {
            if (!_building && (box.Text ?? "") != current())
            {
                commit(box.Text ?? "");
            }
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                if ((box.Text ?? "") != current())
                {
                    commit(box.Text ?? "");
                }

                e.Handled = true;
            }
        };
    }

    private void AttachAutoCommit(AutoCompleteBox box, Func<string> current, Action<string> commit)
    {
        box.LostFocus += (_, _) =>
        {
            if (!_building && (box.Text ?? "") != current())
            {
                commit(box.Text ?? "");
            }
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                if ((box.Text ?? "") != current())
                {
                    commit(box.Text ?? "");
                }

                e.Handled = true;
            }
        };
    }

    private void PruneSelection()
    {
        var quest = _context.ActiveQuest;
        if (quest is null)
        {
            _context.Selection.Clear();
            return;
        }

        var alive = _context.Selection.Ids
            .Where(id => QuestTree.Find(quest.Steps, id) is not null)
            .ToList();
        if (alive.Count == 0)
        {
            _context.Selection.Clear();
        }
        else if (alive.Count != _context.Selection.Ids.Count)
        {
            _context.Selection.SetMany(alive);
        }
    }

    private static bool IsSystemStep(QuestBlock node) =>
        node.Tag == "step" && QuestValidator.SystemSteps.Contains(Attr(node, "id"), StringComparer.Ordinal);

    private static string Attr(QuestBlock block, string key) =>
        block.Attrs.TryGetValue(key, out var value) ? value : "";

    private static QuestBlock CloneNode(QuestBlock source)
    {
        var copy = new QuestBlock
        {
            Id = BlockId.New(),
            Tag = source.Tag,
            Text = source.Text ?? "",
            Attrs = new Dictionary<string, string>(source.Attrs, StringComparer.Ordinal),
            Children = new List<QuestBlock>(),
        };
        foreach (var child in source.Children)
        {
            copy.Children.Add(CloneNode(child));
        }

        return copy;
    }

    private List<string> SuggestionsFor(TagAttribute attribute)
    {
        var key = attribute.List.Length > 0 ? attribute.List : attribute.Type;
        switch (key)
        {
            case "dl-quest":
            case "quest":
                return _context.ActiveProject is { } project
                    ? ProjectTree.AllQuests(project.Tree).Select(x => x.Quest.Title).ToList()
                    : new List<string>();
            case "dl-item":
            case "item":
                return NamesOf("items");
            case "dl-recipe":
            case "recipe":
                return NamesOf("recipes");
            case "dl-mob":
            case "dl-mount":
            case "mob":
                return NamesOf("mobs");
            case "dl-pet":
                return NamesOf("pets");
            case "dl-npc":
            case "npc":
                return NamesOf("npcs");
            case "dl-color":
            case "color":
                return NamesOf("colors_text");
            case "dl-ui":
            case "ui":
                return NamesOf("ui_ids");
            default:
                return new List<string>();
        }
    }

    private List<string> NamesOf(string dictionaryKey)
    {
        var dict = _context.Dictionaries.Get(dictionaryKey);
        return dict is null
            ? new List<string>()
            : dict.Rows.Select(r => r.Name).Where(n => n.Length > 0).Distinct(StringComparer.Ordinal).ToList();
    }

    private static bool IsHex(string text)
    {
        if (text.Length != 7 || text[0] != '#')
        {
            return false;
        }

        for (var i = 1; i < text.Length; i++)
        {
            if (!Uri.IsHexDigit(text[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static List<DataColorOption> LoadDataColors(DictionarySet dictionaries)
    {
        var result = new List<DataColorOption>();
        var table = dictionaries.Get("spawner_colors");
        if (table is null)
        {
            return result;
        }

        foreach (var row in table.Rows)
        {
            if (row.Id is int id && row.Values.TryGetValue("hex", out var hex) && hex.Length > 0)
            {
                result.Add(new DataColorOption(id, hex));
            }
        }

        result.Sort((a, b) => a.Id.CompareTo(b.Id));
        return result;
    }

    private static List<DataMobOption> LoadDataMobs(DictionarySet dictionaries)
    {
        var result = new List<DataMobOption>();
        var table = dictionaries.Get("mobs");
        if (table is null)
        {
            return result;
        }

        foreach (var row in table.Rows)
        {
            if (row.Id is int id)
            {
                var label = row.Ru.Length > 0 ? $"{id} · {row.Ru} ({row.Name})" : $"{id} · {row.Name}";
                result.Add(new DataMobOption(id, row.Ru, row.Name, label));
            }
        }

        result.Sort((a, b) => a.Id.CompareTo(b.Id));
        return result;
    }

    private string EditorTextFor(string blockId)
    {
        if (_textEditor is not null && _editorBlockId == blockId)
        {
            return _textEditor.Text ?? "";
        }

        var quest = _context.ActiveQuest;
        var f = quest is null ? null : QuestTree.Find(quest.Steps, blockId);
        return f?.Node?.Text ?? "";
    }

    private (int S, int E) EditorSelectionFor(string blockId, int selectionStart, int selectionEnd)
    {
        if (_textEditor is not null && _editorBlockId == blockId)
        {
            var input = _textEditor.Input;
            var len = (input.Text ?? "").Length;
            var s = Math.Clamp(input.SelectionStart, 0, len);
            var e = Math.Clamp(input.SelectionEnd, s, len);
            return (s, e);
        }

        return (Math.Clamp(selectionStart, 0, int.MaxValue),
            Math.Clamp(selectionEnd, 0, int.MaxValue));
    }

    private static TextBlock Desc(string text) => new()
    {
        Text = text,
        FontSize = 12,
    };
}
