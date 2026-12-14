using System;
using System.IO;

namespace CubQuestsFromScratch.Tests;

/// <summary>Пути к репозиторию: тесты читают data/ и reference/ из корня, копий не плодим.</summary>
public static class RepoPaths
{
    private static readonly Lazy<string> _root = new(FindRoot);

    public static string Root => _root.Value;

    public static string Data(string relative) => Path.Combine(Root, "data", relative);

    public static string Reference(string relative) => Path.Combine(Root, "reference", relative);

    public static string Registry => Data("registry.xml");

    public static string Dictionaries => Data("dictionaries");

    public static string DesktopHtml => Reference("questforge-desktop.html");

    public static string Fixtures => Reference("fixtures");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "data", "registry.xml")) &&
                Directory.Exists(Path.Combine(dir.FullName, "reference")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория (data/registry.xml)");
    }
}
