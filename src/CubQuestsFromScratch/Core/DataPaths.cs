using System;
using System.IO;

namespace CubQuestsFromScratch.Core;

/// <summary>
/// Расположение данных приложения: data/registry.xml и data/dictionaries.
/// Ищем каталог data в выходной папке или выше по дереву (запуск из bin репозитория).
/// </summary>
public static class DataPaths
{
    public const string OverrideVariable = "QUESTFORGE_DATA";

    private static readonly Lazy<string> _root = new(ResolveRoot);

    public static string Root => _root.Value;

    public static string Registry => Path.Combine(Root, "registry.xml");

    public static string Dictionaries => Path.Combine(Root, "dictionaries");

    public static string Bosses => Path.Combine(Root, "bosses.txt");

    private static string ResolveRoot()
    {
        var overridden = Environment.GetEnvironmentVariable(OverrideVariable);
        if (!string.IsNullOrWhiteSpace(overridden) && Directory.Exists(overridden))
        {
            return overridden;
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "data");
            if (File.Exists(Path.Combine(candidate, "registry.xml")))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        var local = Path.Combine(AppContext.BaseDirectory, "data");
        if (File.Exists(Path.Combine(local, "registry.xml")))
        {
            return local;
        }

        throw new DirectoryNotFoundException(
            "Не найден каталог data с registry.xml (задайте " + OverrideVariable + ")");
    }
}
