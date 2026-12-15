using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class TreePanelTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private sealed class FakeDialogs : IDialogService
    {
        public string? LastPromptTitle;
        public string? LastPromptValue;
        public string? LastPromptOk;
        public Action<string>? LastPromptAction;
        public string? LastConfirmTitle;
        public string? LastConfirmText;
        public string? LastConfirmOk;
        public Action? LastConfirmAction;
        public string? LastCustomTitle;
        public bool LastWide;
        public Func<Control>? LastBuilder;
        public bool Closed;

        public void ShowPrompt(string title, string value, string okLabel, Action<string> onOk)
        {
            LastPromptTitle = title;
            LastPromptValue = value;
            LastPromptOk = okLabel;
            LastPromptAction = onOk;
        }

        public void ShowConfirm(string title, string text, string okLabel, Action onOk)
        {
            LastConfirmTitle = title;
            LastConfirmText = text;
            LastConfirmOk = okLabel;
            LastConfirmAction = onOk;
        }

        public void ShowCustom(string title, bool wide, Func<Control> build, Action? onClose = null)
        {
            LastCustomTitle = title;
            LastWide = wide;
            LastBuilder = build;
        }

        public void Close() => Closed = true;
    }

    private static EditorContext NewContext(out ProjectStore store)
    {
        store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-tree-" + Guid.NewGuid().ToString("n") + ".json"));
        return new EditorContext(store, Registry);
    }

    [AvaloniaFact]
    public void Renders_Count_Folders_Quests_And_Roots()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);

        Assert.Equal("2 квеста", panel.CountText);
        Assert.Equal("Перетащи сюда, чтобы вынести в корень", panel.RootDropText);
        Assert.Contains(panel.Rows, r => r.IsFolder && r.DisplayName == "Акт 1 — Знакомство");
        Assert.Contains(panel.Rows, r => !r.IsFolder && r.DisplayName == "Основной Квест" && r.IsActive);
        Assert.Contains(panel.Rows, r => !r.IsFolder && r.DisplayName == "Маленькая Проблемка" && !r.IsActive);
        Assert.Equal(6, panel.Rows.Count); // 4 папки + 2 квеста
    }

    [AvaloniaFact]
    public void Fold_Hides_Children_And_Toggles()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);
        var folder = ProjectTree.AllQuests(context.ActiveProject!.Tree).First().Quest.Id;
        var act1 = context.ActiveProject!.Tree[0];
        var rowsBefore = panel.Rows.Count;

        panel.ToggleFold(act1.Id);
        Assert.True(panel.IsFolded(act1.Id));
        Assert.True(panel.Rows.Count < rowsBefore);
        Assert.DoesNotContain(panel.Rows, r => r.DisplayName == "Основной Квест");

        panel.ToggleFold(act1.Id);
        Assert.False(panel.IsFolded(act1.Id));
        Assert.Equal(rowsBefore, panel.Rows.Count);
    }

    [AvaloniaFact]
    public void Search_Filters_Quests_With_Path_And_NoResults()
    {
        var context = NewContext(out _);
        var daily = context.Data.Projects[1];
        context.Pid = daily.Id;
        context.Qid = ProjectTree.AllQuests(daily.Tree)[0].Quest.Id;
        context.Refresh();
        var panel = new TreePanel(context);

        panel.Query = "ежеднев";
        var row = Assert.Single(panel.Rows);
        Assert.Equal("Ежедневный квест: Тренировка", row.DisplayName);
        Assert.Equal("Ежедневные · DailyViking.xml", row.SubText);

        panel.Query = "нет такого";
        Assert.Empty(panel.Rows);
        var texts = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(panel)
            .OfType<TextBlock>().Select(t => t.Text ?? "").ToList();
        Assert.Contains("Ничего не найдено по «нет такого»", texts);
    }

    [AvaloniaFact]
    public void Sort_ByName_Orders_Alphabetically()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);

        panel.Sort = "name";
        var folders = panel.Rows.Where(r => r.IsFolder).Select(r => r.DisplayName).ToList();
        Assert.Equal(new[] { "Акт 1 — Знакомство", "Аарон", "Волшебник", "Акт 2 — Испытания" }, folders);
    }

    [AvaloniaFact]
    public void OpenQuest_Sets_Active_And_Clears_Selection()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);
        var other = ProjectTree.AllQuests(context.ActiveProject!.Tree).First(x => x.Quest.Id != context.Qid).Quest;
        context.Selection.SelectQuest();

        panel.OpenQuest(other.Id);

        Assert.Equal(other.Id, context.Qid);
        Assert.Empty(context.Selection.Ids);
        Assert.False(context.Selection.IsQuestSelected);
    }

    [AvaloniaFact]
    public void CreateFolder_And_Quest_Follow_Html()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);
        var folder = context.ActiveProject!.Tree[0];

        Assert.True(panel.CreateFolder("Новая", folder.Id));
        Assert.Equal("Папка создана", context.LastToast?.Message);
        Assert.Contains(folder.Children, c => c.IsFolder && c.Name == "Новая");

        var quest = panel.CreateQuest(folder.Id)!;
        Assert.Equal("NewQuest.xml", quest.File);
        Assert.Equal("Новый квест", quest.Title);
        Assert.Equal("Wizard", quest.Npc);
        Assert.Equal(new[] { "#start", "#end" }, quest.Steps.Select(s => s.Attrs["id"]));
        Assert.Equal("Привет, Наездник Дракона!", quest.Steps[0].Children[0].Text);
        Assert.Equal("Ок", quest.Steps[0].Children[1].Attrs["text"]);
        Assert.Equal("#close", quest.Steps[0].Children[1].Attrs["to"]);
        Assert.Equal(quest.Id, context.Qid);
        Assert.True(context.Selection.IsQuestSelected);
        Assert.Equal("ins", context.RightTab);
        Assert.Equal("Квест создан: NewQuest.xml", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void RenameQuest_Validates_Html_Messages()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);
        var quest = context.ActiveQuest!;

        Assert.False(panel.RenameQuest(quest.Id, "  ", "a.xml"));
        Assert.Equal("Название не может быть пустым", context.LastToast?.Message);

        Assert.False(panel.RenameQuest(quest.Id, "T", ""));
        Assert.Equal("Имя файла не может быть пустым", context.LastToast?.Message);

        Assert.False(panel.RenameQuest(quest.Id, "T", "a/b"));
        Assert.Equal("Недопустимые символы в имени файла", context.LastToast?.Message);

        Assert.False(panel.RenameQuest(quest.Id, "T", "WarriorFirstQuest"));
        Assert.Equal("Файл с таким именем уже есть в проекте", context.LastToast?.Message);

        Assert.True(panel.RenameQuest(quest.Id, " Новое ", "NewFile"));
        Assert.Equal("Новое", quest.Title);
        Assert.Equal("NewFile.xml", quest.File);
        Assert.Equal("Квест переименован", context.LastToast?.Message);
    }

    [AvaloniaFact]
    public void RenameFolder_And_Modal_Requests()
    {
        var context = NewContext(out _);
        var dialogs = new FakeDialogs();
        context.Dialogs = dialogs;
        var panel = new TreePanel(context);
        var folder = context.ActiveProject!.Tree[0];

        panel.RequestRename(folder.Id);
        Assert.Equal("Имя папки", dialogs.LastPromptTitle);
        Assert.Equal("Сохранить", dialogs.LastPromptOk);
        dialogs.LastPromptAction!("Папка X");
        Assert.Equal("Папка X", folder.Name);
        Assert.Equal("Переименовано", context.LastToast?.Message);

        panel.RequestNewFolder(folder.Id);
        Assert.Equal("Новая папка", dialogs.LastPromptTitle);
        Assert.Equal("Новая папка", dialogs.LastPromptValue);
        Assert.Equal("Создать", dialogs.LastPromptOk);

        var quest = ProjectTree.AllQuests(context.ActiveProject!.Tree).First().Quest;
        panel.RequestQuestRename(quest);
        Assert.Equal("✎ Переименовать квест", dialogs.LastCustomTitle);
        Assert.NotNull(dialogs.LastBuilder);
        var content = dialogs.LastBuilder!();
        Assert.NotNull(content);
    }

    [AvaloniaFact]
    public void MoveOptions_Excludes_Self_And_Descendants_And_DropNode_Moves()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);
        var act1 = context.ActiveProject!.Tree[0];
        var inner = act1.Children[0];
        var quest = ProjectTree.AllQuests(context.ActiveProject.Tree).First(x => x.Quest.File == "MyQuest.xml").Quest;

        var options = panel.MoveOptions(act1.Id);
        Assert.Equal("root", options[0].TargetId);
        Assert.Equal("Корень проекта", options[0].Label);
        Assert.DoesNotContain(options, o => o.TargetId == act1.Id || o.TargetId == inner.Id);
        Assert.Contains(options, o => o.TargetId == context.ActiveProject.Tree[1].Id && o.Depth == 1);

        Assert.True(panel.DropNode(quest.Id, context.ActiveProject.Tree[1].Id));
        Assert.Equal("Перемещено в «Акт 2 — Испытания»", context.LastToast?.Message);
        Assert.Contains(context.ActiveProject.Tree[1].Children, c => c.Id == quest.Id);

        Assert.True(panel.DropNode(quest.Id, "root"));
        Assert.Equal("Перемещено в корень", context.LastToast?.Message);
        Assert.Equal(quest.Id, context.ActiveProject.Tree[^1].Id);

        var warrior = ProjectTree.AllQuests(context.ActiveProject.Tree)
            .First(x => x.Quest.File == "WarriorFirstQuest.xml").Quest;
        Assert.False(panel.DropNode(quest.Id, warrior.Id));
        Assert.Equal("Квест нельзя вложить в квест", context.LastToast?.Message);

        var otherFolder = context.ActiveProject.Tree.OfType<ProjectNode>().First(f => f.IsFolder);
        Assert.False(panel.DropNode(act1.Id, inner.Id));
        Assert.Equal("Нельзя вложить папку в саму себя", context.LastToast?.Message);
    }

    private static string FileQuestId(EditorContext context) =>
        ProjectTree.AllQuests(context.ActiveProject!.Tree).Last().Quest.Id;

    [AvaloniaFact]
    public void DeleteNode_Selects_Next_Quest_And_Undo_Restores()
    {
        var context = NewContext(out _);
        var panel = new TreePanel(context);
        var quest = context.ActiveQuest!;
        var project = context.ActiveProject!;

        Assert.True(panel.DeleteNode(quest.Id));
        Assert.Equal("Удалено", context.LastToast?.Message);
        Assert.Equal("Отменить", context.LastToast?.ActionLabel);
        Assert.DoesNotContain(ProjectTree.AllQuests(project.Tree), x => x.Quest.Id == quest.Id);
        Assert.False(string.IsNullOrEmpty(context.Qid));

        context.LastToast!.Action!();
        Assert.Contains(ProjectTree.AllQuests(context.ActiveProject!.Tree), x => x.Quest.File == quest.File);
    }

    [AvaloniaFact]
    public void Delete_Confirm_Text_Matches_Html()
    {
        var context = NewContext(out _);
        var dialogs = new FakeDialogs();
        context.Dialogs = dialogs;
        var panel = new TreePanel(context);
        var folder = context.ActiveProject!.Tree[0];

        panel.RequestDelete(folder.Id);
        Assert.Equal("Удалить папку", dialogs.LastConfirmTitle);
        Assert.Equal("«Акт 1 — Знакомство» и вложенные квесты (2) будут удалены. Действие можно отменить (Ctrl+Z).", dialogs.LastConfirmText);
        Assert.Equal("Удалить", dialogs.LastConfirmOk);

        panel.RequestMove(folder.Id);
        Assert.Equal("⤴ Переместить «Акт 1 — Знакомство»", dialogs.LastCustomTitle);
    }
}
