namespace AccountManager.Contracts;

public static class KernelConstants
{
    public const string ProductName = "AccountManager";
    public const string DefaultBrandName = "FrostPeak";
    public const string CurrentAppVersion = "26.1226";
    public const string AdminDashboardClientId = "admindashboard";

    public const string ProductDisplayName = "FrostPeak AccountManager Server";
    public const string CoreExecutableName = "FrostPeak-AccountManager-core.exe";
    public const string DesktopExecutableName = "FrostPeak-AccountManager.exe";
    public const string KernelMutexName = @"Local\FrostPeak.AccountManager.Kernel";
    public const string AdminPipeName = "FrostPeak.AccountManager.Core.Admin";
    public const string AutoStartArgument = "--autostart";

    public static string NormalizeDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        return Path.GetFullPath(path.Trim())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }
}
