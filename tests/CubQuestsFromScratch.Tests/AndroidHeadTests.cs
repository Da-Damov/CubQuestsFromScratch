using System.IO;
using System.Linq;
using Xunit;

namespace CubQuestsFromScratch.Tests;

public class AndroidHeadTests
{
    private static string AndroidDir => Path.Combine(RepoPaths.Root, "src", "CubQuestsFromScratch.Android");

    [Fact]
    public void Project_Uses_Android_Tfm_And_Packs_Data_As_Assets()
    {
        var csproj = File.ReadAllText(Path.Combine(AndroidDir, "CubQuestsFromScratch.Android.csproj"));
        Assert.Contains("<TargetFramework>net11.0-android</TargetFramework>", csproj);
        Assert.Contains("<SupportedOSPlatformVersion>24</SupportedOSPlatformVersion>", csproj);
        Assert.DoesNotContain("com.CompanyName", csproj);
        Assert.Contains("AndroidAsset Include=\"..\\..\\data\\**\\*\"", csproj);
        Assert.Contains("Resources\\drawable\\icon.png", csproj);
    }

    [Fact]
    public void Manifest_Has_Label_Icon_And_No_Storage_Permissions()
    {
        var manifest = File.ReadAllText(Path.Combine(AndroidDir, "Properties", "AndroidManifest.xml"));
        Assert.Contains("android:label=\"QuestForge\"", manifest);
        Assert.Contains("android:icon=\"@drawable/icon\"", manifest);
        Assert.DoesNotContain("EXTERNAL_STORAGE", manifest);
        Assert.DoesNotContain("MANAGE_EXTERNAL_STORAGE", manifest);
        Assert.DoesNotContain("WRITE_MEDIA", manifest);
        Assert.DoesNotContain("READ_MEDIA", manifest);

        var activity = File.ReadAllText(Path.Combine(AndroidDir, "MainActivity.cs"));
        Assert.Contains("Label = \"QuestForge\"", activity);
        Assert.Contains("Icon = \"@drawable/icon\"", activity);
        Assert.Contains("MainLauncher = true", activity);
        Assert.Contains("AvaloniaMainActivity", activity);
    }

    [Fact]
    public void Application_Extracts_Data_Assets_To_FilesDir()
    {
        var app = File.ReadAllText(Path.Combine(AndroidDir, "Application.cs"));
        Assert.Contains("DataPaths.OverrideVariable", app);
        Assert.Contains("assets.Open", app);
        Assert.Contains("Assets", app);
        Assert.Contains("FilesDir", app);
        Assert.DoesNotContain("Android/data", app.Replace("/Android/data", ""));
    }
}
