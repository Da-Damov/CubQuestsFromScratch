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

public class DesktopShellTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static (DesktopShell Shell, EditorContext Context, ProjectStore Store) NewShell()
    {
        var store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-shell-" + Guid.NewGuid().ToString("n") + ".json"));
        var context = new EditorContext(store, Registry);
        var shell = new DesktopShell(context);
        return (shell, context, store);
    }

    private static List<Control> Descendants(Control root) =>
        root.GetLogicalDescendants().OfType<Control>().ToList();

    private static List<string> TextOf(Control root) =>
        Descendants(root).OfType<TextBlock>().Select(t => t.Text ?? "").ToList();

    private static List<string> ButtonTexts(Control root) =>
        Descendants(root).OfType<Button>().Select(b => b.Content?.ToString() ?? "").ToList();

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
    public void Starts_On_Home_And_Opens_Project_Into_Three_Column_Editor()
    {
        var (shell, context, _) = NewShell();

        Assert.Equal("home", context.View);
        Assert.Contains("Проекты", TextOf(shell));
        Assert.Equal(2, shell.Home.Cards.Count);

        shell.Home.OpenProject("Кампания Волшебника");
        Assert.Equal("editor", context.View);
        Assert.Equal("Кампания Волшебника", context.ActiveProject?.Name);
        Assert.NotNull(context.ActiveQuest);
        Assert.Contains(shell.Tree.Rows, r => r.DisplayName == "Основной Квест");
        Assert.Contains(shell.Tree.Rows, r => r.DisplayName == "Акт 1 — Знакомство");
        Assert.Equal("Основной Квест", shell.Canvas.HatTitle);

        var texts = TextOf(shell);
        Assert.Contains("Кампания Волшебника", texts);
        Assert.Contains("Сохранение…", texts);
        Assert.Contains("Проверка", texts);
        Assert.Contains("Проект", texts);
        Assert.Contains("Волшебник", shell.Canvas.Chips);

        var buttons = ButtonTexts(shell);
        Assert.Contains("◂ Проекты", buttons);
        Assert.Contains("↩", buttons);
        Assert.Contains("↪", buttons);
        Assert.Contains("Реестр XML", buttons);
        Assert.Contains("⇩ Экспорт", buttons);
        Assert.Contains("Квест", buttons);
        Assert.Contains("＋ Шаг", buttons);
        Assert.Contains("−", buttons);
        Assert.Contains("＋", buttons);
        Assert.Contains("Блоки", buttons);
        Assert.Contains("Свойства", buttons);
        Assert.Contains("XML", buttons);
    }

    [AvaloniaFact]
    public void Hotkeys_Undo_Redo_Save_Delete_Esc()
    {
        var (shell, context, store) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        var beforeSteps = context.ActiveQuest!.Steps.Count;

        Assert.True(shell.Inspector.AddStep());
        Assert.Equal(beforeSteps + 1, context.ActiveQuest!.Steps.Count);
        var addedStep = context.ActiveQuest!.Steps.Single(s => s.Attrs.GetValueOrDefault("id") == "new_step");
        Assert.Equal(addedStep.Id, context.Selection.CurrentId);

        Assert.True(shell.HandleKey(KeyEvent(Key.Z, KeyModifiers.Control)));
        Assert.Equal(beforeSteps, context.ActiveQuest!.Steps.Count);
        Assert.Equal("Отменено", context.LastToast?.Message);

        Assert.True(shell.HandleKey(KeyEvent(Key.Z, KeyModifiers.Control | KeyModifiers.Shift)));
        Assert.Equal(beforeSteps + 1, context.ActiveQuest!.Steps.Count);
        Assert.Equal("Повторено", context.LastToast?.Message);

        Assert.True(shell.HandleKey(KeyEvent(Key.Z, KeyModifiers.Control)));
        Assert.Equal(beforeSteps, context.ActiveQuest!.Steps.Count);

        Assert.True(shell.HandleKey(KeyEvent(Key.Y, KeyModifiers.Control)));
        Assert.Equal(beforeSteps + 1, context.ActiveQuest!.Steps.Count);

        addedStep = context.ActiveQuest!.Steps.Single(s => s.Attrs.GetValueOrDefault("id") == "new_step");
        context.Selection.Set(addedStep.Id);
        Assert.True(shell.HandleKey(KeyEvent(Key.Delete)));
        Assert.DoesNotContain(context.ActiveQuest!.Steps, s => s.Id == addedStep.Id);
        Assert.Equal("Блок удалён", context.LastToast?.Message);

        context.Selection.Set(context.ActiveQuest!.Steps[0].Id);
        Assert.True(shell.HandleKey(KeyEvent(Key.Escape)));
        Assert.Empty(context.Selection.Ids);
        Assert.False(context.Selection.IsQuestSelected);

        Assert.True(shell.HandleKey(KeyEvent(Key.S, KeyModifiers.Control)));
        Assert.Equal("Сохранено локально", context.LastToast?.Message);
        Assert.True(File.Exists(store.FilePath));
    }

    [AvaloniaFact]
    public void Escape_Closes_Modal_Before_Clearing_Selection()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        context.Selection.Set(context.ActiveQuest!.Steps[0].Id);
        context.Dialogs!.ShowPrompt("Новая папка", "Новая папка", "Создать", _ => { });
        Assert.NotNull(((DialogService)context.Dialogs).CurrentDialog);

        Assert.True(shell.HandleKey(KeyEvent(Key.Escape)));
        Assert.Null(((DialogService)context.Dialogs).CurrentDialog);
        Assert.Single(context.Selection.Ids);

        Assert.True(shell.HandleKey(KeyEvent(Key.Escape)));
        Assert.Empty(context.Selection.Ids);
    }

    [AvaloniaFact]
    public void Canvas_And_Context_Selection_Are_Synchronized()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");
        var blockId = context.ActiveQuest!.Steps[0].Id;

        shell.Canvas.Selection.Set(blockId);
        Assert.Equal(blockId, context.Selection.CurrentId);
        Assert.Equal("ins", context.RightTab);

        context.Selection.SelectQuest();
        Assert.True(shell.Canvas.Selection.IsQuestSelected);

        context.Selection.SetMany(new[] { blockId, context.ActiveQuest.Steps[1].Id });
        Assert.Equal(context.Selection.Ids, shell.Canvas.Selection.Ids);
    }

    [AvaloniaFact]
    public void Modal_And_Toast_Overlays_Are_Rendered()
    {
        var (shell, context, _) = NewShell();
        context.Dialogs!.ShowConfirm("Удалить папку", "Текст подтверждения", "Удалить", () => { });
        var modalPanel = Descendants(shell).OfType<Panel>().First(p => p.Name == "modalRoot");
        Assert.True(modalPanel.IsVisible);
        Assert.Contains("Удалить папку", TextOf(shell));
        context.Notify("Привет");
        Assert.Contains("Привет", TextOf(shell));
        context.Dialogs.Close();
        Assert.False(modalPanel.IsVisible);
    }

    [AvaloniaFact]
    public void Toolbar_Buttons_Work_And_Return_Home()
    {
        var (shell, context, _) = NewShell();
        shell.Home.OpenProject("Кампания Волшебника");

        var zoom = context.Zoom;
        var zoomIn = Descendants(shell).OfType<Button>().First(b => b.Content is "＋");
        zoomIn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, zoomIn));
        Assert.Equal(Math.Min(1.4, zoom + 0.1), context.Zoom, 3);

        var theme = Descendants(shell).OfType<Button>().First(b => b.Content is "◐");
        var oldTheme = context.Data.Theme;
        theme.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, theme));
        Assert.NotEqual(oldTheme, context.Data.Theme);

        var goHome = FindButton(shell, "◂ Проекты");
        Assert.NotNull(goHome);
        goHome!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, goHome));
        Assert.Equal("home", context.View);
    }
}
