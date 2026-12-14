using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using CubQuestsFromScratch.UI;
using Xunit;
using HsvColor = CubQuestsFromScratch.UI.HsvColor;

namespace CubQuestsFromScratch.Tests;

public class HsvPickerTests
{
    [Fact]
    public void FromHex_KnownValues()
    {
        var red = HsvColor.FromHex("#FF0000");
        Assert.Equal(0, red.H);
        Assert.Equal(1, red.S);
        Assert.Equal(1, red.V);

        var yellow = HsvColor.FromHex("#FFFF00");
        Assert.Equal(60, yellow.H);
        Assert.Equal(1, yellow.S);
        Assert.Equal(1, yellow.V);

        var black = HsvColor.FromHex("#000000");
        Assert.Equal(0, black.S);
        Assert.Equal(0, black.V);

        var gray = HsvColor.FromHex("#808080");
        Assert.Equal(0, gray.S);
        Assert.InRange(gray.V, 0.5, 1);
    }

    [Fact]
    public void ToHex_RoundTrips()
    {
        foreach (var hex in HsvPicker.Presets)
        {
            var hsv = HsvColor.FromHex(hex);
            Assert.Equal(hex, HsvColor.ToHex(hsv));
        }
    }

    [Fact]
    public void FromHexPreserving_HueKeptWhenSZeroOrVZero()
    {
        var current = new HsvColor(200, 0.5, 1);
        var black = HsvColor.FromHexPreserving(current, "#000000");
        Assert.Equal(200, black.H);
        Assert.Equal(0.5, black.S);
        Assert.Equal(0, black.V);

        var gray = HsvColor.FromHexPreserving(current, "#808080");
        Assert.Equal(200, gray.H);
        Assert.Equal(0, gray.S);
        Assert.InRange(gray.V, 0.5, 1);

        var red = HsvColor.FromHexPreserving(current, "#FF0000");
        Assert.Equal(0, red.H);
        Assert.Equal(1, red.S);
        Assert.Equal(1, red.V);
    }

    [AvaloniaFact]
    public void Picker_SelectHex_UpdatesHsvAndHexInput()
    {
        var picker = new HsvPicker();
        picker.SelectHex("#FF0000");

        Assert.Equal(HsvColor.FromHex("#FF0000"), picker.Hsv);
        Assert.Equal("#FF0000", picker.HexInput.Text);
    }

    [AvaloniaFact]
    public void Picker_SetColorAndHue_UpdateHsv()
    {
        var picker = new HsvPicker();
        picker.SetColor(0.5, 0.5);
        Assert.Equal(0.5, picker.Hsv.S);
        Assert.Equal(0.5, picker.Hsv.V);

        picker.SetHue(180);
        Assert.Equal(180, picker.Hsv.H);
        Assert.Equal(0.5, picker.Hsv.S);
    }

    [AvaloniaFact]
    public void Picker_PresetsRender()
    {
        var picker = new HsvPicker();
        var presetsPanel = Assert.IsType<StackPanel>(Assert.Single(picker.Children.OfType<StackPanel>()));
        Assert.Equal(HsvPicker.Presets.Length, presetsPanel.Children.Count);

        var host = new StackPanel();
        host.Children.Add(picker);
        var frame = HeadlessRender.Capture(host, 200, 200, "03-picker");
        Assert.True(frame.PixelSize.Width > 0);
    }
}
