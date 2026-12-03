using EquipmentMan.Core;
using Xunit;

namespace EquipmentMan.Core.Tests;

public sealed class EnvironmentTests
{
    [Fact]
    public void Normalize_MigratesLegacyAddressesIntoFirstEnvironment()
    {
        var settings = new AppSettings { VisibleAddresses = ["AABBCCDDEEFF", "112233445566"] };

        SettingsStore.Normalize(settings);

        var environment = Assert.Single(settings.Environments);
        Assert.Equal("默认", environment.Name);
        Assert.Equal(["AABBCCDDEEFF", "112233445566"], environment.Devices);
        Assert.Equal(environment.Id, settings.ActiveEnvironmentId);
    }

    [Fact]
    public void Normalize_CapsAtFourEnvironments()
    {
        var settings = new AppSettings();
        for (var i = 0; i < 6; i++)
        {
            settings.Environments.Add(new EnvironmentProfile { Name = $"环境{i}" });
        }

        SettingsStore.Normalize(settings);

        Assert.Equal(4, settings.Environments.Count);
    }

    [Fact]
    public void Normalize_PicksFirstEnvironment_WhenActiveIdUnknown()
    {
        var settings = new AppSettings();
        settings.Environments.Add(new EnvironmentProfile { Name = "工作" });
        settings.Environments.Add(new EnvironmentProfile { Name = "家里" });
        settings.ActiveEnvironmentId = "not-exist";

        SettingsStore.Normalize(settings);

        Assert.Equal(settings.Environments[0].Id, settings.ActiveEnvironmentId);
    }

    [Fact]
    public void ActiveEnvironment_FallsBackToFirst()
    {
        var settings = new AppSettings();
        var first = new EnvironmentProfile { Name = "工作" };
        settings.Environments.Add(first);
        settings.ActiveEnvironmentId = "missing";

        Assert.Same(first, settings.ActiveEnvironment);
    }

    [Fact]
    public void Environment_KeepsDevicesAfterClone()
    {
        var environment = new EnvironmentProfile { Name = "工作", Devices = ["AABBCCDDEEFF"] };

        var clone = environment.Clone();
        clone.Devices.Add("112233445566");

        Assert.Single(environment.Devices);
        Assert.Equal(2, clone.Devices.Count);
        Assert.Equal(environment.Id, clone.Id);
    }
}
