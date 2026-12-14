using System;
using System.Collections.Generic;
using System.Linq;
using CubQuestsFromScratch.Core;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public static class BlockTestExtensions
{
    public static QuestBlock With(this QuestBlock block, params (string Key, string Value)[] attrs)
    {
        foreach (var (key, value) in attrs)
        {
            block.Attrs[key] = value;
        }

        return block;
    }
}

public class ValidatorTests
{
    private static Registry Registry => Registry.Load(RepoPaths.Registry);

    private static QuestValidator Validator(
        DictionarySet? dictionaries = null,
        IEnumerable<string>? bosses = null) =>
        new(Registry, dictionaries, bosses);

    private static QuestBlock Block(string tag, string? text = null, params QuestBlock[] kids)
    {
        var block = new QuestBlock { Id = BlockId.New(), Tag = tag, Text = text ?? "" };
        block.Children.AddRange(kids);
        return block;
    }

    private static QuestBlock Step(string id, params QuestBlock[] kids) =>
        Block("step", null, kids).With(("id", id));

    private static ProjectNode Quest(string file, string title, string npc, params QuestBlock[] steps) =>
        ProjectNode.Quest(file, title, npc, steps);

    private static Project ProjectWith(params ProjectNode[] quests)
    {
        var project = new Project { Id = "p", Name = "П", Modified = 0 };
        project.Tree.AddRange(quests);
        return project;
    }

    private static IReadOnlyList<ValidationIssue> Validate(Project project, QuestValidator? validator = null) =>
        (validator ?? Validator()).Validate(project);

    private static void AssertHas(IReadOnlyList<ValidationIssue> issues, string severity, string messagePart) =>
        Assert.Contains(issues, i => i.Severity == severity && i.Message.Contains(messagePart, StringComparison.Ordinal));

    private static QuestBlock Button(string text = "Ок", string to = "#close") =>
        Block("option").With(("to", to), ("text", text));

    // ── Демо-проект ────────────────────────────────────────────────────────

    [Fact]
    public void Demo_MatchesHtmlValidate()
    {
        var workspace = DemoProject.Create();
        var validator = QuestValidator.FromData();

        var first = validator.Validate(workspace.Projects[0]);
        var second = validator.Validate(workspace.Projects[1]);

        // HTML validate() на демо-проекте: row не разрешает reward (seed), пустой #end у Аарона.
        Assert.True(first.Count == 3, string.Join(" | ", first.Select(i => i.Message)));
        Assert.Equal(2, first.Count(i => i.IsError &&
            i.Message == "<reward> не может быть внутри <row> (см. allowed в реестре)"));
        Assert.Contains(first, i => !i.IsError &&
            i.Message == "Шаг #end: нет текста и нет авто-опции #close первой — будет «пустой экран»");
        Assert.Empty(second);
    }

    // ── Структура квеста ──────────────────────────────────────────────────

    [Fact]
    public void QuestLevel_ChecksTitleFileStartEndDuplicatesGate()
    {
        var bad = Quest("bad", "  ", "Wizard", Step("#start", Block("desc", "x")));
        var project = ProjectWith(bad, Quest("bad", "Т", "Wizard", Step("#start"), Step("#start")));
        var issues = Validate(project);

        AssertHas(issues, "error", "Пустой title квеста");
        AssertHas(issues, "error", "Имя файла должно заканчиваться на .xml");
        AssertHas(issues, "error", "Нет обязательного шага #end");
        AssertHas(issues, "error", "Дубликаты id шагов");
        AssertHas(issues, "error", "Дубликат имени файла в проекте");
    }

    [Fact]
    public void Gate_UnknownQuestWarns()
    {
        var quest = Quest("a.xml", "Т", "Wizard", Step("#start", Block("desc", "x")), Step("#end"));
        quest.Gate = new QuestGate { Quest = "Нет такого" };
        var issues = Validate(ProjectWith(quest));

        AssertHas(issues, "warn", "Гейт ссылается на неизвестный квест «Нет такого» (регистр важен)");
    }

    [Fact]
    public void UnknownTagAndRequiredAttribute()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x"), Block("wat")),
            Step("#end", Block("item"))));

        var issues = Validate(project);

        AssertHas(issues, "error", "Неизвестный тег <wat> — нет в реестре");
        AssertHas(issues, "error", "<item>: не заполнен обязательный атрибут «name»");
    }

    [Fact]
    public void Close_OnlyInsideOption()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x"), Block("close")),
            Step("#end")));

        AssertHas(Validate(project), "error", "<close> не может быть внутри <step> (см. allowed в реестре)");
    }

    // ── Шаг ───────────────────────────────────────────────────────────────

    [Fact]
    public void Step_ButtonsLimitAndEmptyScreen()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start",
                Button(), Button(), Button(), Button(), Button()),
            Step("#end")));

        var issues = Validate(project);

        AssertHas(issues, "error", "Шаг #start: 5 кнопок — игра покажет только 4");
        AssertHas(issues, "warn", "Шаг #start: нет текста и нет авто-опции #close первой — будет «пустой экран»");
    }

    [Fact]
    public void Info_RulesAndDelta()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start",
                Block("desc", "x"),
                Block("info", null, Block("desc", "цель"), Block("row", null, Block("label", "строка"))),
                Block("info", null, Block("label", "ещё"))),
            Step("#end")));

        var issues = Validate(project);

        AssertHas(issues, "error", "Шаг #start: больше одного info — Журнал возьмёт только первый");
        AssertHas(issues, "error", "row внутри info ломает вывод иконок в Журнале");
        AssertHas(issues, "error", "<desc> не может быть внутри <info> (см. allowed в реестре)");
    }

    [Fact]
    public void InfoTargets_MustMatchAutoOptions()
    {
        var auto = Block("option").With(("auto", "next"));
        auto.Children.Add(Block("kill").With(("enemy", "Spider"), ("count", "2")));

        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start",
                Block("desc", "x"),
                Block("info", null, Block("kill").With(("enemy", "Spider"), ("count", "3"))),
                auto),
            Step("next", Block("desc", "дальше")),
            Step("#end")));

        AssertHas(Validate(project), "warn", "Цель <kill> в info не совпадает ни с одной авто-опцией");
    }

    [Fact]
    public void TemplateStep_Rules()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x")),
            Block("killstep", null,
                Block("intro", "убей"),
                Block("collect").With(("item", "Apple")),
                Button(),
                Button("Ещё", "#end")),
            Step("#end")));

        var issues = Validate(project);

        AssertHas(issues, "error", "killstep: условие <collect> не подходит (нужно <kill>)");
        AssertHas(issues, "error", "killstep: разрешена только одна кнопка");
    }

    [Fact]
    public void Option_Rules()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start",
                Block("desc", "x"),
                Button("Ок", "нет_шага"),
                Block("option").With(("to", "#close"), ("auto", "#end")),
                Block("option").With(("auto", "")),
                Block("option").With(("auto", "next"), ("check", "0,5")),
                Block("option").With(("auto", "next"), ("start", "3")),
                Block("option", null, Block("delay").With(("sec", "4"))).With(("auto", "next"), ("start", "3"))),
            Step("next", Block("desc", "дальше")),
            Step("#end")));

        var issues = Validate(project);

        AssertHas(issues, "error", "Переход на несуществующий шаг «нет_шага»");
        AssertHas(issues, "error", "Опция: одновременно to и auto");
        AssertHas(issues, "error", "Авто-опция: не указан шаг перехода");
        AssertHas(issues, "error", "check: дробная часть через ТОЧКУ (0.5), не запятую");
        AssertHas(issues, "warn", "start без вложенного <delay sec> не работает — добавь пару");
        AssertHas(issues, "warn", "delay sec должен совпадать со start авто-опции (пара)");
    }

    [Fact]
    public void Block_Rules_CountCompleteLerpReward()
    {
        var noFrom = Block("lerp", null, Block("to", null, Block("scale"), Block("position")));
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start",
                Block("desc", "x"),
                Block("kill").With(("enemy", "Spider"), ("count", "0")),
                Block("complete").With(("quest", "К"), ("count", "2")),
                noFrom,
                Block("reward")),
            Step("#end")));

        var issues = Validate(project);

        AssertHas(issues, "error", "<kill>: count должен быть > 0");
        AssertHas(issues, "error", "complete: count и quest/step взаимоисключающие");
        AssertHas(issues, "error", "lerp: нужны оба контейнера from и to");
        AssertHas(issues, "error", "reward: не выбран тип награды");
    }

    [Fact]
    public void Spawns_BossesAndCrowd()
    {
        QuestBlock Spawn(string mob) => Block("spawn").With(("mob", mob), ("distance", "3"));

        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x"),
                Spawn("Boss"), Spawn("Boss"),
                Spawn("Pig"), Spawn("Pig"), Spawn("Pig"), Spawn("Pig")),
            Step("#end")));

        var issues = Validate(project, Validator(bosses: new[] { "Boss" }));

        AssertHas(issues, "warn", "Босс Boss: заспавнится гарантированно только 1");
        AssertHas(issues, "warn", "Pig: больше 3 за раз — остальные могут не появиться");
    }

    [Fact]
    public void Daily_RequiresDescendingCompleteCounts()
    {
        QuestBlock Auto(string step, string count) =>
            Block("option", null, Block("complete").With(("count", count))).With(("auto", step));

        var quest = Quest("a.xml", "Т", "Wizard",
            Step("#start",
                Block("desc", "x"),
                Auto("s1", "6"),
                Auto("s2", "10"),
                Auto("s3", "2")),
            Step("s1", Block("desc", "1")),
            Step("s2", Block("desc", "2")),
            Step("s3", Block("desc", "3")),
            Step("#end"));
        quest.Daily = true;

        AssertHas(Validate(ProjectWith(quest)), "warn", "Daily: опции с complete count должны идти по убыванию");
    }

    [Fact]
    public void ExistMobsInverse_MustBeBelowKillOption()
    {
        QuestBlock KillAuto() => Block("option", null, Block("kill").With(("enemy", "Spider")))
            .With(("auto", "next"));

        QuestBlock ExistAuto() => Block("option", null,
                Block("existmobs", null, Block("inverse")).With(("name", "Spider")))
            .With(("auto", "next"));

        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x"), ExistAuto(), KillAuto()),
            Step("next", Block("desc", "дальше")),
            Step("#end")));

        AssertHas(Validate(project), "warn", "Авто-опция existmobs+inverse должна быть НИЖЕ опции с kill");
    }

    [Fact]
    public void EndBackButton_WithKillWarns()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x"), Block("kill").With(("enemy", "Spider"))),
            Step("#end", Block("desc", "конец"), Button("Назад", "#start"))));

        AssertHas(Validate(project), "warn", "Кнопка «Назад» из #end при заданиях на убийство ломает счётчики квеста");
    }

    // ── Дельты §7, §8, §1.13 ──────────────────────────────────────────────

    [Fact]
    public void Data_GreaterThan63_NeedsKnownMob()
    {
        QuestBlock Collect(string data) => Block("collect").With(("item", "Apple"), ("data", data));

        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x"), Collect("7"), Collect("200"), Collect("3")),
            Step("#end")));

        var issues = Validate(project, Validator(DictionarySet.LoadFromDirectory(RepoPaths.Dictionaries)));
        var dataWarnings = issues.Where(i => i.Message.StartsWith("data=", StringComparison.Ordinal)).ToList();

        Assert.Single(dataWarnings);
        Assert.Contains("data=200", dataWarnings[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Data_63_IsAlwaysValidColor()
    {
        var collect = Block("collect").With(("item", "Apple"), ("data", "63"));
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x"), Block("option", null, collect).With(("to", "#close"))),
            Step("#end", Block("desc", "конец"))));

        Assert.Empty(Validate(project));
    }

    [Fact]
    public void ReplaceAndAppend_OutsideTemplateWarn()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start",
                Block("desc", "x"),
                Block("replace", null, Block("info", null, Block("label", "цель")))),
            Step("#end")));

        AssertHas(Validate(project), "warn", "<replace> вне шаблонного шага игнорируется");
    }

    [Fact]
    public void Npc_UnknownNamesWarn()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "НеизвестныйНПС",
            Step("#start", Block("desc", "x"),
                Block("speak").With(("npc", "ДругойНПС"))),
            Step("#end")));

        var issues = Validate(project, Validator(DictionarySet.LoadFromDirectory(RepoPaths.Dictionaries)));

        AssertHas(issues, "warn", "NPC «НеизвестныйНПС» не найден в словаре");
        AssertHas(issues, "warn", "NPC «ДругойНПС» не найден в словаре");
    }

    [Fact]
    public void UnknownNpc_IsCleanForKnownNames()
    {
        var project = ProjectWith(Quest("a.xml", "Т", "Wizard",
            Step("#start", Block("desc", "x")),
            Step("#end", Block("desc", "конец"))));

        var issues = Validate(project, Validator(DictionarySet.LoadFromDirectory(RepoPaths.Dictionaries)));

        Assert.Empty(issues);
    }
}
