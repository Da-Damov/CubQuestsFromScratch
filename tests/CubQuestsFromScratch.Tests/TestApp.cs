using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Fluent2;
using CubQuestsFromScratch.UI;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(CubQuestsFromScratch.Tests.TestAppBuilder))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace CubQuestsFromScratch.Tests;

/// <summary>Headless-приложение тестов: те же темы и шрифты, что в приложении.</summary>
public sealed class UiTestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new Fluent2Theme());
        Themes.Apply(this);
    }
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<UiTestApp>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
