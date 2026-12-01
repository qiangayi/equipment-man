using EquipmentMan.Core;
using Xunit;

namespace EquipmentMan.Core.Tests;

public sealed class DeviceListTests
{
    private static DeviceSnapshot Device(string address, int? battery = 80, bool connected = true) =>
        new(address, "设备" + address, DeviceKind.Headphones, connected, battery);

    [Fact]
    public void IsSame_TrueForIdenticalLists()
    {
        var left = new[] { Device("01"), Device("02", 55) };
        var right = new[] { Device("01"), Device("02", 55) };

        Assert.True(DeviceList.IsSame(left, right));
    }

    [Fact]
    public void IsSame_FalseWhenCountDiffers()
    {
        var left = new[] { Device("01") };
        var right = new[] { Device("01"), Device("02") };

        Assert.False(DeviceList.IsSame(left, right));
    }

    [Fact]
    public void IsSame_FalseWhenBatteryChanges()
    {
        var left = new[] { Device("01", 80) };
        var right = new[] { Device("01", 79) };

        Assert.False(DeviceList.IsSame(left, right));
    }

    [Fact]
    public void IsSame_FalseWhenOrderDiffers()
    {
        var left = new[] { Device("01"), Device("02") };
        var right = new[] { Device("02"), Device("01") };

        Assert.False(DeviceList.IsSame(left, right));
    }

    [Fact]
    public void IsSame_FalseWhenTransportDiffers()
    {
        var bluetooth = Device("01");
        var hid = bluetooth with { Transport = Transport.Hid };

        Assert.False(DeviceList.IsSame([bluetooth], [hid]));
    }

    [Fact]
    public void IsSame_TrueForBothEmpty()
    {
        Assert.True(DeviceList.IsSame([], []));
    }
}
