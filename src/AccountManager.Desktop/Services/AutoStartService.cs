using System.IO;
using Microsoft.Win32;

using AccountManager.Contracts;

namespace AccountManager.Desktop.Services;

public static class AutoStartService
{
    private const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovedRunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string ValueName = "FrostPeak.AccountManager.Server";

    public static bool SyncOnStartup()
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunSubKey, writable: true);
            var rawValue = runKey?.GetValue(ValueName) as string;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            if (IsDisabledInStartupApproved())
            {
                runKey?.DeleteValue(ValueName, throwOnMissingValue: false);
                DeleteStartupApprovedEntry();
                return false;
            }

            var coreExe = ResolveCoreExecutablePath();
            if (!string.IsNullOrWhiteSpace(coreExe) && File.Exists(coreExe))
            {
                var expectedCommand = FormatCommand(coreExe);
                if (!string.Equals(rawValue.Trim(), expectedCommand, StringComparison.OrdinalIgnoreCase))
                {
                    runKey?.SetValue(ValueName, expectedCommand, RegistryValueKind.String);
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsEnabled()
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(RunSubKey, writable: false);
            var rawValue = runKey?.GetValue(ValueName) as string;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                return false;
            }

            return !IsDisabledInStartupApproved();
        }
        catch
        {
            return false;
        }
    }

    public static (bool Success, string? ErrorMessage) SetEnabled(bool enabled)
    {
        try
        {
            using var runKey = Registry.CurrentUser.CreateSubKey(RunSubKey, writable: true);
            if (enabled)
            {
                var coreExe = ResolveCoreExecutablePath();
                if (string.IsNullOrWhiteSpace(coreExe) || !File.Exists(coreExe))
                {
                    return (false, LocalizationService.Format("KernelMissingError", KernelConstants.CoreExecutableName));
                }

                runKey.SetValue(ValueName, FormatCommand(coreExe), RegistryValueKind.String);
                DeleteStartupApprovedEntry();
            }
            else
            {
                runKey.DeleteValue(ValueName, throwOnMissingValue: false);
                DeleteStartupApprovedEntry();
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, $"设置开机自启失败：{ex.Message}");
        }
    }

    private static bool IsDisabledInStartupApproved()
    {
        try
        {
            using var approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunSubKey, writable: false);
            if (approvedKey?.GetValue(ValueName) is byte[] data && data.Length > 0)
            {
                return (data[0] & 0x01) != 0;
            }
        }
        catch
        {
        }

        return false;
    }

    private static void DeleteStartupApprovedEntry()
    {
        try
        {
            using var approvedKey = Registry.CurrentUser.OpenSubKey(StartupApprovedRunSubKey, writable: true);
            approvedKey?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch
        {
        }
    }

    private static string ResolveCoreExecutablePath() =>
        Path.Combine(AppContext.BaseDirectory, KernelConstants.CoreExecutableName);

    private static string FormatCommand(string exePath) => $"\"{exePath}\" {KernelConstants.AutoStartArgument}";
}
