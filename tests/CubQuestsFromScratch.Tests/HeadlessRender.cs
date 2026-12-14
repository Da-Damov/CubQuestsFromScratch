using System;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace CubQuestsFromScratch.Tests;

/// <summary>Headless-рендер контрола в кадр и чтение пикселей (визуальные проверки скилла 03).</summary>
public static class HeadlessRender
{
    public static WriteableBitmap Capture(Control content, int width, int height, string? name = null)
    {
        var window = new Window
        {
            Width = width,
            Height = height,
            Content = content,
            Background = Brushes.Black,
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();

        var frame = window.CaptureRenderedFrame()
            ?? throw new InvalidOperationException("Headless-кадр не получен");

        MaybeSave(frame, name ?? content.GetType().Name);
        window.Close();
        return frame;
    }

    public static Color PixelAt(WriteableBitmap frame, int x, int y)
    {
        using var fb = frame.Lock();
        var offset = y * fb.RowBytes + x * 4;
        var value = Marshal.ReadInt32(fb.Address + offset);
        // 0xAARRGGBB в памяти BGRA little-endian
        var low = (byte)(value & 0xFF);
        var g = (byte)((value >> 8) & 0xFF);
        var high = (byte)((value >> 16) & 0xFF);
        var a = (byte)((value >> 24) & 0xFF);

        if (fb.Format == PixelFormat.Bgra8888)
        {
            return Color.FromArgb(a, high, g, low);
        }

        if (fb.Format == PixelFormat.Rgba8888)
        {
            return Color.FromArgb(a, low, g, high);
        }

        throw new InvalidOperationException($"Неожиданный формат кадра: {fb.Format}");
    }

    public static void AssertClose(Color expected, Color actual, int tolerance = 6)
    {
        if (Math.Abs(expected.R - actual.R) > tolerance ||
            Math.Abs(expected.G - actual.G) > tolerance ||
            Math.Abs(expected.B - actual.B) > tolerance)
        {
            throw new Xunit.Sdk.XunitException($"Цвет {actual} не совпадает с {expected}");
        }
    }

    private static void MaybeSave(WriteableBitmap frame, string name)
    {
        var dir = Environment.GetEnvironmentVariable("QUESTFORGE_UI_SNAPSHOTS");
        if (string.IsNullOrWhiteSpace(dir))
        {
            return;
        }

        Directory.CreateDirectory(dir);
        frame.Save(Path.Combine(dir, name + ".png"), new PngBitmapEncoderOptions());
    }
}
