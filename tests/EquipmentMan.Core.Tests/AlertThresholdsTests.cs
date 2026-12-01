using EquipmentMan.Core;
using Xunit;

namespace EquipmentMan.Core.Tests;

public sealed class AlertThresholdsTests
{
    [Theory]
    [InlineData(20, 10, 20, 10)]
    [InlineData(10, 10, 10, 9)]
    [InlineData(10, 15, 10, 9)]
    [InlineData(0, 0, 2, 1)]
    [InlineData(200, 500, 100, 99)]
    public void Normalize_KeepsCriticalBelowWarning(int warning, int critical, int expectedWarning, int expectedCritical)
    {
        var result = AlertThresholds.Normalize(warning, critical);

        Assert.Equal(expectedWarning, result.Warning);
        Assert.Equal(expectedCritical, result.Critical);
        Assert.True(result.Critical < result.Warning);
    }

    [Theory]
    [InlineData(100, 0)]
    [InlineData(21, 0)]
    [InlineData(20, 1)]
    [InlineData(11, 1)]
    [InlineData(10, 2)]
    [InlineData(0, 2)]
    public void Bucket_UsesWarningAndCritical(int percent, int expected)
    {
        var thresholds = AlertThresholds.Default;

        Assert.Equal(expected, thresholds.Bucket(percent));
    }
}
