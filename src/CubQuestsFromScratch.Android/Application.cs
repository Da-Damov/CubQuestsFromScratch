using System;
using System.IO;
using Android.App;
using Android.Content.Res;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;
using CubQuestsFromScratch.Core;

namespace CubQuestsFromScratch.Android
{
    [Application]
    public class Application : AvaloniaAndroidApplication<App>
    {
        protected Application(nint javaReference, JniHandleOwnership transfer) : base(javaReference, transfer)
        {
        }

        public override void OnCreate()
        {
            base.OnCreate();
            PrepareDataFiles();
        }

        /// <summary>
        /// data/** упакована в APK как assets/data/**. Извлекаем в FilesDir и
        /// настраиваем DataPaths, чтобы реестр/словари читались обычным File API.
        /// </summary>
        private void PrepareDataFiles()
        {
            var filesDir = FilesDir?.AbsolutePath;
            var assets = Assets;
            if (string.IsNullOrEmpty(filesDir) || assets is null)
            {
                return;
            }

            var root = Path.Combine(filesDir, "questforge-data");
            CopyAssetDirectory(assets, "data", Path.Combine(root, "data"));
            var dataDir = Path.Combine(root, "data");
            if (File.Exists(Path.Combine(dataDir, "registry.xml")))
            {
                Environment.SetEnvironmentVariable(DataPaths.OverrideVariable, dataDir);
            }
        }

        private static void CopyAssetDirectory(AssetManager assets, string assetPath, string destination)
        {
            var entries = assets.List(assetPath);
            if (entries is null || entries.Length == 0)
            {
                try
                {
                    var directory = Path.GetDirectoryName(destination);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    using var input = assets.Open(assetPath);
                    using var output = File.Create(destination);
                    input.CopyTo(output);
                }
                catch (Java.IO.IOException)
                {
                    // Пустая директория или отсутствующий элемент — пропускаем.
                }

                return;
            }

            Directory.CreateDirectory(destination);
            foreach (var entry in entries)
            {
                CopyAssetDirectory(assets, assetPath + "/" + entry, Path.Combine(destination, entry));
            }
        }

        protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
        {
            return base.CustomizeAppBuilder(builder)
            .WithInterFont();
        }
    }
}
