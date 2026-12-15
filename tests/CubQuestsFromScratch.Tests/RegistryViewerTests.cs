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

public class RegistryViewerTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static EditorContext NewContext(out ProjectStore store)
    {
        store = new ProjectStore(Path.Combine(Path.GetTempPath(), "qf-reg-" + Guid.NewGuid().ToString("n") + ".json"));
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
    public void RegistryViewer_Show_OpensModalWithRegistryTexts()
    {
        var context = NewContext(out _);
        RegistryViewer.Show(context);

        var service = (DialogService)context.Dialogs!;
        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var controls = Descendants(dialog!);

        var texts = OfType<TextBlock>(dialog!).Select(t => t.Text).ToList();
        Assert.Contains("Реестр — данные, не код. Конечные пользователи его не редактируют: он вшивается при сборке.", texts);
        var buttonTexts = controls.OfType<Button>().Select(b => b.Content).ToList();
        Assert.Contains("Теги", buttonTexts);
        Assert.Contains("Как добавить", buttonTexts);
        Assert.Contains("⇩ registry.xml", buttonTexts);
    }

    [AvaloniaFact]
    public void RegistryViewer_TagList_ShowsTags()
    {
        var context = NewContext(out _);
        RegistryViewer.Show(context);

        var service = (DialogService)context.Dialogs!;
        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var controls = Descendants(dialog!);
        var buttons = controls.OfType<Button>().Select(b => b.Content).ToList();
        Assert.Contains("<kill>", buttons);
    }

    [AvaloniaFact]
    public void RegistryViewer_GuideTab_ShowsGuide()
    {
        var context = NewContext(out _);
        RegistryViewer.Show(context);

        var service = (DialogService)context.Dialogs!;
        var dialog = service.CurrentDialog;
        Assert.NotNull(dialog);
        var controls = Descendants(dialog!);
        var guideTab = ButtonWithText(controls, "Как добавить");
        Assert.NotNull(guideTab);
        guideTab!.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent, guideTab));

        Assert.Equal("guide", context.RegistryTab);
        var texts = OfType<TextBlock>(dialog!).Select(t => t.Text).ToList();
        Assert.Contains("Как добавить новый тег", texts);
    }
}
