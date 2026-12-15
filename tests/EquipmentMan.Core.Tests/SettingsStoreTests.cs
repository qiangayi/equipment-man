using EquipmentMan.Core;
using Xunit;

namespace EquipmentMan.Core.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "equipmentman-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Load_ReturnsDefaults_WhenFileMissing()
    {
        var store = new SettingsStore(_directory);

        var settings = store.Load();

        Assert.Empty(settings.VisibleAddresses);
        Assert.Single(settings.Environments);
        Assert.Equal(settings.Environments[0].Id, settings.ActiveEnvironmentId);
        Assert.Equal(20, settings.WarningThreshold);
        Assert.Equal(10, settings.CriticalThreshold);
        Assert.Equal(4, settings.MaxSlots);
        Assert.True(settings.NotifyOnLowBattery);
        Assert.False(settings.StartWithWindows);
    }

    [Fact]
    public void Save_ThenLoad_RoundTrips()
    {
        var store = new SettingsStore(_directory);
        var settings = new AppSettings
        {
            VisibleAddresses = ["54D9C6C608C4", "F8DF15225262"],
            WarningThreshold = 25,
            CriticalThreshold = 12,
            NotifyOnLowBattery = false,
            MaxSlots = 3,
            StartWithWindows = true,
        };

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal(settings.VisibleAddresses, loaded.VisibleAddresses);
        Assert.Equal(25, loaded.WarningThreshold);
        Assert.Equal(12, loaded.CriticalThreshold);
        Assert.False(loaded.NotifyOnLowBattery);
        Assert.Equal(3, loaded.MaxSlots);
        Assert.True(loaded.StartWithWindows);
    }

    [Fact]
    public void Load_ReturnsDefaults_WhenFileCorrupted()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "settings.json"), "{ not json");

        var store = new SettingsStore(_directory);

        var settings = store.Load();

        Assert.Empty(settings.VisibleAddresses);
        Assert.Equal(4, settings.MaxSlots);
    }

    [Fact]
    public void Store_UsesGivenDirectory_WhenWritable()
    {
        var store = new SettingsStore(_directory);

        Assert.Equal(Path.GetFullPath(_directory), Path.GetFullPath(store.Directory));
        Assert.EndsWith("settings.json", store.FilePath, StringComparison.OrdinalIgnoreCase);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_directory))
            {
                Directory.Delete(_directory, recursive: true);
            }
        }
        catch
        {
            // 临时目录清理失败不影响测试结论。
        }
    }
}

public sealed class DeviceSnapshotTests
{
    [Fact]
    public void BatteryText_ShowsDash_WhenUnknown()
    {
        var device = new DeviceSnapshot("00", "test", DeviceKind.Headphones, false, null);

        Assert.Equal("—", device.BatteryText);
    }

    [Fact]
    public void BatteryText_ShowsPercent_WhenKnown()
    {
        var device = new DeviceSnapshot("00", "test", DeviceKind.Headphones, true, 80);

        Assert.Equal("80%", device.BatteryText);
    }
}
