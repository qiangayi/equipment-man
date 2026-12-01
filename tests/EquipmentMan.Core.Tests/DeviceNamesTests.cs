using EquipmentMan.Core;
using Xunit;

namespace EquipmentMan.Core.Tests;

public sealed class DeviceNamesTests
{
    [Fact]
    public void DisplayName_UsesCustomName_WhenSet()
    {
        var settings = new AppSettings();
        settings.DeviceNames["54D9C6C608C4"] = "我的耳机";

        Assert.Equal("我的耳机", settings.DisplayName("54D9C6C608C4", "HUAWEI FreeClip"));
    }

    [Fact]
    public void DisplayName_FallsBack_WhenMissing()
    {
        var settings = new AppSettings();

        Assert.Equal("HUAWEI FreeClip", settings.DisplayName("54D9C6C608C4", "HUAWEI FreeClip"));
    }

    [Fact]
    public void DisplayName_FallsBack_WhenBlank()
    {
        var settings = new AppSettings();
        settings.DeviceNames["54D9C6C608C4"] = "   ";

        Assert.Equal("HUAWEI FreeClip", settings.DisplayName("54D9C6C608C4", "HUAWEI FreeClip"));
    }

    [Fact]
    public void DisplayName_IsCaseInsensitiveOnAddress()
    {
        var settings = new AppSettings();
        settings.DeviceNames["54d9c6c608c4"] = "耳机";

        Assert.Equal("耳机", settings.DisplayName("54D9C6C608C4", "fallback"));
    }

    [Fact]
    public void SaveAndLoad_KeepsCustomNames()
    {
        var directory = Path.Combine(Path.GetTempPath(), "equipmentman-tests", Guid.NewGuid().ToString("N"));
        var store = new SettingsStore(directory);
        var settings = new AppSettings();
        settings.DeviceNames["AABBCCDDEEFF"] = "客厅音箱";

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal("客厅音箱", loaded.DisplayName("AABBCCDDEEFF", "SRS-XB10"));

        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch
        {
            // 清理失败不影响结论。
        }
    }
}
