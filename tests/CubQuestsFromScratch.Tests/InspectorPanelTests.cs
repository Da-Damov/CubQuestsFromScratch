using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class InspectorPanelTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static EditorContext NewContext(out ProjectStore store)
    {
        store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-insp-" + Guid.NewGuid().ToString("n") + ".json"));
        return new EditorContext(store, Registry);
    }

    private static List<string> AllTexts(InspectorPanel panel)
    {
        var result = new List<string>();
        var tbs = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panel)
            .OfType<TextBlock>()
            .ToList();
        foreach (var tb in tbs)
        {
            if (tb.Text is not null)
            {
                result.Add(tb.Text);
            }
            else if (tb.Inlines is not null)
            {
                var sb = new System.Text.StringBuilder();
                foreach (var o in tb.Inlines)
                {
                    if (o is Run r)
                    {
                        sb.Append(r.Text ?? "");
                    }
                }

                result.Add(sb.ToString());
            }
        }

        return result;
    }

    private static void ContainsText(List<string> texts, string substring)
    {
        Assert.True(texts.Any(t => t.Contains(substring)),
            $"Текст «{substring}» не найден в {string.Join(" | ", texts)}");
    }

    private static QuestBlock WalkFirst(ProjectNode quest, string tag, Func<QuestBlock, bool>? pred = null)
    {
        return QuestTree.Walk(quest.Steps).First(n => n.Tag == tag && (pred is null || pred(n)));
    }

    [AvaloniaFact]
    public void NoQuest_Shows_EmptyState()
    {
        var context = NewContext(out _);
        context.Qid = "";
        var panel = new InspectorPanel(context);

        var texts = AllTexts(panel);
        ContainsText(texts, "Нет квеста");
        ContainsText(texts, "Открой квест из дерева проекта.");
    }

    [AvaloniaFact]
    public void Summary_Shows_Quest_Summary_And_Actions()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);

        var texts = AllTexts(panel);
        ContainsText(texts, "Сводка квеста");
        ContainsText(texts, "шагов");
        ContainsText(texts, "кнопок");
        ContainsText(texts, "условий");
        ContainsText(texts, "прохождений");
        ContainsText(texts, "Настройки квеста");
        ContainsText(texts, "＋ Шаг");
    }

    [AvaloniaFact]
    public void QuestHeader_Shows_Settings_Fields()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        context.Selection.SelectQuest();
        var texts = AllTexts(panel);

        ContainsText(texts, "Квест");
        ContainsText(texts, "Название (title) *");
        ContainsText(texts, "Имя файла");
        ContainsText(texts, "NPC");
        ContainsText(texts, "Гейт: квест (title, регистр важен)");
        ContainsText(texts, "Гейт: шаг");
        ContainsText(texts, "Латиница, без пробелов, .xml");
        ContainsText(texts, "⇩ XML квеста");
        ContainsText(texts, "Проверить");
        ContainsText(texts, "Корневой тег. Гейт ");
    }

    [AvaloniaFact]
    public void Block_Option_Shows_Seg_And_Fields()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var option = WalkFirst(quest, "option", n => n.Attrs.ContainsKey("to") && n.Attrs.ContainsKey("text"));
        context.Selection.Set(option.Id);

        var texts = AllTexts(panel);
        ContainsText(texts, "Кнопка");
        ContainsText(texts, "⚡ Авто-опция");
        ContainsText(texts, "Переход (кнопка)");
        ContainsText(texts, "Текст кнопки");
        ContainsText(texts, "↑ Выше");
        ContainsText(texts, "↓ Ниже");
        ContainsText(texts, "⧉ Дубликат");
        ContainsText(texts, "✕ Удалить");

        var toField = panel.Field("to");
        var textField = panel.Field("text");
        Assert.NotNull(toField);
        Assert.NotNull(textField);
        Assert.Equal("to", toField!.Key);
        Assert.Equal("text", textField!.Key);
    }

    [AvaloniaFact]
    public void SetOptionMode_Toggles_Button_And_Auto()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var option = WalkFirst(quest, "option", n => n.Attrs.ContainsKey("to") && n.Attrs.ContainsKey("text"));
        context.Selection.Set(option.Id);
        Assert.True(panel.SetOptionMode(option.Id, "auto"));

        Assert.False(option.Attrs.ContainsKey("to"));
        Assert.False(option.Attrs.ContainsKey("text"));
        Assert.True(option.Attrs.ContainsKey("auto"));
        Assert.Equal("0.5", option.Attrs["check"]);

        Assert.True(panel.SetOptionMode(option.Id, "button"));
        Assert.Equal("#close", option.Attrs["to"]);
        Assert.Equal("Ок", option.Attrs["text"]);
        Assert.False(option.Attrs.ContainsKey("auto"));
        Assert.False(option.Attrs.ContainsKey("check"));
        Assert.False(option.Attrs.ContainsKey("start"));
    }

    [AvaloniaFact]
    public void Reward_Block_Shows_Mode_Seg_And_Switch()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var reward = WalkFirst(quest, "reward", n => n.Attrs.TryGetValue("mode", out var m) && m == "exp" && n.Attrs.ContainsKey("exp"));
        context.Selection.Set(reward.Id);

        var texts = AllTexts(panel);
        ContainsText(texts, "Опыт");
        ContainsText(texts, "Предмет");
        ContainsText(texts, "Рецепт");

        Assert.True(panel.SetRewardMode(reward.Id, "item"));
        Assert.Equal("item", reward.Attrs["mode"]);
    }

    [AvaloniaFact]
    public void DuplicateBlock_Creates_Copy_And_Toast()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var option = WalkFirst(quest, "option", n => n.Attrs.ContainsKey("to") && n.Attrs.ContainsKey("text"));
        var step = quest.Steps.First(s => s.Children.Contains(option));
        var idx = step.Children.IndexOf(option);
        var before = step.Children.Count;

        context.Selection.Set(option.Id);
        Assert.True(panel.DuplicateBlock(option.Id));

        Assert.Equal(before + 1, step.Children.Count);
        var copy = step.Children[idx + 1];
        Assert.NotEqual(option.Id, copy.Id);
        Assert.Equal("Дубликат создан", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void DeleteBlock_System_Step_Is_Forbidden()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var sysStep = WalkFirst(quest, "step", n => QuestValidator.SystemSteps.Contains(n.Attrs["id"]));
        context.Selection.Set(sysStep.Id);

        Assert.False(panel.DeleteBlock(sysStep.Id));
        Assert.Equal("Системный шаг удалить нельзя", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void DeleteSelected_Removes_Tops_And_Toasts()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var options = QuestTree.Walk(quest.Steps)
            .Where(n => n.Tag == "option" && n.Attrs.ContainsKey("to") && n.Attrs.ContainsKey("text"))
            .Take(2)
            .Select(n => n.Id)
            .ToList();
        context.Selection.SetMany(options);

        var texts = AllTexts(panel);
        ContainsText(texts, "Выбрано блоков: 2");
        ContainsText(texts, "⧉ Дублировать все");
        ContainsText(texts, "✕ Удалить все");
        ContainsText(texts, "Снять выделение");

        Assert.True(panel.DeleteSelected());
        Assert.Equal("Удалено блоков: 2", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void ShiftBlock_Moves_Node()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var step = quest.Steps.Skip(1).First();

        context.Selection.Set(step.Id);
        Assert.True(panel.ShiftBlock(step.Id, -1));
        Assert.Equal(step.Id, quest.Steps[0].Id);
    }

    [AvaloniaFact]
    public void RenameStep_Id_Rewrites_Option_References()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var step = quest.Steps.First(s => s.Attrs["id"] == "good_mood_step");
        var option = QuestTree.Walk(quest.Steps)
            .First(n => n.Attrs.TryGetValue("to", out var t) && t == "good_mood_step");

        context.Selection.Set(step.Id);
        Assert.True(panel.SetAttribute(step.Id, "id", "renamed_good_step"));

        Assert.Equal("renamed_good_step", step.Attrs["id"]);
        Assert.Equal("renamed_good_step", option.Attrs["to"]);
        Assert.Equal("id обновлён, ссылки переписаны", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void SetAttribute_Invalid_And_Duplicate_Id()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var step = quest.Steps.First(s => s.Attrs["id"] == "good_mood_step");

        context.Selection.Set(step.Id);
        Assert.False(panel.SetAttribute(step.Id, "id", " "));
        Assert.Equal("Недопустимый id", context.LastToast?.Message);
        Assert.Equal("good_mood_step", step.Attrs["id"]);

        var other = quest.Steps.First(s => s.Attrs["id"] != "good_mood_step" && !QuestValidator.SystemSteps.Contains(s.Attrs["id"]));
        Assert.False(panel.SetAttribute(step.Id, "id", other.Attrs["id"]));
        Assert.Equal("Такой id уже есть в квесте", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void Data_Field_Shows_Both_Interpretations()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var collect = WalkFirst(quest, "collect");
        context.Selection.Set(collect.Id);

        Assert.True(panel.SetAttribute(collect.Id, "data", "1"));
        Assert.Equal("1", collect.Attrs["data"]);

        var field = panel.Field("data");
        Assert.NotNull(field);
        Assert.True(field!.IsDataPicker);
        Assert.Contains(panel.DataColors, c => c.Id == 1);
        Assert.Equal("#AAAAFF", panel.DataColors.First(c => c.Id == 1).Hex);
        Assert.Contains(panel.DataMobs, m => m.Id == 1);
        Assert.Equal("1 · Свинья (Pig)", panel.DataMobs.First(m => m.Id == 1).Label);

        var interpretation = panel.DescribeData("1");
        Assert.True(interpretation.HasColor);
        Assert.Equal("#AAAAFF", interpretation.ColorHex);
        Assert.True(interpretation.HasMob);
        Assert.Equal("1 · Свинья (Pig)", interpretation.MobLabel);

        panel.OpenDataPicker("color");
        Assert.Equal(64, panel.DataColorButtons.Count);
    }

    [AvaloniaFact]
    public void InsertColor_And_InsertNewline()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;
        var desc = WalkFirst(quest, "desc");
        context.Selection.Set(desc.Id);

        Assert.True(panel.InsertColor(desc.Id, 0, 0));
        Assert.StartsWith("[FFAA00]текст[-]", desc.Text ?? "");

        Assert.True(panel.InsertNewline(desc.Id, 0, 0));
        Assert.StartsWith("\n", desc.Text ?? "");
    }

    [AvaloniaFact]
    public void AddStep_Creates_Desc_And_Option()
    {
        var context = NewContext(out _);
        var panel = new InspectorPanel(context);
        var quest = context.ActiveQuest!;

        Assert.True(panel.AddStep());

        var step = QuestTree.Walk(quest.Steps).First(n => n.Tag == "step" && n.Children.Any(c => c.Tag == "desc" && c.Text == "Текст шага"));
        Assert.Equal("Текст шага", step.Children.First(c => c.Tag == "desc").Text);
        var opt = step.Children.First(c => c.Tag == "option");
        Assert.Equal("#close", opt.Attrs["to"]);
        Assert.Equal("Ок", opt.Attrs["text"]);
        Assert.Equal("Шаг добавлен", context.LastToast?.Message);
    }
}
