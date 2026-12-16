using System;
using Avalonia;
using Avalonia.Controls;
using CubQuestsFromScratch.Core;
using CubQuestsFromScratch.UI;
using CubQuestsFromScratch.UI.Shells;

namespace CubQuestsFromScratch.Views;

public partial class MainView : UserControl
{
    public MainView()
    {
        InitializeComponent();

        var store = new ProjectStore();
        store.Load();
        var context = new EditorContext(store);
        Context = context;

        if (Application.Current is { } app)
        {
            Themes.SetTheme(app, context.Data.Theme);
        }

        shellHost.Content = OperatingSystem.IsAndroid()
            ? new MobileShell(context)
            : new DesktopShell(context);
    }

    public EditorContext Context { get; }
}
