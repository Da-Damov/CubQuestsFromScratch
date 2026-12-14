using System;
using System.Collections.Generic;

namespace CubQuestsFromScratch.Core;

/// <summary>
/// Демо-проект из HTML-функции seed() — эталон для фикстур экспорта.
/// Тексты переносятся 1:1, идентификаторы генерируются.
/// </summary>
public static class DemoProject
{
    public static Workspace Create()
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var q1 = ProjectNode.Quest("MyQuest.xml", "Основной Квест", "Wizard", WizardSteps());
        var q2 = ProjectNode.Quest(
            "WarriorFirstQuest.xml",
            "Маленькая Проблемка",
            "Warrior",
            WarriorSteps(),
            new QuestGate { Quest = "Основной Квест", Step = "go_to_warrior_step" });
        var q3 = ProjectNode.Quest("DailyViking.xml", "Ежедневный квест: Тренировка", "Viking", DailySteps(), daily: true);

        var p1 = new Project
        {
            Id = BlockId.New(),
            Name = "Кампания Волшебника",
            Modified = now,
            Tree =
            {
                ProjectNode.Folder("Акт 1 — Знакомство", new[]
                {
                    ProjectNode.Folder("Волшебник", new[] { q1 }),
                    ProjectNode.Folder("Аарон", new[] { q2 }),
                }),
                ProjectNode.Folder("Акт 2 — Испытания"),
            },
        };

        var p2 = new Project
        {
            Id = BlockId.New(),
            Name = "Ежедневки Теда",
            Modified = now - 86_400_000,
            Tree =
            {
                ProjectNode.Folder("Ежедневные", new[] { q3 }),
            },
        };

        return new Workspace
        {
            Projects = { p1, p2 },
            Pid = p1.Id,
            Qid = q1.Id,
            Theme = "dark",
        };
    }

    private static List<QuestBlock> WizardSteps() => new()
    {
        B("step", attrs: A("id", "#start"), kids: new[]
        {
            B("intro", "Привет, [FFAA00]как дела[-]?"),
            B("desc", "[FFAA00]Рад[-] тебя снова видеть! Как дела?"),
            B("option", attrs: A("to", "bad_mood_step", "text", "[FF0000]Плохо[-]")),
            B("option", attrs: A("to", "good_mood_step", "text", "[00FF00]Норм[-]"), kids: new[] { B("journal") }),
        }),

        B("step", attrs: A("id", "good_mood_step"), kids: new[]
        {
            B("intro", "Это хорошо, что хорошо.\nУ меня есть одно плёвое заданьеце для тебя. Готов ли его выполнить?"),
            B("desc", "Снова ты?\nМоё предложение всё ещё актуально. Готов приступить?"),
            B("option", attrs: A("to", "spider_hunt_step", "text", "Да"), kids: new[] { B("journal") }),
            B("option", attrs: A("to", "#start", "text", "Назад")),
        }),

        B("step", attrs: A("id", "spider_hunt_step"), kids: new[]
        {
            B("desc", "Хорошо. Попробуй убить парочку пауков для разминки. Также принеси мне яблочко, а то я уж больно проголодался"),
            B("item", attrs: A("name", "Apple", "count", "1")),
            B("option", attrs: A("to", "#close", "text", "Ок")),
            B("rewards", attrs: A("type", "Display"), kids: new[]
            {
                B("reward", attrs: A("mode", "exp", "exp", "300")),
                B("row", kids: new[]
                {
                    B("reward", attrs: A("mode", "item", "item", "Axe", "count", "5")),
                    B("reward", attrs: A("mode", "recipe", "recipe", "Sunshard Paula", "type", "Table")),
                }),
            }),
            B("label", "[FFAA00]Цель:[-] 2 паука и яблоко", attrs: A("location", "HUD"), kids: new[]
            {
                B("persist"),
                B("position", attrs: A("x", "-200", "y", "-300")),
                B("scale", attrs: A("x", "24", "y", "24")),
            }),
            B("info", kids: new[]
            {
                B("kill", attrs: A("enemy", "Spider", "count", "2")),
                B("collect", attrs: A("item", "Apple", "count", "1")),
                B("label", "Яблоко: "),
                B("item", attrs: A("name", "Apple", "count", "1")),
            }),
            B("option", attrs: A("auto", "after_hunt_step", "check", "0.5"), kids: new[]
            {
                B("kill", attrs: A("enemy", "Spider", "count", "2")),
                B("collect", attrs: A("item", "Apple", "count", "1")),
                B("notify", "[00FF00]Задание выполнено![-]\nВернись к Волшебнику!"),
            }),
        }),

        B("step", attrs: A("id", "after_hunt_step"), kids: new[]
        {
            B("desc", "Отлично! Ты справился"),
            B("option", attrs: A("to", "spider_hunt_step", "text", "Уйти")),
            B("option", attrs: A("to", "go_to_warrior_step", "text", "Ок"), kids: new[]
            {
                B("remove", attrs: A("item", "Apple", "count", "1")),
                B("reward", attrs: A("mode", "exp", "exp", "300")),
                B("reward", attrs: A("mode", "item", "item", "Axe", "count", "5")),
                B("reward", attrs: A("mode", "recipe", "recipe", "Sunshard Paula", "type", "Table")),
            }),
            B("info", kids: new[]
            {
                B("label", "Вернись к Волшебнику и скажи, что ты убил всех пауков"),
            }),
        }),

        B("step", attrs: A("id", "go_to_warrior_step"), kids: new[]
        {
            B("desc", "На этом пока что всё. Сходи к Аарону, может быть, у него есть что-то для тебя"),
            B("option", attrs: A("to", "#close", "text", "Ок")),
            B("info", kids: new[] { B("label", "Выполни поручение от Аарона") }),
            B("option", attrs: A("auto", "return_from_warrior_step"), kids: new[]
            {
                B("complete", attrs: A("quest", "Маленькая Проблемка", "step", "after_aragog_step")),
            }),
        }),

        B("step", attrs: A("id", "return_from_warrior_step"), kids: new[]
        {
            B("desc", "Аарон сказал, ты отлично справился! Держи награду, Наездник Дракона."),
            B("option", attrs: A("to", "#end", "text", "Спасибо"), kids: new[]
            {
                B("reward", attrs: A("mode", "exp", "exp", "200")),
            }),
        }),

        B("step", attrs: A("id", "bad_mood_step"), kids: new[]
        {
            B("intro", "Очень жаль! Крепись там"),
            B("desc", "Понимаю, что тебе сейчас не хорошо, крепись там!"),
            B("option", attrs: A("to", "brew_health_potion_step", "text", ":("), kids: new[] { B("journal") }),
            B("option", attrs: A("to", "#start", "text", "Назад")),
        }),

        B("step", attrs: A("id", "brew_health_potion_step"), kids: new[]
        {
            B("desc", "Могу предложить тебе сварить Зелье Здоровья. Это должно помочь поднять тебе настроение."),
            B("label", "Вот рецепт:"),
            B("recipe", attrs: A("name", "Health Potion", "type", "Cauldron")),
            B("row", kids: new[]
            {
                B("label", "Скрафти Котел"),
                B("item", attrs: A("name", "Cauldron", "count", "0")),
                B("label", "и помести:"),
            }),
            B("row", kids: new[]
            {
                B("item", attrs: A("name", "Lilia Flower", "count", "1")),
                B("item", attrs: A("name", "water", "count", "1")),
                B("item", attrs: A("name", "Energy", "count", "1")),
            }),
            B("info", kids: new[]
            {
                B("label", "Свари Зелье Здоровья по рецепту. После приготовления подойди к Волшебнику!"),
            }),
            B("option", attrs: A("auto", "drink_potion_step"), kids: new[]
            {
                B("collect", attrs: A("item", "Health Potion", "count", "1")),
            }),
        }),

        B("consumestep", attrs: A("id", "drink_potion_step"), kids: new[]
        {
            B("intro", "Теперь выпей это Зелье! Тебе сразу же полегчает"),
            B("desc", "Давай пей. Чего ты ждёшь?"),
            B("finish", "Вот видишь. Я прямо вижу, как ты стал здоровее выглядеть!"),
            B("consume", attrs: A("target", "Player", "item", "Health Potion", "count", "1")),
            B("rewards", kids: new[] { B("reward", attrs: A("mode", "exp", "exp", "50")) }),
            B("option", attrs: A("to", "#end_dark_side", "text", "Ок")),
        }),

        B("step", attrs: A("id", "#end"), kids: new[]
        {
            B("desc", "Прощай, Наездник Дракона! Рад был повидаться"),
            B("option", attrs: A("to", "#close", "text", "Пока")),
        }),

        B("step", attrs: A("id", "#end_dark_side"), kids: new[]
        {
            B("desc", "Пока, Наездник Дракона. Был рад повидаться!"),
            B("option", attrs: A("to", "#close", "text", ". . .")),
        }),
    };

    private static List<QuestBlock> WarriorSteps() => new()
    {
        B("step", attrs: A("id", "#start"), kids: new[]
        {
            B("desc", "Привет, Наездник Дракона. Полагаю, тебя послал Волшебник. Чтож, у меня есть для тебя небольшое заданьеце"),
            B("option", attrs: A("to", "small_problem_step", "text", "?"), kids: new[] { B("journal") }),
        }),

        B("step", attrs: A("id", "small_problem_step"), kids: new[]
        {
            B("desc", "Говорят, на дне земных провалов растут самые вкусные яблочки. Но там сидит огромный паук — [FF0000]Арагог[-]. Я даже мелких паучков страшусь! Поможешь?"),
            B("rewards", attrs: A("type", "Display"), kids: new[]
            {
                B("reward", attrs: A("mode", "exp", "exp", "500")),
                B("reward", attrs: A("mode", "item", "item", "Gold Coin", "count", "30")),
            }),
            B("option", attrs: A("to", "before_aragog_step", "text", "Да")),
        }),

        B("step", attrs: A("id", "before_aragog_step"), kids: new[]
        {
            B("desc"),
            B("label", "[FF0000]А-А-А-А! ОН УЖЕ ЗДЕСЬ![-]\nКто не спрятался — я не виноват!"),
            B("option", attrs: A("to", "battle_aragog_step", "text", "!!!")),
        }),

        B("step", attrs: A("id", "battle_aragog_step"), kids: new[]
        {
            B("fade", attrs: A("start", "3", "delay", "1.5", "reverse", "1"), kids: new[]
            {
                B("color", attrs: A("name", "white")),
            }),
            B("info", kids: new[]
            {
                B("label", "Убей [FF0000]Арагога[-]"),
                B("kill", attrs: A("enemy", "GiantSpider", "count", "1")),
            }),
            B("label", "[FF0000]АРАГОГ УЖЕ ЗДЕСЬ![-]", attrs: A("location", "HUD"), kids: new[]
            {
                B("persist"),
                B("lerp", attrs: A("loop", "false", "reverse", "false", "speed", "2", "start", "0", "wait", "0"), kids: new[]
                {
                    B("from", kids: new[]
                    {
                        B("scale", attrs: A("x", "50", "y", "50")),
                        B("position", attrs: A("x", "-1300", "y", "0")),
                        B("rotation", attrs: A("angle", "0")),
                    }),
                    B("to", kids: new[]
                    {
                        B("scale", attrs: A("x", "50", "y", "50")),
                        B("position", attrs: A("x", "1300", "y", "0")),
                        B("rotation", attrs: A("angle", "0")),
                    }),
                }),
            }),
            B("option", attrs: A("auto", "#close"), kids: new[]
            {
                B("clearmobs"),
                B("spawnmobs", attrs: A("value", "false")),
                B("spawn", attrs: A("mob", "GiantSpider", "distance", "3")),
            }),
            B("option", attrs: A("auto", "after_battle_aragog_step"), kids: new[]
            {
                B("kill", attrs: A("enemy", "GiantSpider", "count", "1")),
                B("spawn", attrs: A("mob", "Warrior", "distance", "5")),
            }),
            B("option", attrs: A("auto", "battle_aragog_step", "start", "3"), kids: new[]
            {
                B("delay", attrs: A("sec", "3")),
                B("existmobs", attrs: A("name", "GiantSpider"), kids: new[]
                {
                    B("inverse"),
                }),
            }),
        }),

        B("step", attrs: A("id", "after_battle_aragog_step"), kids: new[]
        {
            B("desc", "Да ты мне жизнь спас! Держи, ты заслужил"),
            B("rewards", attrs: A("type", "Award"), kids: new[]
            {
                B("reward", attrs: A("mode", "exp", "exp", "500")),
                B("reward", attrs: A("mode", "item", "item", "Gold Coin", "count", "30")),
            }),
            B("option", attrs: A("to", "after_aragog_step", "text", "Ок"), kids: new[]
            {
                B("reward", attrs: A("mode", "exp", "exp", "500")),
                B("reward", attrs: A("mode", "item", "item", "Gold Coin", "count", "30")),
            }),
            B("info", kids: new[] { B("label", "Скажи Аарону, что ты убил Арагога") }),
        }),

        B("step", attrs: A("id", "after_aragog_step"), kids: new[]
        {
            B("desc", "Пока, и ещё раз спасибо за помощь"),
            B("option", attrs: A("to", "#close", "text", "Ок"), kids: new[]
            {
                B("spawnmobs", attrs: A("value", "true")),
                B("attention"),
            }),
            B("info", kids: new[] { B("label", "Иди к Волшебнику и проверь, есть ли у него задания") }),
        }),

        B("step", attrs: A("id", "#end")),
    };

    private static List<QuestBlock> DailySteps() => new()
    {
        B("step", attrs: A("id", "#start"), kids: new[]
        {
            B("desc", "Хочешь стать сильнее, Наездник? Возвращайся каждый день — задания будут всё сложнее!"),
            B("option", attrs: A("auto", "dragon_lord_battle_step"), kids: new[]
            {
                B("complete", attrs: A("count", "10")),
                B("journal"),
            }),
            B("option", attrs: A("auto", "normal_battle_step"), kids: new[]
            {
                B("complete", attrs: A("count", "6")),
                B("journal"),
            }),
            B("option", attrs: A("auto", "training_step"), kids: new[] { B("journal") }),
        }),

        B("killstep", attrs: A("id", "training_step"), kids: new[]
        {
            B("intro", "Для разминки убей 3 пауков!"),
            B("desc", "Пауки ещё живы."),
            B("finish", "Молодец! Приходи завтра."),
            B("kill", attrs: A("enemy", "Spider", "count", "3")),
            B("rewards", kids: new[] { B("reward", attrs: A("mode", "exp", "exp", "50")) }),
            B("option", attrs: A("to", "#end", "text", "Ок")),
        }),

        B("killstep", attrs: A("id", "normal_battle_step"), kids: new[]
        {
            B("intro", "Ты окреп! Теперь одолей 3 Страйкеров."),
            B("desc", "Страйкеры ждут."),
            B("finish", "Вот это сила! До завтра."),
            B("kill", attrs: A("enemy", "Striker", "count", "3")),
            B("rewards", kids: new[] { B("reward", attrs: A("mode", "exp", "exp", "150")) }),
            B("option", attrs: A("to", "#end", "text", "Ок")),
        }),

        B("killstep", attrs: A("id", "dragon_lord_battle_step"), kids: new[]
        {
            B("intro", "Ты готов к главному: сразись с [FF0000]Повелителем Драконов[-]!"),
            B("desc", "Тиран ещё жив."),
            B("finish", "Невероятно! Ты легенда, Наездник Дракона."),
            B("kill", attrs: A("enemy", "DragonLord", "count", "1")),
            B("rewards", kids: new[]
            {
                B("reward", attrs: A("mode", "exp", "exp", "500")),
                B("reward", attrs: A("mode", "item", "item", "Gold Coin", "count", "10")),
            }),
            B("option", attrs: A("to", "#end", "text", "Ок")),
        }),

        B("step", attrs: A("id", "#end"), kids: new[]
        {
            B("desc", "Отдыхай. Завтра будет новое испытание!"),
            B("option", attrs: A("to", "#close", "text", "До завтра")),
        }),
    };

    private static Dictionary<string, string> A(params string[] pairs)
    {
        if (pairs.Length % 2 != 0)
        {
            throw new ArgumentException("Ожидались пары ключ/значение", nameof(pairs));
        }

        var attrs = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var i = 0; i < pairs.Length; i += 2)
        {
            attrs[pairs[i]] = pairs[i + 1];
        }

        return attrs;
    }

    private static QuestBlock B(
        string tag,
        string? text = null,
        QuestBlock[]? kids = null,
        Dictionary<string, string>? attrs = null) => new()
    {
        Id = BlockId.New(),
        Tag = tag,
        Text = text ?? "",
        Attrs = attrs ?? new Dictionary<string, string>(StringComparer.Ordinal),
        Children = kids is null ? new List<QuestBlock>() : new List<QuestBlock>(kids),
    };
}
