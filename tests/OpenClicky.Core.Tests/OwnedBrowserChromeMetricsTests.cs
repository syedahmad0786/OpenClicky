using OpenClicky.Core.OwnedBrowser;
using Xunit;
namespace OpenClicky.Core.Tests;

public sealed class OwnedBrowserChromeMetricsTests
{
    [Theory]
    [InlineData(96, 120)]
    [InlineData(120, 150)]
    [InlineData(144, 180)]
    [InlineData(168, 210)]
    [InlineData(192, 240)]
    [InlineData(137, 172)]
    public void ConvertsLogicalHeaderToDevicePixels(int dpi, int expected) =>
        Assert.Equal(expected, OwnedBrowserChromeMetrics.DeviceHeight(dpi));

    [Theory]
    [InlineData(0)]
    [InlineData(-96)]
    public void RejectsInvalidDpi(int dpi) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => OwnedBrowserChromeMetrics.DeviceHeight(dpi));

    [Fact]
    public void RepeatedMonitorChangesUseAbsoluteCurrentDpiWithoutCumulativeGrowth()
    {
        for (var i = 0; i < 30; i++)
            foreach (var dpi in new[] { 96, 144, 192, 120, 96 })
                Assert.Equal((int)Math.Ceiling(120d * dpi / 96d), OwnedBrowserChromeMetrics.DeviceHeight(dpi));
    }
}
