namespace OpenClicky.Core.OwnedBrowser;

/// <summary>The trusted browser header contract is CSS pixels; native rows use device pixels.</summary>
public static class OwnedBrowserChromeMetrics
{
    public const int CssHeight = 120;

    public static int DeviceHeight(int dpi)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dpi);
        return checked((int)Math.Ceiling(CssHeight * (double)dpi / 96d));
    }
}
