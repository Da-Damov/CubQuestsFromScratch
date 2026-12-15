using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class DialogServiceTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static EditorContext NewContext(out ProjectStore store)
    {
        store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-dialog-" + Guid.NewGuid().ToString("n") + ".json"));
        return new EditorContext(store, Registry);
    }

    private static List<Control> Descendants(Control root)
    {
        return Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(root).OfType<Control>().ToList();
    }

    private static List<T> OfType<T>(Control root) where T : Control
    {
        return Descendants(root).OfType<T>().ToList();
    }

    private static Button? ButtonWithText(List<Control> controls, string text)
    {
        return controls.OfType<Button>().FirstOrDefault(b => b.Content is string s && s == text);
    }

    [AvaloniaFact]
    public void ShowPrompt_CreatesModalWithInput()
    {
        var context = NewContext(out _);
        var service = (DialogService)context.Dialogs!;
        string? received = null;
        service.ShowPrompt("Новая папка", "Новая папка", "Создать", v => received = v);

        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var controls = Descendants(dialog!);

        var texts = OfType<TextBlock>(dialog!).Select(t => t.Text).ToList();
        Assert.Contains("Новая папка", texts);

        var input = OfType<TextBox>(dialog!).First(b => b.Name == "modalInput");
        Assert.Equal("Новая папка", input.Text);

        var buttons = controls.OfType<Button>().Select(b => b.Content).ToList();
        Assert.Contains("Отмена", buttons);
        Assert.Contains("Создать", buttons);
    }

    [AvaloniaFact]
    public void ShowPrompt_Ok_InvokesCallback_WithInputValue()
    {
        var context = NewContext(out _);
        var service = (DialogService)context.Dialogs!;
        string? received = null;
        service.ShowPrompt("Новая папка", "Новый текст", "Создать", v => received = v);

        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var ok = ButtonWithText(Descendants(dialog!), "Создать");
        Assert.NotNull(ok);
        ok!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, ok));

        Assert.Equal("Новый текст", received);
        Assert.Null(service.CurrentDialog);
    }

    [AvaloniaFact]
    public void ShowPrompt_Cancel_Closes_WithoutCallback()
    {
        var context = NewContext(out _);
        var service = (DialogService)context.Dialogs!;
        string? received = null;
        service.ShowPrompt("Новая папка", "Новый текст", "Создать", v => received = v);

        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var cancel = ButtonWithText(Descendants(dialog!), "Отмена");
        Assert.NotNull(cancel);
        cancel!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, cancel));

        Assert.Null(received);
        Assert.Null(service.CurrentDialog);
    }

    [AvaloniaFact]
    public void ShowConfirm_ShowsText_AndOk()
    {
        var context = NewContext(out _);
        var service = (DialogService)context.Dialogs!;
        var called = false;
        service.ShowConfirm("Удалить папку", "«Акт 1» будут удалены.", "Удалить", () => called = true);

        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var texts = OfType<TextBlock>(dialog!).Select(t => t.Text).ToList();
        Assert.Contains("Удалить папку", texts);
        Assert.Contains("«Акт 1» будут удалены.", texts);

        var ok = ButtonWithText(Descendants(dialog!), "Удалить");
        Assert.NotNull(ok);
        ok!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, ok));
        Assert.True(called);
        Assert.Null(service.CurrentDialog);
    }

    [AvaloniaFact]
    public void ShowCustom_ShowsTitle_AndContent()
    {
        var context = NewContext(out _);
        var service = (DialogService)context.Dialogs!;
        service.ShowCustom("✎ Переименовать квест", false, () => new TextBlock { Text = "Контент модалки" });

        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var texts = OfType<TextBlock>(dialog!).Select(t => t.Text).ToList();
        Assert.Contains("✎ Переименовать квест", texts);
        Assert.Contains("Контент модалки", texts);

        var close = ButtonWithText(Descendants(dialog!), "✕");
        Assert.NotNull(close);
        close!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, close));
        Assert.Null(service.CurrentDialog);
    }
}
