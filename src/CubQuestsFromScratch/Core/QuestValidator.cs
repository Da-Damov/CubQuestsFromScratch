using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CubQuestsFromScratch.Core;

/// <summary>Проблема валидатора: уровень, текст, квест, файл, блок.</summary>
public sealed record ValidationIssue(
    string Severity,
    string Message,
    string QuestId,
    string File,
    string? BlockId)
{
    public const string Error = "error";
    public const string Warn = "warn";

    public bool IsError => Severity == Error;
}

/// <summary>
/// Валидатор квестов: validate() desktop-HTML, перенос 1:1 (SPEC §8),
/// плюс дельты §1 п.10–14, §7 и проверка имени NPC по словарю.
/// </summary>
public sealed class QuestValidator
{
    public static readonly IReadOnlyList<string> SystemSteps =
        new[] { "#close", "#undef", "#start", "#end", "#end_dark_side" };

    private static readonly HashSet<string> CountTags = new(StringComparer.Ordinal)
    {
        "kill", "collect", "remove", "place", "breakblock", "craft", "consume",
    };

    private readonly Registry _registry;
    private readonly DictionarySet _dictionaries;
    private readonly HashSet<string> _bossMobs;
    private readonly Dictionary<string, string> _templateConditions;

    public QuestValidator(
        Registry registry,
        DictionarySet? dictionaries = null,
        IEnumerable<string>? bossMobs = null)
    {
        _registry = registry;
        _dictionaries = dictionaries ?? DictionarySet.Empty;
        _bossMobs = new HashSet<string>(bossMobs ?? Array.Empty<string>(), StringComparer.Ordinal);
        _templateConditions = registry.StepTags
            .Where(tag => tag.Condition.Length > 0)
            .ToDictionary(tag => tag.Name, tag => tag.Condition, StringComparer.Ordinal);
    }

    public static QuestValidator FromData()
    {
        var registry = Registry.Load(DataPaths.Registry);
        var dictionaries = Directory.Exists(DataPaths.Dictionaries)
            ? DictionarySet.LoadFromDirectory(DataPaths.Dictionaries)
            : DictionarySet.Empty;
        return new QuestValidator(registry, dictionaries, LoadBossMobs(DataPaths.Bosses));
    }

    public static IEnumerable<string> LoadBossMobs(string path)
    {
        if (!File.Exists(path))
        {
            return Array.Empty<string>();
        }

        return File.ReadAllLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith("#", StringComparison.Ordinal));
    }

    public IReadOnlyList<ValidationIssue> Validate(Project project)
    {
        var issues = new List<ValidationIssue>();
        var quests = AllQuests(project.Tree);
        var titles = new HashSet<string>(quests.Select(x => x.Title), StringComparer.Ordinal);

        foreach (var quest in quests)
        {
            ValidateQuest(project, quest, quests, titles, issues);
        }

        return issues;
    }

    /// <summary>Плоский список квестов проекта в порядке дерева.</summary>
    public static List<ProjectNode> AllQuests(IEnumerable<ProjectNode> tree)
    {
        var result = new List<ProjectNode>();
        foreach (var node in tree)
        {
            if (node.IsFolder)
            {
                result.AddRange(AllQuests(node.Children));
            }
            else if (node.IsQuest)
            {
                result.Add(node);
            }
        }

        return result;
    }

    private void ValidateQuest(
        Project project,
        ProjectNode quest,
        IReadOnlyList<ProjectNode> allQuests,
        HashSet<string> titles,
        List<ValidationIssue> issues)
    {
        void Add(string severity, string message, string? blockId = null) =>
            issues.Add(new ValidationIssue(severity, message, quest.Id, quest.File, blockId));

        var ids = quest.Steps.Select(s => Attr(s, "id")).ToList();

        if (quest.Title.Trim().Length == 0)
        {
            Add(ValidationIssue.Error, "Пустой title квеста");
        }

        if (!quest.File.EndsWith(".xml", StringComparison.Ordinal))
        {
            Add(ValidationIssue.Error, "Имя файла должно заканчиваться на .xml");
        }

        if (allQuests.Count(x => x.File == quest.File) > 1)
        {
            Add(ValidationIssue.Error, "Дубликат имени файла в проекте");
        }

        if (!ids.Contains("#start"))
        {
            Add(ValidationIssue.Error, "Нет обязательного шага #start");
        }

        if (!ids.Contains("#end"))
        {
            Add(ValidationIssue.Error, "Нет обязательного шага #end");
        }

        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Count)
        {
            Add(ValidationIssue.Error, "Дубликаты id шагов");
        }

        if (quest.Gate is { Quest.Length: > 0 } gate && !titles.Contains(gate.Quest))
        {
            Add(ValidationIssue.Warn, $"Гейт ссылается на неизвестный квест «{gate.Quest}» (регистр важен)");
        }

        if (_dictionaries.Get("npcs") is { } npcs && quest.Npc.Length > 0 && !npcs.ContainsName(quest.Npc))
        {
            Add(ValidationIssue.Warn, $"NPC «{quest.Npc}» не найден в словаре");
        }

        var hasKill = false;
        Walk(quest.Steps, block =>
        {
            if (block.Tag == "kill")
            {
                hasKill = true;
            }
        });

        Walk(quest.Steps, block =>
        {
            var definition = _registry.Find(block.Tag);
            if (definition is null)
            {
                Add(ValidationIssue.Error, $"Неизвестный тег <{block.Tag}> — нет в реестре", block.Id);
                return;
            }

            foreach (var attr in definition.Attributes)
            {
                if (attr.Required && Attr(block, attr.Key).Trim().Length == 0)
                {
                    Add(ValidationIssue.Error, $"<{block.Tag}>: не заполнен обязательный атрибут «{attr.Key}»", block.Id);
                }
            }

            foreach (var child in block.Children)
            {
                if (_templateConditions.ContainsKey(block.Tag) && _registry.Find(child.Tag)?.IsCondition == true)
                {
                    continue;
                }

                if (!definition.Allowed.Contains(child.Tag, StringComparer.Ordinal))
                {
                    Add(ValidationIssue.Error,
                        $"<{child.Tag}> не может быть внутри <{block.Tag}> (см. allowed в реестре)", child.Id);
                }
            }
        });

        foreach (var step in quest.Steps)
        {
            ValidateStep(step, ids, hasKill, quest.Daily, Add);
        }

        ValidateDeltas(quest, Add);
    }

    private void ValidateStep(
        QuestBlock step,
        IReadOnlyList<string> ids,
        bool hasKill,
        bool daily,
        Action<string, string, string?> add)
    {
        var sid = Attr(step, "id");
        var options = step.Children.Where(c => c.Tag == "option").ToList();
        var buttons = options.Where(o => !o.Attrs.ContainsKey("auto")).ToList();

        if (buttons.Count > 4)
        {
            add(ValidationIssue.Error, $"Шаг {sid}: {buttons.Count} кнопок — игра покажет только 4", step.Id);
        }

        var hasText = step.Children.Any(c => c.Tag is "intro" or "desc" or "label");
        var closeFirst = options.Count > 0 && Attr(options[0], "auto") == "#close";
        if (!hasText && !closeFirst && !_templateConditions.ContainsKey(step.Tag))
        {
            add(ValidationIssue.Warn,
                $"Шаг {sid}: нет текста и нет авто-опции #close первой — будет «пустой экран»", step.Id);
        }

        if (sid == "#end" && hasKill &&
            buttons.Any(b => Attr(b, "to") is { Length: > 0 } to && to != "#close" && to != "#end"))
        {
            add(ValidationIssue.Warn,
                "Кнопка «Назад» из #end при заданиях на убийство ломает счётчики квеста", step.Id);
        }

        var spawns = new Dictionary<string, int>(StringComparer.Ordinal);
        Walk(new[] { step }, block =>
        {
            if (block.Tag == "spawn")
            {
                var mob = Attr(block, "mob");
                spawns[mob] = spawns.GetValueOrDefault(mob) + 1;
            }
        });

        foreach (var (mob, count) in spawns)
        {
            if (_bossMobs.Contains(mob) && count > 1)
            {
                add(ValidationIssue.Warn, $"Босс {mob}: заспавнится гарантированно только 1", step.Id);
            }
            else if (count > 3)
            {
                add(ValidationIssue.Warn, $"{mob}: больше 3 за раз — остальные могут не появиться", step.Id);
            }
        }

        var killIndex = options.FindIndex(o => o.Children.Any(c => c.Tag == "kill"));
        var existIndex = options.FindIndex(o =>
            o.Children.Any(c => c.Tag == "existmobs" && c.Children.Any(i => i.Tag == "inverse")));
        if (existIndex >= 0 && killIndex >= 0 && existIndex < killIndex)
        {
            add(ValidationIssue.Warn, "Авто-опция existmobs+inverse должна быть НИЖЕ опции с kill", step.Id);
        }

        if (daily)
        {
            var last = double.PositiveInfinity;
            foreach (var option in options)
            {
                var complete = option.Children.FirstOrDefault(x => x.Tag == "complete" && Attr(x, "count").Length > 0);
                var value = complete is null ? 0 : ParseNumber(Attr(complete, "count")) ?? 0;
                if (value > last)
                {
                    add(ValidationIssue.Warn, "Daily: опции с complete count должны идти по убыванию", step.Id);
                    break;
                }

                last = value;
            }
        }

        if (_templateConditions.TryGetValue(step.Tag, out var need))
        {
            var buttonCount = 0;
            Walk(new[] { step }, block =>
            {
                if (block.Tag == "option")
                {
                    buttonCount++;
                }

                if (_registry.Find(block.Tag)?.IsCondition == true && block.Tag != need && block.Tag != "complete")
                {
                    add(ValidationIssue.Error,
                        $"{step.Tag}: условие <{block.Tag}> не подходит (нужно <{need}>)", block.Id);
                }

                if (block.Tag == "option" && block.Attrs.ContainsKey("auto"))
                {
                    add(ValidationIssue.Error, $"{step.Tag}: авто-опции запрещены в шаблонном шаге", block.Id);
                }
            });

            if (buttonCount > 1)
            {
                add(ValidationIssue.Error, $"{step.Tag}: разрешена только одна кнопка", step.Id);
            }
        }

        var info = step.Children.FirstOrDefault(c => c.Tag == "info");
        if (info is not null)
        {
            var autos = options.Where(o => o.Attrs.ContainsKey("auto")).ToList();
            var autoConditions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var child in autos.SelectMany(o => o.Children))
            {
                if (_registry.Find(child.Tag)?.IsCondition == true)
                {
                    autoConditions.Add(Signature(child));
                }
            }

            foreach (var child in info.Children)
            {
                if (_registry.Find(child.Tag)?.IsCondition == true && !autoConditions.Contains(Signature(child)))
                {
                    add(ValidationIssue.Warn,
                        $"Цель <{child.Tag}> в info не совпадает ни с одной авто-опцией — счётчик в Журнале разойдётся с проверкой",
                        child.Id);
                }
            }

            if (info.Children.Any(c => c.Tag == "row"))
            {
                add(ValidationIssue.Error, "row внутри info ломает вывод иконок в Журнале", info.Id);
            }

            if (info.Children.Any(c => c.Tag == "speak"))
            {
                add(ValidationIssue.Warn, "speak не отображается в info — опиши цель через label", info.Id);
            }

            if (info.Children.Any(c => c.Tag == "consume"))
            {
                add(ValidationIssue.Warn, "consume не работает в info — цель опиши через label", info.Id);
            }
        }

        Walk(new[] { step }, block => ValidateBlock(block, sid, ids, add));
    }

    private void ValidateBlock(QuestBlock block, string sid, IReadOnlyList<string> ids, Action<string, string, string?> add)
    {
        var attrs = block.Attrs;

        if (block.Tag == "option")
        {
            var isAuto = attrs.ContainsKey("auto");
            if (isAuto && attrs.ContainsKey("to"))
            {
                add(ValidationIssue.Error, "Опция: одновременно to и auto", block.Id);
            }

            var target = isAuto ? Attr(block, "auto") : Attr(block, "to");
            if (target.Length == 0)
            {
                add(ValidationIssue.Error, isAuto ? "Авто-опция: не указан шаг перехода" : "Кнопка: не указан переход", block.Id);
            }
            else if (!SystemSteps.Contains(target, StringComparer.Ordinal) && !ids.Contains(target))
            {
                add(ValidationIssue.Error, $"Переход на несуществующий шаг «{target}»", block.Id);
            }

            if (isAuto && Attr(block, "check").Contains(',', StringComparison.Ordinal))
            {
                add(ValidationIssue.Error, "check: дробная часть через ТОЧКУ (0.5), не запятую", block.Id);
            }

            var delay = block.Children.FirstOrDefault(c => c.Tag == "delay");
            var start = Attr(block, "start");
            if (delay is not null && (start.Length == 0 || start != Attr(delay, "sec")))
            {
                add(ValidationIssue.Warn, "delay sec должен совпадать со start авто-опции (пара)", block.Id);
            }

            if (start.Length > 0 && delay is null)
            {
                add(ValidationIssue.Warn, "start без вложенного <delay sec> не работает — добавь пару", block.Id);
            }

            if (isAuto && block.Children.Any(c => c.Tag == "remove"))
            {
                add(ValidationIssue.Warn,
                    "remove в авто-опции: предметы исчезнут незаметно. Используй шаг-прокладку с кнопкой", block.Id);
            }

            if (target == sid && isAuto && delay is null)
            {
                add(ValidationIssue.Warn,
                    "Самоперезапуск шага без задержки (start+delay) уничтожает persist-label и зацикливает спавн",
                    block.Id);
            }
        }

        if (CountTags.Contains(block.Tag) && attrs.TryGetValue("count", out var countValue) && countValue.Length > 0)
        {
            var count = ParseNumber(countValue);
            if (count is null || count <= 0)
            {
                add(ValidationIssue.Error, $"<{block.Tag}>: count должен быть > 0", block.Id);
            }
        }

        if (block.Tag == "complete" && Attr(block, "count").Length > 0 && Attr(block, "quest").Length > 0)
        {
            add(ValidationIssue.Error, "complete: count и quest/step взаимоисключающие", block.Id);
        }

        if (block.Tag == "lerp")
        {
            var from = block.Children.FirstOrDefault(c => c.Tag == "from");
            var to = block.Children.FirstOrDefault(c => c.Tag == "to");
            if (from is null || to is null)
            {
                add(ValidationIssue.Error, "lerp: нужны оба контейнера from и to", block.Id);
            }
            else
            {
                foreach (var container in new[] { from, to })
                {
                    foreach (var required in new[] { "rotation", "scale", "position" })
                    {
                        if (!container.Children.Any(x => x.Tag == required))
                        {
                            add(ValidationIssue.Error,
                                $"lerp/{container.Tag}: нет <{required}> — анимация не заработает", container.Id);
                        }
                    }
                }
            }
        }

        if (block.Tag == "reward" && Attr(block, "mode").Length == 0)
        {
            add(ValidationIssue.Error, "reward: не выбран тип награды", block.Id);
        }
    }

    /// <summary>Дельты SPEC: один info на шаг, replace/append только в шаблонах, data §7.</summary>
    private void ValidateDeltas(ProjectNode quest, Action<string, string, string?> add)
    {
        foreach (var step in quest.Steps)
        {
            var sid = Attr(step, "id");
            var infos = step.Children.Where(c => c.Tag == "info").ToList();
            if (infos.Count > 1)
            {
                add(ValidationIssue.Error, $"Шаг {sid}: больше одного info — Журнал возьмёт только первый", step.Id);
            }

            if (_templateConditions.ContainsKey(step.Tag))
            {
                continue;
            }

            Walk(new[] { step }, block =>
            {
                if (block.Tag is "replace" or "append")
                {
                    add(ValidationIssue.Warn,
                        $"<{block.Tag}> вне шаблонного шага игнорируется — цель попадёт только в info", block.Id);
                }
            });
        }

        Walk(quest.Steps, block =>
        {
            if (block.Tag == "speak" && _dictionaries.Get("npcs") is { } npcs)
            {
                var npc = Attr(block, "npc");
                if (npc.Length > 0 && !npcs.ContainsName(npc))
                {
                    add(ValidationIssue.Warn, $"NPC «{npc}» не найден в словаре", block.Id);
                }
            }

            if (!block.Attrs.TryGetValue("data", out var dataValue) || dataValue.Length == 0)
            {
                return;
            }

            var data = ParseNumber(dataValue);
            if (data is null || data <= 63)
            {
                return;
            }

            var mobs = _dictionaries.Get("mobs");
            var known = mobs is not null &&
                        data.Value >= 0 &&
                        data.Value <= int.MaxValue &&
                        data.Value == Math.Floor(data.Value) &&
                        mobs.Rows.Any(r => r.Id == (int)data.Value);
            if (!known)
            {
                add(ValidationIssue.Warn,
                    $"data={dataValue}: нет моба с таким номером (цвет только 0..63)", block.Id);
            }
        });

    }

    private string Signature(QuestBlock block)
    {
        var attrs = string.Join(";", block.Attrs
            .OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => p.Key + "=" + p.Value));
        return block.Tag + "|" + attrs;
    }

    private static double? ParseNumber(string value) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static string Attr(QuestBlock block, string key) =>
        block.Attrs.TryGetValue(key, out var value) ? value : "";

    private static void Walk(IEnumerable<QuestBlock> blocks, Action<QuestBlock> visit)
    {
        foreach (var block in blocks)
        {
            visit(block);
            Walk(block.Children, visit);
        }
    }
}
