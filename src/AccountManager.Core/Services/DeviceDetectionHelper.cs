using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public static class DeviceDetectionHelper
{
    public static string DetectDeviceType(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return "Unknown";
        }

        if (userAgent.Contains("HUAWEI", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("HarmonyOS", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("HONOR", StringComparison.OrdinalIgnoreCase))
        {
            return "HUAWEI";
        }

        if (userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("iPod", StringComparison.OrdinalIgnoreCase))
        {
            return "iPhone";
        }

        if (userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase))
        {
            return "Android";
        }

        if (userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase))
        {
            return "Windows";
        }

        if (userAgent.Contains("Macintosh", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase))
        {
            return "Mac";
        }

        if (userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase) ||
            userAgent.Contains("X11", StringComparison.OrdinalIgnoreCase))
        {
            return "Linux";
        }

        return "Unknown";
    }
}
