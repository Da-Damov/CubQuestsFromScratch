using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using CubQuestsFromScratch.UI.Shells;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class MobileShellTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static (MobileShell Shell, EditorContext Context, ProjectStore Store) NewShell()
    {
        var store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-mshell-" + Guid.NewGuid().ToString("n") + ".json"));
        var context = new EditorContext(store, Registry);
        var shell = new MobileShell(context);
        return (shell, context, store);
    }

    private static List<Control> Descendants(Control root) =>
        root.GetLogicalDescendants().OfType<Control>().ToList();

    private static List<string> TextOf(Control root) =>
        Descendants(root).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();

    private static List<string> ButtonTexts(Control root) =>
        Descendants(root).OfType<Button>().Select(b => b.Content?.ToString() ?? "").ToList();

    private static Control Named(Control root, string name) =>
        Descendants(root).First(c => c.Name == name);

    private static Button? FindButton(Control root, string content) =>
        Descendants(root).OfType<Button>()
            .FirstOrDefault(b => b.Content is string s && s == content);

    private static KeyEventArgs KeyEvent(Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        new()
        {
            RoutedEvent = InputElement.KeyDownEvent,
            Key = key,
            KeyModifiers = modifiers,
        };

    [AvaloniaFact]
    public void Starts_On_Mobile_Home_And_Opens_Editor()
    {
        var (shell, context, _) = NewShell();

        Assert.Equal("home", context.View);
        var texts = TextOf(shell);
        Assert.Contains("Проекты", texts);
        Assert.Contains("2 проекта", texts);
        Assert.Contains(Descendants(shell).OfType<TextBox>(), t => t.PlaceholderText == "Поиск проекта…");
        var sort = Descendants(shell).OfType<ComboBox>().First(c => c.Name == "homeSort");
        var sortItems = (sort.ItemsSource ?? Array.Empty<object>()).Cast<object>().Select(x => x.ToString()).ToList();
        Assert.Contains("Недавние", sortItems);
        Assert.Contains("Имя", sortItems);
        Assert.Contains("Квесты", sortItems);
        Assert.Contains("＋ Новый", ButtonTexts(shell));
        Assert.Contains("⚙", ButtonTexts(shell));
        Assert.Contains("◐", ButtonTexts(shell));
        Assert.Contains("Открыть", ButtonTexts(shell));
        Assert.DoesNotContain("Реестр XML", ButtonTexts(shell));
        Assert.True(TopLevel.GetAutoSafeAreaPadding(shell));

        shell.Home.OpenProject("Кампания Волшебника");
        Assert.Equal("editor", context.View);
        Assert.Equal("canvas", context.MobileTab);
        Assert.Equal("Кампания Волшебника", context.ActiveProject?.Name);
        var labels = Descendants(shell).OfType<TextBlock>().Select(t => t.Text).ToList();
        Assert.Contains("Проект", labels);
        Assert.Contains("Холст", labels);
        Assert.Contains("Блоки", labels);
        Assert.Contains("XML", labels);
        Assert.Contains("Проверка", labels);
        Assert.Equal("Кампания Волшебника", ((TextBlock)Named(shell, "projLabel")).Text);
    }

    [AvaloniaFact]
    public void Five_Tabs_Switch_Panes_And_Close_Sheet()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        context.SheetOpen = true;
        context.Refresh();

        Assert.True(((Control)Named(shell, "canvasPane")).IsVisible);
        Assert.False(((Control)Named(shell, "treePane")).IsVisible);

        var tabs = new[]
        {
            ("tabTreeBtn", "tree", "treePane"),
            ("tabBlocksBtn", "blocks", "blocksPane"),
            ("tabXmlBtn", "xml", "xmlPane"),
            ("tabCheckBtn", "check", "checkPane"),
            ("tabCanvasBtn", "canvas", "canvasPane"),
        };

        foreach (var (buttonName, tab, paneName) in tabs)
        {
            var button = (Button)Named(shell, buttonName);
            Assert.True(button.MinHeight >= 44);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, button));
            Assert.Equal(tab, context.MobileTab);
            Assert.False(context.SheetOpen);
            Assert.False(shell.SheetVisible);
            Assert.True(((Control)Named(shell, paneName)).IsVisible);
        }
    }

    [AvaloniaFact]
    public void Tap_Block_Selects_Without_Opening_Sheet_Then_Props_Button_Opens_It()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        var quest = context.ActiveQuest!;
        var blockId = quest.Steps[1].Id;

        // Тап по блоку на холсте меняет только выделение (как CanvasView.Selection.Set).
        shell.Canvas.Selection.Set(blockId);

        Assert.Equal(blockId, context.Selection.CurrentId);
        Assert.Equal(blockId, shell.Canvas.Selection.CurrentId);
        Assert.False(context.SheetOpen);
        Assert.False(shell.SheetVisible);
        Assert.True(((Control)Named(shell, "selbar")).IsVisible);

        var selbar = (Panel)shell.SelectionBar;
        var texts = TextOf(selbar);
        Assert.Contains("Шаг", texts);
        Assert.Contains("⚙ Свойства", ButtonTexts(selbar));
        Assert.Contains("↑", ButtonTexts(selbar));
        Assert.Contains("↓", ButtonTexts(selbar));
        Assert.Contains("⤴", ButtonTexts(selbar));
        Assert.Contains("⧉", ButtonTexts(selbar));
        Assert.Contains("✕", ButtonTexts(selbar));
        Assert.All(selbar.Children.OfType<Button>(), b => Assert.True(b.MinHeight >= 44));

        var props = FindButton(selbar, "⚙ Свойства")!;
        props.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, props));
        Assert.True(context.SheetOpen);
        Assert.True(shell.SheetVisible);
        Assert.Equal("Шаг", shell.SheetTitleText);

        var close = (Button)Named(shell, "sheetCloseBtn");
        close.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, close));
        Assert.False(context.SheetOpen);
        Assert.False(shell.SheetVisible);
    }

    [AvaloniaFact]
    public void Selbar_Quest_And_System_Step_States()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        var quest = context.ActiveQuest!;

        context.Selection.SelectQuest();
        var selbar = (Panel)shell.SelectionBar;
        Assert.Contains("Квест", TextOf(selbar));
        var questProps = FindButton(selbar, "⚙ Свойства")!;
        questProps.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, questProps));
        Assert.True(context.SheetOpen);
        Assert.Equal("Квест", shell.SheetTitleText);

        // Первый шаг демо — системный #start: дубль/удаление отключены.
        context.Selection.Set(quest.Steps[0].Id);
        var dup = FindButton(selbar, "⧉")!;
        var del = FindButton(selbar, "✕")!;
        Assert.False(dup.IsEnabled);
        Assert.False(del.IsEnabled);
    }

    [AvaloniaFact]
    public void Selbar_Actions_Shift_Duplicate_Delete_Move()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        var quest = context.ActiveQuest!;
        var blockId = quest.Steps[1].Id;
        context.Selection.Set(blockId);
        var selbar = (Panel)shell.SelectionBar;

        var down = FindButton(selbar, "↓")!;
        down.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, down));
        Assert.Equal(2, quest.Steps.FindIndex(s => s.Id == blockId));

        var up = FindButton(selbar, "↑")!;
        up.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, up));
        Assert.Equal(1, quest.Steps.FindIndex(s => s.Id == blockId));

        var count = quest.Steps.Count;
        var dup = FindButton(selbar, "⧉")!;
        dup.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, dup));
        Assert.Equal(count + 1, quest.Steps.Count);
        Assert.Equal("Дубликат создан", context.LastToast?.Message);

        var addedId = context.Selection.CurrentId!;
        var del = FindButton(selbar, "✕")!;
        del.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, del));
        Assert.Equal(count, quest.Steps.Count);
        Assert.DoesNotContain(quest.Steps, s => s.Id == addedId);

        context.Selection.Set(blockId);
        var move = FindButton((Panel)shell.SelectionBar, "⤴")!;
        move.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, move));
        Assert.NotNull(((DialogService)context.Dialogs!).CurrentDialog);
        Assert.True(((Control)Named(shell, "modalRoot")).IsVisible);
        Assert.Contains(TextOf(shell), t => t.Contains("Переместить «Шаг»"));
        var toEnd = Descendants(shell).OfType<Button>()
            .First(b => b.Content is string s && s == "В самый конец квеста");
        toEnd.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, toEnd));
        Assert.Null(((DialogService)context.Dialogs!).CurrentDialog);
        Assert.Equal(quest.Steps.Count - 1, quest.Steps.FindIndex(s => s.Id == blockId));
        Assert.Equal("Перемещено", context.LastToast?.Message);
        Assert.False(shell.SheetVisible);
    }

    [AvaloniaFact]
    public void AddStep_And_Escape_Closes_Modal_Then_Sheet()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        var before = context.ActiveQuest!.Steps.Count;

        Assert.True(shell.AddStep());
        Assert.Equal(before + 1, context.ActiveQuest!.Steps.Count);
        Assert.Equal("canvas", context.MobileTab);
        Assert.False(context.SheetOpen);
        Assert.Equal("Шаг добавлен", context.LastToast?.Message);

        Assert.True(shell.OpenBlockProps());
        Assert.True(shell.SheetVisible);
        context.Dialogs!.ShowPrompt("Новая папка", "Новая папка", "Создать", _ => { });
        Assert.False(context.SheetOpen);
        Assert.False(shell.SheetVisible);
        Assert.True(((Control)Named(shell, "modalRoot")).IsVisible);

        Assert.True(shell.HandleKey(KeyEvent(Key.Escape)));
        Assert.Null(((DialogService)context.Dialogs!).CurrentDialog);
        Assert.False(((Control)Named(shell, "modalRoot")).IsVisible);

        context.SheetOpen = true;
        context.Refresh();
        Assert.True(shell.SheetVisible);
        Assert.True(shell.HandleKey(KeyEvent(Key.Escape)));
        Assert.False(context.SheetOpen);
        Assert.False(shell.SheetVisible);
    }

    [AvaloniaFact]
    public void Go_Home_Button_Returns_To_Mobile_Home()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        context.Selection.Set(context.ActiveQuest!.Steps[0].Id);

        var home = (Button)Named(shell, "goHomeBtn");
        Assert.True(home.MinHeight >= 44);
        home.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, home));
        Assert.Equal("home", context.View);
        Assert.Empty(context.Selection.Ids);
        Assert.False(context.SheetOpen);
    }
}
