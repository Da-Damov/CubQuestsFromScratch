using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class ToastServiceTests
{
    private static readonly Registry Registry = Registry.Load(RepoPaths.Registry);

    private static List<Control> Descendants(Control root)
    {
        return Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(root).OfType<Control>().ToList();
    }

    [AvaloniaFact]
    public void ShowToast_CreatesVisualWithMessage()
    {
        var service = new ToastService();
        service.ShowToast(new ToastMessage("Тест тоста"));

        Assert.Single(service.Visuals);
        var text = Descendants(service.Visuals[0]).OfType<TextBlock>().Select(t => t.Text).ToList();
        Assert.Contains("Тест тоста", text);
    }

    [AvaloniaFact]
    public void ShowToast_KeepsMaxThree()
    {
        var service = new ToastService();
        for (var i = 0; i < 5; i++)
        {
            service.ShowToast(new ToastMessage("Тост " + i));
        }

        Assert.Equal(3, service.Visuals.Count);
    }

    [AvaloniaFact]
    public void ShowToast_WithAction_CreatesActionButton()
    {
        var service = new ToastService();
        var clicked = false;
        service.ShowToast(new ToastMessage("Тест тоста", "Действие", () => clicked = true));

        var action = Descendants(service.Visuals[0]).OfType<Button>().FirstOrDefault(b => b.Content is string s && s == "Действие");
        Assert.NotNull(action);
        action!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, action));
        Assert.True(clicked);
    }
}
